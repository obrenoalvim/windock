using System.Buffers.Binary;
using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using System.Text;

namespace WinDock.Services;

public sealed record Endpoint(int Port, bool Local, int Pid);

public sealed record Facts(string? Exe, string? Owner, int Session, long Started);

public sealed record Server(int Port, bool Local, int Pid, string Name, bool Owned, long Started, string? Folder = null, bool Dev = true)
{
    public string? FolderName => Folder is null ? null : System.IO.Path.GetFileName(Folder.TrimEnd('\\')) is { Length: > 0 } name ? name : Folder;
}

public enum StopResult { Stopped, Changed, Refused, Failed }

public sealed record ServerActions(Func<Task<IReadOnlyList<Server>>> Read, Action<int> Kill, Action<string> Open, Func<string, bool> Copy)
{
    public static ServerActions Real { get; } = new(LocalServers.ReadAsync, LocalServers.Kill, LocalServers.Open, TextGrab.Copy);
}

public sealed class ServerScan(Func<Task<IReadOnlyList<Server>>> read)
{
    public static ServerScan Shared { get; } = new(ServerActions.Real.Read);

    Task running = Task.CompletedTask;

    public event Action? Updated;
    public IReadOnlyList<Server> Found { get; private set; } = [];
    public DateTime At { get; private set; } = DateTime.MinValue;
    public bool Busy { get; private set; }

    public Task Run(DateTime now)
    {
        if (Busy) return running;
        Busy = true;
        return running = Load(now);
    }

    public void Store(IReadOnlyList<Server> found, DateTime now)
    {
        Found = found;
        At = now;
        Updated?.Invoke();
    }

    async Task Load(DateTime now)
    {
        IReadOnlyList<Server> found;
        try { found = await read(); }
        finally
        {
            Busy = false;
            At = now;
        }
        Store(found, now);
    }
}

public static class LocalServers
{
    public const int FirstPort = 1024;

    static readonly string[] Runtimes = ["node", "bun", "deno", "python", "php", "ruby", "dotnet", "java"];

    const int Ipv4 = 2, Ipv6 = 23, ListenersTable = 3;
    const int Row4 = 24, Row6 = 56;
    const uint QueryLimited = 0x1000, QueryAndRead = 0x0410, TokenQueryDuplicate = 0x000A;
    const int NoSuchProcess = 87, BasicInformation = 0, Wow64Information = 26;

    public static Task<IReadOnlyList<Server>> ReadAsync() => Task.Run(() => Merge(Endpoints(), ReadFacts, Me(), Session(), Windows(), ReadWorkingFolder, Programs()));

    public static List<Endpoint> Parse(byte[] table, bool ipv6)
    {
        var rows = new List<Endpoint>();
        if (table.Length < 4) return rows;
        var row = ipv6 ? Row6 : Row4;
        var count = (int)BinaryPrimitives.ReadUInt32LittleEndian(table);
        for (var i = 0; i < count && 4 + (i + 1) * row <= table.Length; i++)
        {
            var at = 4 + i * row;
            var address = new IPAddress(table.AsSpan(at + (ipv6 ? 0 : 4), ipv6 ? 16 : 4));
            var port = BinaryPrimitives.ReadUInt16BigEndian(table.AsSpan(at + (ipv6 ? 20 : 8), 2));
            var pid = (int)BinaryPrimitives.ReadUInt32LittleEndian(table.AsSpan(at + (ipv6 ? 52 : 20), 4));
            rows.Add(new Endpoint(port, IPAddress.IsLoopback(address), pid));
        }
        return rows;
    }

    public static IReadOnlyList<Server> Merge(IEnumerable<Endpoint> endpoints, Func<int, Facts?> facts, string me, int session, string windows, Func<int, string?>? working = null, IReadOnlyList<string>? programs = null)
    {
        var system = windows.TrimEnd('\\') + '\\';
        var found = new List<Server>();
        foreach (var group in endpoints.Where(e => e.Pid > 0).GroupBy(e => (e.Port, e.Pid)))
        {
            if (facts(group.Key.Pid) is not { } info) continue;
            var owned = info.Owner == me && info.Session == session && info.Exe is { } exe && !exe.StartsWith(system, StringComparison.OrdinalIgnoreCase);
            var name = info.Exe is null ? $"PID {group.Key.Pid}" : System.IO.Path.GetFileNameWithoutExtension(info.Exe);
            var runtime = IsRuntime(name);
            var folder = owned && runtime ? working?.Invoke(group.Key.Pid) : null;
            if (folder is not null && (folder.TrimEnd('\\') + '\\').StartsWith(system, StringComparison.OrdinalIgnoreCase)) folder = null;
            found.Add(new Server(group.Key.Port, group.All(e => e.Local), group.Key.Pid, name, owned, info.Started, folder, runtime || !Installed(info.Exe, programs ?? [])));
        }
        return found;
    }

    public static IReadOnlyList<Server> Shown(IEnumerable<Server> found, bool all) =>
        [.. found.Where(s => all || s.Owned && s.Dev && s.Port >= FirstPort).OrderBy(s => s.Port).ThenBy(s => s.Pid)];

    public static bool IsRuntime(string name) => Runtimes.Any(r =>
        name.StartsWith(r, StringComparison.OrdinalIgnoreCase) && name[r.Length..].All(c => char.IsDigit(c) || c is '.' or 'w'));

    public static bool Installed(string? exe, IReadOnlyList<string> programs) =>
        exe is not null && (exe.Contains(@"\steamapps\", StringComparison.OrdinalIgnoreCase)
            || programs.Any(p => p.Length > 0 && exe.StartsWith(p.TrimEnd('\\') + '\\', StringComparison.OrdinalIgnoreCase)));

    public static bool CanStop(Server server, int self) => server.Owned && server.Pid != self;

    public static Facts? Unreadable(int error) => error == NoSuchProcess ? null : new Facts(null, null, -1, 0);

    public static StopResult Stop(Server target, IReadOnlyList<Server> fresh, Action<int> kill, int self)
    {
        var now = fresh.FirstOrDefault(s => s.Port == target.Port && s.Pid == target.Pid);
        if (now is null || now.Started != target.Started) return StopResult.Changed;
        if (!CanStop(now, self)) return StopResult.Refused;
        try
        {
            kill(now.Pid);
            return StopResult.Stopped;
        }
        catch (ArgumentException) { return StopResult.Changed; }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception or NotSupportedException) { return StopResult.Failed; }
    }

    public static string Address(int port) => $"http://localhost:{port}";

    public static void Kill(int pid)
    {
        using var process = Process.GetProcessById(pid);
        process.Kill();
    }

    public static void Open(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();

    public static string? ReadWorkingFolder(int pid)
    {
        if (!Environment.Is64BitProcess) return null;
        var handle = Native.OpenProcess(QueryAndRead, false, pid);
        if (handle == 0) return null;
        try
        {
            var wow = new nint[1];
            if (Native.NtQueryInformationProcess(handle, Wow64Information, wow, nint.Size, out _) != 0) return null;
            var narrow = wow[0] != 0;
            var basic = new nint[6];
            if (!narrow && Native.NtQueryInformationProcess(handle, BasicInformation, basic, basic.Length * nint.Size, out _) != 0) return null;
            return Folder(narrow ? wow[0] : basic[1], narrow, (address, length) =>
            {
                var bytes = new byte[length];
                return Native.ReadProcessMemory(handle, (nint)address, bytes, length, out var read) && read == length ? bytes : null;
            });
        }
        finally { Native.CloseHandle(handle); }
    }

    public static string? Folder(long peb, bool narrow, Func<long, int, byte[]?> memory)
    {
        var pointer = narrow ? 4 : 8;
        long Address(byte[] bytes, int at) => narrow
            ? BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at))
            : BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(at));
        if (memory(peb + (narrow ? 0x10 : 0x20), pointer) is not { } link) return null;
        var parameters = Address(link, 0);
        if (parameters == 0 || memory(parameters + (narrow ? 0x24 : 0x38), 2 * pointer) is not { } text) return null;
        var length = BinaryPrimitives.ReadUInt16LittleEndian(text);
        if (length == 0 || memory(Address(text, pointer), length) is not { } chars) return null;
        var path = Encoding.Unicode.GetString(chars).TrimEnd('\\');
        return path.EndsWith(':') ? path + '\\' : path;
    }

    static IEnumerable<Endpoint> Endpoints() => Parse(Table(Ipv4), false).Concat(Parse(Table(Ipv6), true));

    static byte[] Table(int family)
    {
        var size = 0;
        Native.GetExtendedTcpTable(nint.Zero, ref size, false, family, ListenersTable, 0);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                if (Native.GetExtendedTcpTable(buffer, ref size, false, family, ListenersTable, 0) != 0) continue;
                var bytes = new byte[size];
                Marshal.Copy(buffer, bytes, 0, size);
                return bytes;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        return [];
    }

    static Facts? ReadFacts(int pid)
    {
        var handle = Native.OpenProcess(QueryLimited, false, pid);
        if (handle == 0) return Unreadable(Marshal.GetLastWin32Error());
        try
        {
            var size = 1024;
            var name = new StringBuilder(size);
            var exe = Native.QueryFullProcessImageName(handle, 0, name, ref size) ? name.ToString() : null;
            var session = Native.ProcessIdToSessionId((uint)pid, out var id) ? (int)id : -1;
            var started = Native.GetProcessTimes(handle, out var created, out _, out _, out _) ? created : 0;
            return new Facts(exe, Owner(handle), session, started);
        }
        finally { Native.CloseHandle(handle); }
    }

    static string? Owner(nint process)
    {
        if (!Native.OpenProcessToken(process, TokenQueryDuplicate, out var token)) return null;
        try
        {
            using var identity = new WindowsIdentity(token);
            return identity.User?.Value;
        }
        catch (Exception e) when (e is SecurityException or ArgumentException or Win32Exception) { return null; }
        finally { Native.CloseHandle(token); }
    }

    static string Me()
    {
        using var self = WindowsIdentity.GetCurrent();
        return self.User?.Value ?? "";
    }

    static int Session()
    {
        using var self = Process.GetCurrentProcess();
        return self.SessionId;
    }

    static string[] Programs() =>
    [
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
    ];

    static string Windows() => Environment.GetFolderPath(Environment.SpecialFolder.Windows);
}
