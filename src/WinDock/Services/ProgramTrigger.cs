using WinDock.Models;

namespace WinDock.Services;

public sealed class ProgramTrigger
{
    public const int Max = 5;
    public static readonly TimeSpan Grace = TimeSpan.FromSeconds(3);

    readonly Dictionary<string, DateTime> lastSeen = new(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> dismissed = [];
    Dictionary<string, DateTime> since = [];
    string? owner;
    string? before;

    public static string? ExeOf(PinItem item)
    {
        if (item.Separator || item.IsRaw || item.IsLauncher || item.ResolvedTarget is not { } target) return null;
        var path = target;
        if (path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && ShellLinks.ReadTarget(path) is { } linked)
            path = Environment.ExpandEnvironmentVariables(linked);
        return Path.IsPathRooted(path) && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? Path.GetFileName(path) : null;
    }

    public static IEnumerable<string> Watched(Preset preset) =>
        (preset.Triggers ?? []).Where(name => !string.IsNullOrWhiteSpace(name)).Take(Max);

    public static bool Opens(Preset preset, string? exe) =>
        exe is not null && Watched(preset).Contains(Path.GetFileName(exe), StringComparer.OrdinalIgnoreCase);

    public bool Holds(IReadOnlyList<Preset> presets, Func<Preset, bool> canApply) => Effective(presets, canApply).Any();

    IEnumerable<Preset> Effective(IReadOnlyList<Preset> presets, Func<Preset, bool> canApply) =>
        presets.Where(p => since.ContainsKey(p.Id) && !dismissed.Contains(p.Id) && canApply(p));

    public void Observe(DateTime now, IReadOnlyList<Preset> presets, IEnumerable<string> running)
    {
        var watched = presets.SelectMany(Watched).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var exe in running.Where(watched.Contains)) lastSeen[exe] = now;

        var next = new Dictionary<string, DateTime>();
        foreach (var preset in presets.Where(p => Watched(p).Any(exe => IsOpen(exe, now))))
            next[preset.Id] = since.TryGetValue(preset.Id, out var at) ? at : now;
        since = next;
        dismissed.IntersectWith(since.Keys);
    }

    bool IsOpen(string exe, DateTime now) => lastSeen.TryGetValue(exe, out var seen) && (now - seen).Duration() <= Grace;

    public void ManualSwitch()
    {
        dismissed.UnionWith(since.Keys);
        owner = null;
    }

    public void Forget() => owner = null;

    public Preset? Engage(IReadOnlyList<Preset> presets, string? active, Func<Preset, bool> canApply)
    {
        var winner = Effective(presets, canApply)
            .OrderByDescending(p => since[p.Id])
            .FirstOrDefault();
        if (winner is null || winner.Id == owner) return null;
        if (owner is null) before = active;
        owner = winner.Id;
        return winner;
    }

    public Preset? Release(IReadOnlyList<Preset> presets, Preset? scheduled, string? active, Func<Preset, bool> canApply)
    {
        if (owner is null || Holds(presets, canApply)) return null;
        var back = scheduled ?? presets.FirstOrDefault(p => p.Id == before);
        owner = null;
        return back is not null && back.Id != active && canApply(back) ? back : null;
    }
}
