using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class TriggerSwitchTests
{
    static Slot AllWeek() => new() { Days = "Mon-Sun", Start = "00:00", End = "24:00" };

    [Fact]
    public void Manual_switch_frees_the_schedule_while_the_program_stays_open()
    {
        var vm = new MainViewModel(new PresetStore(), new TaskbarService(), Settings.Parse("{}"));
        Preset work = new() { Id = "work", Name = "Work", Schedule = [AllWeek()] };
        Preset night = new() { Id = "night", Name = "Night" };
        Preset study = new() { Id = "study", Name = "Study" };
        Preset games = new() { Id = "games", Name = "Games", Triggers = ["game.exe"] };
        foreach (var p in new[] { work, night, study, games }) vm.Presets.Add(new PresetViewModel(p, vm.Presets.Count + 1, _ => { }));
        List<AppWindow> windows = [];
        vm.OpenWindows = () => windows;

        vm.Evaluate();
        Assert.Equal("work", vm.Settings.ActiveId);
        windows.Add(new AppWindow(1, "Game", @"C:\Games\game.exe", null, false));
        vm.Evaluate();
        Assert.Equal("games", vm.Settings.ActiveId);

        vm.ApplyCommand.Execute(vm.Presets[2]);
        vm.Evaluate();
        Assert.Equal("study", vm.Settings.ActiveId);

        work.Schedule = [];
        night.Schedule = [AllWeek()];
        vm.Evaluate();
        Assert.Equal("night", vm.Settings.ActiveId);
    }
}
