using System.Globalization;

namespace WinDock.Services;

public sealed record Disk(string Root, string Label, long Free, long Total)
{
    public string Letter => Root.TrimEnd('\\');
    public double FreeShare => Total > 0 ? (double)Free / Total : 0;
    public double Used => 1 - FreeShare;
}

public static class Disks
{
    static readonly TimeSpan Limit = TimeSpan.FromSeconds(2);
    static readonly Dictionary<string, Task<Disk?>> Probes = new(StringComparer.OrdinalIgnoreCase);
    const long Gb = 1L << 30, Tb = 1L << 40;

    public static string SystemRoot => Path.GetPathRoot(Environment.SystemDirectory)!;

    public static string Size(long bytes, CultureInfo culture)
    {
        var gigas = (double)bytes / Gb;
        var (value, unit) = Math.Round(gigas) >= 1024 ? ((double)bytes / Tb, "TB") : (gigas, "GB");
        var rounded = Math.Round(value, 1);
        return rounded < 10
            ? $"{rounded.ToString("0.0", culture)} {unit}"
            : $"{Math.Round(value).ToString("0", culture)} {unit}";
    }

    public static IEnumerable<(string Root, Func<Disk?> Read)> Drives() =>
        DriveInfo.GetDrives().Select(d => (d.Name, (Func<Disk?>)(() => Probe(d))));

    public static async Task<IReadOnlyList<Disk>> ReadAsync(Func<IEnumerable<(string Root, Func<Disk?> Read)>> drives)
    {
        var deadline = Task.Delay(Limit);
        var listing = Task.Run(() => drives().Select(d => Start(d.Root, d.Read)).ToList());
        await Task.WhenAny(listing, deadline);
        if (!listing.IsCompletedSuccessfully) return [];
        var probes = listing.Result;
        await Task.WhenAny(Task.WhenAll(probes), deadline);
        return probes.Where(t => t.IsCompletedSuccessfully).Select(t => t.Result).OfType<Disk>().ToList();
    }

    public static Disk? Shown(IReadOnlyList<Disk> disks, string? chosen) =>
        disks.FirstOrDefault(d => d.Root.Equals(chosen ?? SystemRoot, StringComparison.OrdinalIgnoreCase))
        ?? disks.FirstOrDefault(d => d.Root.Equals(SystemRoot, StringComparison.OrdinalIgnoreCase));

    static Task<Disk?> Start(string root, Func<Disk?> read)
    {
        lock (Probes)
        {
            if (!Probes.TryGetValue(root, out var probe) || probe.IsCompleted) Probes[root] = probe = Task.Run(read);
            return probe;
        }
    }

    static Disk? Probe(DriveInfo drive)
    {
        try
        {
            if (drive.DriveType is not (DriveType.Fixed or DriveType.Removable) || !drive.IsReady) return null;
            return new Disk(drive.RootDirectory.FullName, drive.VolumeLabel, drive.AvailableFreeSpace, drive.TotalSize);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
