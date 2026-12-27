using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace WinDock.Services;

public sealed record BatteryState(bool Present, int Percent, bool Charging, TimeSpan? Left);

public sealed class SharedReading<T>(Func<DateTime, T> read, Action? close = null)
{
    static readonly TimeSpan Fresh = TimeSpan.FromMilliseconds(900);
    int holders;
    DateTime at;
    T? last;

    public void Hold() => holders++;

    public void Release()
    {
        if (--holders > 0) return;
        at = default;
        close?.Invoke();
    }

    public T Read(DateTime now)
    {
        if (now >= at && now - at < Fresh) return last!;
        at = now;
        return last = read(now);
    }
}

public sealed record MachineLoad(double Cpu, double Ram, double? Gpu);

public sealed class NetworkMeter
{
    readonly Dictionary<string, (long Down, long Up)> last = [];
    DateTime lastAt;

    public (double Down, double Up) Sample(DateTime now)
    {
        var counters = new Dictionary<string, (long Down, long Up)>();
        try
        {
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                if (n.GetIPProperties().GatewayAddresses.Count == 0) continue;
                var stats = n.GetIPStatistics();
                counters[n.Id] = (stats.BytesReceived, stats.BytesSent);
            }
        }
        catch (NetworkInformationException) { return (0, 0); }
        return Sample(now, counters);
    }

    public (double Down, double Up) Sample(DateTime now, IReadOnlyDictionary<string, (long Down, long Up)> counters)
    {
        var seconds = (now - lastAt).TotalSeconds;
        var fresh = seconds > 0 && seconds <= 5;
        var (down, up) = (0.0, 0.0);
        if (fresh)
            foreach (var (id, count) in counters)
                if (last.TryGetValue(id, out var before))
                {
                    down += Math.Max(0, count.Down - before.Down);
                    up += Math.Max(0, count.Up - before.Up);
                }
        last.Clear();
        foreach (var (id, count) in counters) last[id] = count;
        lastAt = now;
        return fresh ? (down / seconds, up / seconds) : (0, 0);
    }

    public static string Rate(double bytesPerSecond)
    {
        var culture = Loc.Instance.Culture;
        return bytesPerSecond switch
        {
            >= 1024 * 1024 * 100 => $"{(bytesPerSecond / 1024 / 1024).ToString("0", culture)} MB/s",
            >= 1024 * 1024 => $"{(bytesPerSecond / 1024 / 1024).ToString("0.0", culture)} MB/s",
            >= 1024 => $"{(bytesPerSecond / 1024).ToString("0", culture)} KB/s",
            _ => $"{bytesPerSecond.ToString("0", CultureInfo.InvariantCulture)} B/s"
        };
    }
}

public sealed class SelfUsage
{
    readonly System.Diagnostics.Process self = System.Diagnostics.Process.GetCurrentProcess();
    TimeSpan lastCpu;
    DateTime lastAt;

    public (double Megabytes, double Cpu) Sample(DateTime now)
    {
        var counters = new Native.MemoryCounters { Size = (uint)Marshal.SizeOf<Native.MemoryCounters>() };
        var bytes = Native.GetProcessMemoryInfo(self.Handle, ref counters, counters.Size) ? (double)counters.PrivateWorkingSet : 0;
        self.Refresh();
        var cpu = self.TotalProcessorTime;
        var seconds = (now - lastAt).TotalSeconds;
        var percent = lastAt == default || seconds <= 0 ? 0 : (cpu - lastCpu).TotalSeconds / seconds / Environment.ProcessorCount * 100;
        (lastCpu, lastAt) = (cpu, now);
        return (bytes / 1024 / 1024, Math.Clamp(percent, 0, 100));
    }
}

// ponytail: sums the 3D engine across processes like Task Manager's GPU column; other engines (video, copy) ignored
public sealed class GpuMeter : IDisposable
{
    const uint FmtDouble = 0x200, MoreData = 0x800007D2;
    nint query, counter;
    bool broken;

    public bool IsOpen => query != 0;

    public void Dispose()
    {
        if (query != 0) PdhCloseQuery(query);
        query = counter = 0;
    }

    [StructLayout(LayoutKind.Sequential)] struct Value { public uint Status; public double Double; }
    [StructLayout(LayoutKind.Sequential)] struct Item { public nint Name; public Value Value; }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhOpenQuery(string? source, nint user, out nint query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounter(nint query, string path, nint user, out nint counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(nint query);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(nint query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhGetFormattedCounterArray(nint counter, uint format, ref uint size, out uint count, nint items);

    /// <summary>GPU load 0–100, or null when the machine exposes no GPU counters.</summary>
    public double? Sample()
    {
        if (broken) return null;
        if (query == 0 && (PdhOpenQuery(null, 0, out query) != 0 || PdhAddEnglishCounter(query, @"\GPU Engine(*engtype_3D)\Utilization Percentage", 0, out counter) != 0))
        {
            broken = true;
            return null;
        }
        if (PdhCollectQueryData(query) != 0) return 0;
        uint size = 0;
        if (PdhGetFormattedCounterArray(counter, FmtDouble, ref size, out _, 0) != MoreData) return 0;
        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (PdhGetFormattedCounterArray(counter, FmtDouble, ref size, out var count, buffer) != 0) return 0;
            var step = Marshal.SizeOf<Item>();
            double sum = 0;
            for (var i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<Item>(buffer + i * step);
                if (item.Value.Status == 0) sum += item.Value.Double;
            }
            return Math.Clamp(sum, 0, 100);
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }
}

public sealed class SystemStats
{
    long lastIdle, lastBusy;

    public double Cpu()
    {
        if (!Native.GetSystemTimes(out var idle, out var kernel, out var user)) return 0;
        var busy = kernel + user;
        var dIdle = idle - lastIdle;
        var dBusy = busy - lastBusy;
        lastIdle = idle;
        lastBusy = busy;
        return dBusy <= 0 ? 0 : Math.Clamp((1.0 - (double)dIdle / dBusy) * 100, 0, 100);
    }

    public static double Ram()
    {
        var s = new Native.MemoryStatus { Length = (uint)Marshal.SizeOf<Native.MemoryStatus>() };
        return Native.GlobalMemoryStatusEx(ref s) ? s.MemoryLoad : 0;
    }

    public static BatteryState Battery()
    {
        var p = Forms.SystemInformation.PowerStatus;
        if (p.BatteryChargeStatus.HasFlag(Forms.BatteryChargeStatus.NoSystemBattery) || p.BatteryLifePercent > 1)
            return new BatteryState(false, 0, false, null);
        var charging = p.PowerLineStatus == Forms.PowerLineStatus.Online;
        var left = !charging && p.BatteryLifeRemaining > 0 ? TimeSpan.FromSeconds(p.BatteryLifeRemaining) : (TimeSpan?)null;
        return new BatteryState(true, (int)Math.Round(p.BatteryLifePercent * 100), charging, left);
    }
}
