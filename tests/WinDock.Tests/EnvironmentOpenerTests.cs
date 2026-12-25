using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class EnvironmentOpenerTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "windock-opener-" + Guid.NewGuid().ToString("N"));

    public EnvironmentOpenerTests() => Directory.CreateDirectory(dir);

    public void Dispose()
    {
        try { Directory.Delete(dir, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    AppTile Tile(string key, bool exists = true)
    {
        var target = Path.Combine(dir, key + ".exe");
        if (exists) File.WriteAllText(target, "");
        return new AppTile(key, key, null, new PinItem { Name = key, Target = target }, AppMatch.Empty());
    }

    static AppTile Ran(AppTile tile)
    {
        tile.Windows = [new AppWindow(1, "x", null, null, false)];
        return tile;
    }

    [Fact]
    public void Pending_skips_separator_folder_missing_running_and_always_pinned_keeping_dock_order()
    {
        using var folder = new FolderStack(dir, Settings.Parse("{}"));
        var folderTile = new AppTile("f", "f", null, new PinItem { Name = "f", Target = dir }, AppMatch.Empty(), folder);
        var tiles = new DockTile[]
        {
            new SeparatorTile("sep", new PinItem { Separator = true }),
            Tile("a"),
            folderTile,
            Tile("missing", exists: false),
            Ran(Tile("running")),
            Tile("always"),
            Tile("d"),
        };

        var pending = EnvironmentOpener.Pending(tiles, t => t.Key == "always");

        Assert.Equal(["a", "d"], pending.Select(t => t.Key));
    }

    [Fact]
    public void Pending_lists_a_repeated_program_only_once()
    {
        var a = Tile("a");
        var again = Tile("a");

        Assert.Single(EnvironmentOpener.Pending([a, again], _ => false));
    }

    [Fact]
    public async Task Run_opens_in_order_waiting_between_each()
    {
        var opened = new List<string>();
        var pauses = 0;
        var sut = new EnvironmentOpener();

        var failed = await sut.Run([Tile("a"), Tile("b"), Tile("c")], t => { opened.Add(t.Key); return true; }, _ => { pauses++; return Task.CompletedTask; });

        Assert.Equal(["a", "b", "c"], opened);
        Assert.Equal(2, pauses);
        Assert.Empty(failed);
    }

    [Fact]
    public async Task Run_skips_a_program_that_got_a_window_while_waiting_without_reporting_it()
    {
        var opened = new List<string>();
        var sut = new EnvironmentOpener();
        var b = Tile("b");

        var failed = await sut.Run([Tile("a"), b, Tile("c")], t => { opened.Add(t.Key); return true; }, _ =>
        {
            Ran(b);
            return Task.CompletedTask;
        });

        Assert.Equal(["a", "c"], opened);
        Assert.Empty(failed);
    }

    [Fact]
    public async Task Run_stops_when_cancelled_in_the_middle()
    {
        var opened = new List<string>();
        var sut = new EnvironmentOpener();

        await sut.Run([Tile("a"), Tile("b"), Tile("c")], t =>
        {
            opened.Add(t.Key);
            sut.Cancel();
            return true;
        }, _ => Task.CompletedTask);

        Assert.Equal(["a"], opened);
    }

    [Fact]
    public async Task Run_stops_when_cancelled_during_the_wait()
    {
        var opened = new List<string>();
        var sut = new EnvironmentOpener();

        await sut.Run([Tile("a"), Tile("b")], t => { opened.Add(t.Key); return true; }, ct =>
        {
            sut.Cancel();
            ct.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        });

        Assert.Equal(["a"], opened);
    }

    [Fact]
    public async Task Run_failure_of_one_does_not_stop_the_others_and_is_reported()
    {
        var opened = new List<string>();
        var sut = new EnvironmentOpener();

        var failed = await sut.Run([Tile("a"), Tile("b"), Tile("c")], t => { opened.Add(t.Key); return t.Key != "b"; }, _ => Task.CompletedTask);

        Assert.Equal(["a", "b", "c"], opened);
        Assert.Equal(["b"], failed);
    }

    [Fact]
    public async Task Second_run_while_the_queue_is_going_does_nothing()
    {
        var opened = new List<string>();
        var gate = new TaskCompletionSource();
        var sut = new EnvironmentOpener();
        bool Open(AppTile t) { opened.Add(t.Key); return true; }

        var first = sut.Run([Tile("a"), Tile("b")], Open, _ => gate.Task);
        var second = await sut.Run([Tile("c")], Open, _ => Task.CompletedTask);
        gate.SetResult();
        await first;

        Assert.Empty(second);
        Assert.Equal(["a", "b"], opened);
    }

    [Fact]
    public void Warning_joins_the_names_of_the_failed_programs()
    {
        Assert.Null(EnvironmentOpener.Warning([]));
        Assert.Contains("A, B", EnvironmentOpener.Warning(["A", "B"]));
    }
}
