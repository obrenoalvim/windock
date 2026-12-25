using System.ComponentModel;
using System.Runtime.InteropServices;
using WinDock.Services;

namespace WinDock.Tests;

public class ShellRecoveryTests
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool CreateHardLinkW(string link, string existing, nint security);

    [Fact]
    public void Cover_still_fades_when_the_screen_cannot_be_captured()
    {
        var faded = false;

        TaskbarCover.FadeWhenSettled(() => throw new Win32Exception(5), () => faded = true);

        Assert.True(faded);
    }

    [Fact]
    public void Cover_stays_when_a_newer_switch_took_over()
    {
        var faded = false;

        TaskbarCover.FadeWhenSettled(() => false, () => faded = true);

        Assert.False(faded);
    }

    [Fact]
    public void Cover_closes_what_it_opened_when_the_next_monitor_fails()
    {
        var rolledBack = false;

        Assert.Throws<Win32Exception>(() => TaskbarCover.AllOrNothing([1, 2], n => { if (n == 2) throw new Win32Exception(5); }, () => rolledBack = true));

        Assert.True(rolledBack);
    }

    [Fact]
    public void Shell_state_is_replaced_instead_of_rewritten_in_place()
    {
        InTemp(dir =>
        {
            ShellState.FilePath = Path.Combine(dir, "shell-state.json");
            File.WriteAllText(ShellState.FilePath, "previous");
            var witness = Path.Combine(dir, "witness");
            Assert.True(CreateHardLinkW(witness, ShellState.FilePath, 0));

            new ShellState { TaskbarHidden = true }.Save();

            Assert.Equal("previous", File.ReadAllText(witness));
            Assert.True(ShellState.Load()!.TaskbarHidden);
        });
    }

    [Fact]
    public void Shell_state_that_cannot_be_saved_does_not_throw()
    {
        InTemp(dir =>
        {
            var file = Path.Combine(dir, "not-a-folder");
            File.WriteAllText(file, "");
            ShellState.FilePath = Path.Combine(file, "shell-state.json");

            new ShellGuard().SetHiddenWindows([1]);
        });
    }

    [Fact]
    public void Hidden_window_is_shown_only_to_the_process_that_owned_it()
    {
        var started = new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc);
        var saved = new HiddenWindow(10, 500, started);

        Assert.True(HiddenWindow.Owns(saved, saved with { }));
        Assert.False(HiddenWindow.Owns(saved, saved with { Pid = 501 }));
        Assert.False(HiddenWindow.Owns(saved, saved with { Started = started.AddHours(1) }));
        Assert.False(HiddenWindow.Owns(saved, new HiddenWindow(10, 0, default)));
    }

    [Fact]
    public void Windows_hidden_by_the_previous_version_come_back_after_an_update()
    {
        InTemp(dir =>
        {
            ShellState.FilePath = Path.Combine(dir, "shell-state.json");
            var owned = new HiddenWindow(30, 500, new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc));
            new ShellState { HiddenWindows = [10, 20], Hidden = [owned, owned with { Handle = 40 }] }.Save();
            var back = ShellState.Load()!;

            Assert.Equal([30, 10, 20], back.ToShow(h => h == 30 ? owned : new HiddenWindow(h, 7, default)));
        });
    }

    [Fact]
    public async Task Badge_database_is_read_off_the_caller_thread_and_one_read_at_a_time()
    {
        using var release = new ManualResetEventSlim();
        var reads = 0;
        IReadOnlyDictionary<string, int>? Slow()
        {
            Interlocked.Increment(ref reads);
            release.Wait(TimeSpan.FromSeconds(2));
            return null;
        }

        var first = Badges.Refresh(Slow);
        Assert.False(first.IsCompleted);
        var second = Badges.Refresh(Slow);
        release.Set();
        await Task.WhenAll(first, second);

        Assert.Equal(1, reads);
    }

    [Fact]
    public void Explorer_of_another_user_session_is_left_alone() =>
        Assert.Equal([1, 1], TaskbarService.InSession([1, 2, 1], s => s, 1));

    static void InTemp(Action<string> test)
    {
        var dir = Path.Combine(Path.GetTempPath(), "windock-shell-" + Guid.NewGuid().ToString("N"));
        var before = ShellState.FilePath;
        Directory.CreateDirectory(dir);
        try { test(dir); }
        finally
        {
            ShellState.FilePath = before;
            Directory.Delete(dir, true);
        }
    }
}
