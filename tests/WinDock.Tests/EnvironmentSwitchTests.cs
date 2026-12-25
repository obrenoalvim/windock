using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class EnvironmentSwitchTests
{
    readonly List<string> calls = [];
    string current = "caixa";
    Action<string> beforeOutput = _ => { };

    static Slot AllWeek() => new() { Days = "Mon-Sun", Start = "00:00", End = "24:00" };

    static Preset Env(string id, string output, params Slot[] schedule) =>
        new() { Id = id, Name = id, Output = new SoundOutput { Id = output, Name = output }, Schedule = [.. schedule], Widgets = [] };

    MainViewModel Open(string closedIn, params Preset[] presets)
    {
        var vm = new MainViewModel(new PresetStore(), new TaskbarService(), new Settings { ActiveId = closedIn })
        {
            Desktop = new DesktopHooks(
                () => new Dictionary<string, string>(),
                _ => true,
                _ => true,
                () => new[] { "caixa", "fone" }.Select(id => new AudioDevice(id, id, id == current)).ToList(),
                id =>
                {
                    beforeOutput(id);
                    calls.Add(id);
                    current = id;
                    return true;
                })
        };
        foreach (var p in presets) vm.Presets.Add(new PresetViewModel(p, vm.Presets.Count + 1, _ => { }));
        vm.Active = vm.Presets.First(p => p.Id == closedIn);
        return vm;
    }

    [Fact]
    public async Task Opening_in_the_same_environment_does_not_act()
    {
        var vm = Open("jogos", Env("jogos", "fone", AllWeek()), Env("trabalho", "caixa"));
        vm.Evaluate();
        await vm.Looks;
        Assert.Empty(calls);
    }

    [Fact]
    public async Task Opening_into_another_environment_by_schedule_acts_before_any_dock_exists()
    {
        var vm = Open("trabalho", Env("jogos", "fone", AllWeek()), Env("trabalho", "caixa"));
        vm.Evaluate();
        await vm.Looks;
        Assert.Equal(new[] { "fone" }, calls);
    }

    [Fact]
    public async Task Each_switch_acts_once()
    {
        var vm = Open("trabalho", Env("trabalho", "caixa"), Env("jogos", "fone"));
        await vm.ApplyAsync(vm.Presets[1], auto: false);
        await vm.Looks;
        current = "caixa";
        await vm.ApplyAsync(vm.Presets[1], auto: false);
        vm.Evaluate();
        await vm.Looks;
        Assert.Equal(new[] { "fone" }, calls);
    }

    [Fact]
    public async Task Quick_switches_apply_in_order_and_the_last_one_wins()
    {
        using var gate = new ManualResetEventSlim();
        beforeOutput = id => { if (id == "fone") gate.Wait(TimeSpan.FromSeconds(10)); };
        var vm = Open("trabalho", Env("trabalho", "caixa"), Env("jogos", "fone"));
        await vm.ApplyAsync(vm.Presets[1], auto: false);
        await vm.ApplyAsync(vm.Presets[0], auto: false);
        gate.Set();
        await vm.Looks;
        Assert.Equal(new[] { "fone", "caixa" }, calls);
        Assert.Equal("caixa", current);
    }

    [Fact]
    public async Task With_two_docks_only_the_main_environment_acts()
    {
        var vm = Open("trabalho", Env("trabalho", "caixa"), Env("jogos", "fone"));
        using var tracker = new WindowTracker();
        using var first = new DockViewModel(vm, new ShellGuard(), "monitor-1", tracker);
        using var second = new DockViewModel(vm, new ShellGuard(), "monitor-2", tracker);

        second.Pick(vm.Presets[1]);
        await vm.Looks;
        Assert.Empty(calls);

        await vm.ApplyAsync(vm.Presets[1], auto: false);
        await vm.Looks;
        Assert.Equal(new[] { "fone" }, calls);
    }

    [Fact]
    public void Environment_added_later_gets_the_outputs_and_follows_the_language()
    {
        var vm = Open("trabalho", Env("trabalho", "caixa"));
        vm.RefreshOutputs();
        var added = new PresetViewModel(Env("jogos", "sumido"), 2, _ => { });
        vm.Presets.Add(added);
        Assert.Equal(new[] { "", "caixa", "fone", "sumido" }, added.OutputOptions.Select(o => o.Id));

        var language = Loc.Instance.Language;
        try
        {
            Loc.Instance.Set(Loc.Portuguese);
            added.RefreshText();
            Assert.Equal("Não mudar", added.OutputOptions[0].Label);
            Assert.Equal("sumido (desligada)", added.OutputOptions[^1].Label);
        }
        finally { Loc.Instance.Set(language); }
    }

    [Fact]
    public async Task Failed_save_keeps_the_old_environment_on_screen_and_in_memory()
    {
        var vm = Open("trabalho", Env("trabalho", "caixa"), Env("jogos", "fone"));
        vm.Settings.Save();
        var file = Path.Combine(Settings.Dir, "settings.json");
        File.SetAttributes(file, FileAttributes.ReadOnly);
        try
        {
            await vm.ApplyAsync(vm.Presets[1], auto: false);
            Assert.Equal("trabalho", vm.Active?.Id);
            Assert.Equal("trabalho", vm.Settings.ActiveId);
            Assert.Empty(calls);
        }
        finally { File.SetAttributes(file, FileAttributes.Normal); }
    }

    static async Task WithReadOnlySettings(MainViewModel vm, Func<Task> act)
    {
        vm.Settings.Save();
        var file = Path.Combine(Settings.Dir, "settings.json");
        File.SetAttributes(file, FileAttributes.ReadOnly);
        try { await act(); }
        finally { File.SetAttributes(file, FileAttributes.Normal); }
    }

    [Fact]
    public async Task Failed_save_after_pinning_the_taskbar_reports_the_error_instead_of_success()
    {
        var games = Env("jogos", "fone");
        games.Items.Add(new PinItem { Name = "Jogo", Target = @"C:\Games\game.exe" });
        var vm = Open("trabalho", Env("trabalho", "caixa"), games);
        vm.Settings.SyncTaskbar = true;
        vm.PinTaskbar = _ => Task.CompletedTask;
        var notices = new List<string>();
        vm.Notice += notices.Add;

        await WithReadOnlySettings(vm, () => vm.ApplyAsync(vm.Presets[1], auto: false));

        var error = Assert.Single(notices);
        Assert.Equal(error, vm.Status);
        Assert.NotEqual(Loc.F("taskbarNow", "jogos"), vm.Status);
        Assert.Equal("trabalho", vm.Active?.Id);
        Assert.Empty(calls);
    }

    [Fact]
    public async Task Deleting_the_active_environment_with_a_failed_save_shows_the_fallback()
    {
        var gone = Env("jogos", "fone");
        gone.FilePath = Path.Combine(Settings.Dir, "gone.json");
        var vm = Open("jogos", gone, Env("trabalho", "caixa"));

        await WithReadOnlySettings(vm, async () =>
        {
            vm.DeleteCommand.Execute(vm.Presets[0]);
            await vm.Looks;
        });

        Assert.Equal("trabalho", vm.Active?.Id);
        Assert.True(vm.Active?.IsActive);
        Assert.Equal("trabalho", vm.Settings.ActiveId);
    }
}
