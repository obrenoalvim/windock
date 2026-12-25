using WinDock.Services;

namespace WinDock.ViewModels;

public sealed class EnvironmentOpener
{
    CancellationTokenSource? cancel;

    public static IReadOnlyList<AppTile> Pending(IEnumerable<DockTile> tiles, Func<AppTile, bool> alwaysPinned) =>
        DockViewModel.Apps(tiles)
            .Where(t => t.Pin is { Exists: true } && !t.IsFolder && !t.IsRunning && !alwaysPinned(t))
            .DistinctBy(t => t.Key)
            .ToList();

    public static string? Warning(IReadOnlyList<string> failed) =>
        failed.Count == 0 ? null : Loc.F("batchFailed", string.Join(", ", failed));

    public async Task<IReadOnlyList<string>> Run(IReadOnlyList<AppTile> queue, Func<AppTile, bool> open, Func<CancellationToken, Task> pause)
    {
        if (cancel is not null) return [];
        var source = cancel = new CancellationTokenSource();
        var failed = new List<string>();
        try
        {
            for (var i = 0; i < queue.Count && !source.IsCancellationRequested; i++)
            {
                if (i > 0)
                {
                    try { await pause(source.Token); }
                    catch (OperationCanceledException) { break; }
                }
                if (!queue[i].IsRunning && !open(queue[i])) failed.Add(queue[i].Name);
            }
        }
        finally
        {
            cancel = null;
            source.Dispose();
        }
        return failed;
    }

    public void Cancel() => cancel?.Cancel();
}
