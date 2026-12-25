using System.Reflection;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

public class NextSwitchTests
{
    [Fact]
    public void Next_switch_is_recomputed_after_waking_in_the_same_minute_of_a_later_hour()
    {
        var main = new MainViewModel(new PresetStore(), new TaskbarService(), new Settings { AutoSwitch = false });
        var schedule = new List<Slot> { new() { Days = "Mon-Sun", Start = "10:00", End = "11:00" } };
        main.Presets.Add(new PresetViewModel(new Preset { Id = "work", Name = "Work", Schedule = schedule }, 1, _ => { }));
        var tick = typeof(MainViewModel).GetMethod("Tick", BindingFlags.NonPublic | BindingFlags.Instance)!;

        tick.Invoke(main, new object[] { new DateTime(2026, 12, 24, 10, 30, 0) });
        Assert.Contains("11:00", main.NextText);

        tick.Invoke(main, new object[] { new DateTime(2026, 12, 24, 13, 30, 0) });
        Assert.Contains("10:00", main.NextText);
    }
}
