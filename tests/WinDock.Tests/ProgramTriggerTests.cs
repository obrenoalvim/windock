using System.Text.Json;
using WinDock.Models;
using WinDock.Services;

namespace WinDock.Tests;

public class ProgramTriggerTests
{
    static readonly DateTime T0 = new(2026, 10, 7, 9, 0, 0);
    static readonly Preset Work = new() { Id = "work", Name = "Work" };
    static readonly Func<Preset, bool> Any = _ => true;

    static Preset Env(string id, params string[] exes) => new() { Id = id, Name = id, Triggers = [.. exes] };

    [Fact]
    public void Exe_keeps_only_the_file_name()
    {
        var item = new PinItem { Name = "Game", Target = @"C:\Games\Bin\game.exe" };
        Assert.Equal("game.exe", ProgramTrigger.ExeOf(item));
    }

    [Fact]
    public void Sites_store_apps_and_separators_cannot_trigger()
    {
        Assert.Null(ProgramTrigger.ExeOf(new PinItem { Name = "Site", Target = "https://example.com/game.exe" }));
        Assert.Null(ProgramTrigger.ExeOf(new PinItem { Name = "Store", Target = @"C:\Windows\explorer.exe", Args = @"shell:AppsFolder\Pub.App!App", AppId = "Pub.App!App" }));
        Assert.Null(ProgramTrigger.ExeOf(new PinItem { Separator = true }));
    }

    [Fact]
    public void Open_program_turns_on_its_environment()
    {
        var p = new ProgramTrigger();
        Preset[] presets = [Work, Env("games", "game.exe")];
        p.Observe(T0, presets, ["game.exe"]);
        Assert.Equal("games", p.Engage(presets, "work", Any)?.Id);
    }

    [Fact]
    public void Program_already_open_at_start_counts()
    {
        var p = new ProgramTrigger();
        Preset[] presets = [Work, Env("games", "game.exe")];
        p.Observe(T0, presets, ["other.exe", "game.exe"]);
        Assert.Equal("games", p.Engage(presets, "work", Any)?.Id);
    }

    [Fact]
    public void Last_opened_program_wins_between_two_triggers()
    {
        var p = new ProgramTrigger();
        Preset[] presets = [Env("a", "a.exe"), Env("b", "b.exe")];
        p.Observe(T0, presets, ["a.exe"]);
        Assert.Equal("a", p.Engage(presets, null, Any)?.Id);
        p.Observe(T0.AddSeconds(10), presets, ["a.exe", "b.exe"]);
        Assert.Equal("b", p.Engage(presets, "a", Any)?.Id);
    }

    [Fact]
    public void Same_instant_ties_go_to_list_order()
    {
        var p = new ProgramTrigger();
        Preset[] presets = [Env("a", "a.exe"), Env("b", "b.exe")];
        p.Observe(T0, presets, ["a.exe", "b.exe"]);
        Assert.Equal("a", p.Engage(presets, null, Any)?.Id);
    }

    [Fact]
    public void Program_that_blinks_under_the_grace_does_not_switch_twice()
    {
        var p = new ProgramTrigger();
        Preset[] presets = [Work, Env("games", "game.exe")];
        p.Observe(T0, presets, ["game.exe"]);
        Assert.Equal("games", p.Engage(presets, "work", Any)?.Id);
        p.Observe(T0.AddSeconds(1), presets, []);
        p.Observe(T0.AddSeconds(2), presets, ["game.exe"]);
        p.Observe(T0.AddSeconds(4), presets, []);
        Assert.Null(p.Engage(presets, "games", Any));
        Assert.True(p.Holds(presets, Any));
        Assert.Null(p.Release(presets, Work, "games", Any));
    }

    [Fact]
    public void Environment_returns_to_the_schedule_after_the_program_closes()
    {
        var p = new ProgramTrigger();
        Preset[] presets = [Work, Env("games", "game.exe")];
        p.Observe(T0, presets, ["game.exe"]);
        p.Engage(presets, "work", Any);
        p.Observe(T0.AddSeconds(10), presets, []);
        Assert.False(p.Holds(presets, Any));
        Assert.Equal("work", p.Release(presets, Work, "games", Any)?.Id);
    }

    [Fact]
    public void Without_schedule_returns_to_the_environment_before_the_trigger()
    {
        var p = new ProgramTrigger();
        Preset[] presets = [Work, Env("games", "game.exe")];
        p.Observe(T0, presets, ["game.exe"]);
        p.Engage(presets, "work", Any);
        p.Observe(T0.AddSeconds(10), presets, []);
        Assert.Equal("work", p.Release(presets, null, "games", Any)?.Id);
    }

    [Fact]
    public void Manual_switch_is_not_pulled_back_while_the_program_stays_open()
    {
        var p = new ProgramTrigger();
        Preset[] presets = [Work, Env("games", "game.exe")];
        p.Observe(T0, presets, ["game.exe"]);
        p.Engage(presets, "work", Any);
        p.ManualSwitch();
        p.Observe(T0.AddSeconds(5), presets, ["game.exe"]);
        Assert.Null(p.Engage(presets, "work", Any));
        Assert.Null(p.Release(presets, Work, "work", Any));
        Assert.False(p.Holds(presets, Any));
        p.Observe(T0.AddSeconds(10), presets, []);
        Assert.Null(p.Release(presets, Work, "other", Any));
        p.Observe(T0.AddSeconds(20), presets, ["game.exe"]);
        Assert.Equal("games", p.Engage(presets, "other", Any)?.Id);
        p.Observe(T0.AddSeconds(30), presets, []);
        Assert.Null(p.Release([Work, presets[1]], null, "games", Any));
    }

    [Fact]
    public void A_clock_that_goes_back_does_not_keep_a_closed_program_open()
    {
        var p = new ProgramTrigger();
        Preset[] presets = [Work, Env("games", "game.exe")];
        p.Observe(T0, presets, ["game.exe"]);
        p.Engage(presets, "work", Any);
        p.Observe(T0.AddHours(-2), presets, []);
        Assert.Equal("work", p.Release(presets, null, "games", Any)?.Id);
    }

    [Fact]
    public void Turning_the_automatic_switch_off_forgets_the_way_back()
    {
        var p = new ProgramTrigger();
        Preset[] presets = [Work, Env("games", "game.exe")];
        p.Observe(T0, presets, ["game.exe"]);
        p.Engage(presets, "work", Any);
        p.Forget();
        p.Observe(T0.AddSeconds(10), presets, []);
        Assert.Null(p.Release(presets, null, "games", Any));
    }

    [Fact]
    public void Unusable_trigger_does_not_keep_a_closed_one_from_releasing()
    {
        var p = new ProgramTrigger();
        Preset[] presets = [Work, Env("games", "game.exe"), Env("empty", "other.exe")];
        Func<Preset, bool> usable = x => x.Id != "empty";
        p.Observe(T0, presets, ["game.exe", "other.exe"]);
        Assert.Equal("games", p.Engage(presets, "work", usable)?.Id);
        p.Observe(T0.AddSeconds(10), presets, ["other.exe"]);
        Assert.False(p.Holds(presets, usable));
        Assert.Equal("work", p.Release(presets, Work, "games", usable)?.Id);
    }

    [Fact]
    public void Program_in_a_window_hidden_by_the_dock_still_counts_as_open()
    {
        var p = new ProgramTrigger();
        Preset[] presets = [Work, Env("games", "game.exe")];
        AppWindow game = new(1, "Game", @"C:\Games\game.exe", null, false);
        var open = WindowTracker.WithHidden([], [game]).Select(w => Path.GetFileName(w.Exe!));
        p.Observe(T0, presets, ["game.exe"]);
        p.Engage(presets, "work", Any);
        p.Observe(T0.AddSeconds(10), presets, open);
        Assert.True(p.Holds(presets, Any));
        Assert.Null(p.Release(presets, Work, "games", Any));
    }

    [Fact]
    public void Trigger_program_of_the_environment_is_recognized_by_its_window()
    {
        var games = Env("games", "game.exe");
        Assert.True(ProgramTrigger.Opens(games, @"C:\Games\GAME.exe"));
        Assert.False(ProgramTrigger.Opens(games, @"C:\Apps\editor.exe"));
        Assert.False(ProgramTrigger.Opens(games, null));
    }

    [Fact]
    public void Engage_waits_while_the_environment_cannot_be_applied()
    {
        var p = new ProgramTrigger();
        Preset[] presets = [Work, Env("games", "game.exe")];
        p.Observe(T0, presets, ["game.exe"]);
        Assert.Null(p.Engage(presets, "work", _ => false));
        Assert.False(p.Holds(presets, _ => false));
        Assert.Equal("games", p.Engage(presets, "work", Any)?.Id);
    }

    [Fact]
    public void Deleted_environment_does_not_break_the_release()
    {
        var p = new ProgramTrigger();
        Preset[] presets = [Work, Env("games", "game.exe")];
        p.Observe(T0, presets, ["game.exe"]);
        p.Engage(presets, "work", Any);
        Preset[] without = [Work];
        p.Observe(T0.AddSeconds(10), without, []);
        Assert.False(p.Holds(without, Any));
        Assert.Null(p.Release(without, null, "work", Any));
    }

    [Fact]
    public void Way_back_that_cannot_be_applied_does_not_block_the_next_trigger()
    {
        var p = new ProgramTrigger();
        Preset[] presets = [Work, Env("games", "game.exe")];
        Func<Preset, bool> noWork = x => x.Id != "work";
        p.Observe(T0, presets, ["game.exe"]);
        Assert.Equal("games", p.Engage(presets, "work", Any)?.Id);
        p.Observe(T0.AddSeconds(10), presets, []);
        Assert.Null(p.Release(presets, Work, "games", noWork));
        p.Observe(T0.AddSeconds(20), presets, ["game.exe"]);
        Assert.Equal("games", p.Engage(presets, "work", Any)?.Id);
    }

    [Fact]
    public void Only_the_first_five_non_blank_names_are_watched()
    {
        var preset = Env("x", "a.exe", " ", "b.exe", "c.exe", "d.exe", "e.exe", "f.exe");
        Assert.Equal(new[] { "a.exe", "b.exe", "c.exe", "d.exe", "e.exe" }, ProgramTrigger.Watched(preset).ToList());
    }

    [Fact]
    public void Environment_file_without_the_field_has_no_triggers()
    {
        var preset = JsonSerializer.Deserialize<Preset>("{\"Id\":\"old\"}", Json.Options)!;
        Assert.Empty(ProgramTrigger.Watched(preset));
    }

    [Fact]
    public void Export_leaves_the_triggers_out()
    {
        var text = PresetShare.Export(Env("share", "game.exe"));
        Assert.DoesNotContain("game.exe", text);
    }
}
