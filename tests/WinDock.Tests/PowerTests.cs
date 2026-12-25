using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class PowerTests
{
    const long Minute = 60_000;

    sealed class Clock
    {
        public long Now = 1_000_000;
    }

    static Power Make(Clock clock, List<PowerAction> runs, bool accept = true) =>
        new(action => { runs.Add(action); return accept; }, () => clock.Now);

    static PowerWidget Widget(Power power, string key = "power") =>
        new(key, new WidgetSpec { Kind = WidgetSpec.Power }, power);

    [Fact]
    public void Lock_and_suspend_run_on_the_click()
    {
        var clock = new Clock();
        var runs = new List<PowerAction>();
        var power = Make(clock, runs);
        Assert.Equal(PowerEvent.Done, power.Press(PowerAction.Lock, clock.Now));
        Assert.Equal(PowerEvent.Done, power.Press(PowerAction.Suspend, clock.Now));
        Assert.Equal(new[] { PowerAction.Lock, PowerAction.Suspend }, runs);
    }

    [Fact]
    public void Sign_out_needs_a_second_press_after_the_gap_and_a_double_click_does_not_confirm()
    {
        var clock = new Clock();
        var runs = new List<PowerAction>();
        var power = Make(clock, runs);
        Assert.Equal(PowerEvent.Armed, power.Press(PowerAction.SignOut, clock.Now));
        Assert.Equal(PowerAction.SignOut, power.Pending(clock.Now));
        clock.Now += 100;
        Assert.Equal(PowerEvent.None, power.Press(PowerAction.SignOut, clock.Now));
        Assert.Empty(runs);
        clock.Now += Power.GapMs;
        Assert.Equal(PowerEvent.Done, power.Press(PowerAction.SignOut, clock.Now));
        Assert.Equal(new[] { PowerAction.SignOut }, runs);
        Assert.Null(power.Pending(clock.Now));
    }

    [Fact]
    public void The_confirmation_goes_back_to_normal_after_five_seconds()
    {
        var clock = new Clock();
        var runs = new List<PowerAction>();
        var power = Make(clock, runs);
        power.Press(PowerAction.Restart, clock.Now);
        clock.Now += Power.ConfirmMs;
        Assert.Null(power.Pending(clock.Now));
        Assert.Equal(PowerEvent.Armed, power.Press(PowerAction.Restart, clock.Now));
        Assert.Empty(runs);
    }

    [Fact]
    public void A_scheduled_shutdown_warns_once_a_minute_before_and_fires_once()
    {
        var clock = new Clock();
        var runs = new List<PowerAction>();
        var power = Make(clock, runs);
        power.Schedule(PowerAction.Shutdown, 15, clock.Now);
        Assert.Equal(TimeSpan.FromMinutes(15), power.Left(clock.Now));
        clock.Now += 14 * Minute;
        Assert.Equal(PowerEvent.Warn, power.Tick(clock.Now));
        Assert.Equal(PowerEvent.None, power.Tick(clock.Now + 1000));
        Assert.Empty(runs);
        clock.Now += Minute;
        Assert.Equal(PowerEvent.Done, power.Tick(clock.Now));
        Assert.Equal(PowerEvent.None, power.Tick(clock.Now + 1000));
        Assert.Equal(new[] { PowerAction.Shutdown }, runs);
        Assert.Null(power.Left(clock.Now));
    }

    [Fact]
    public void Cancel_removes_the_schedule_and_nothing_fires()
    {
        var clock = new Clock();
        var runs = new List<PowerAction>();
        var power = Make(clock, runs);
        power.Schedule(PowerAction.Shutdown, 30, clock.Now);
        power.Cancel();
        Assert.Null(power.Left(clock.Now));
        clock.Now += 31 * Minute;
        Assert.Equal(PowerEvent.None, power.Tick(clock.Now));
        Assert.Empty(runs);
    }

    [Fact]
    public void After_a_suspend_that_passes_the_time_the_schedule_is_dropped_and_never_fires_late()
    {
        var clock = new Clock();
        var runs = new List<PowerAction>();
        var power = Make(clock, runs);
        power.Schedule(PowerAction.Shutdown, 15, clock.Now);
        clock.Now += 2 * 60 * Minute;
        Assert.Equal(PowerEvent.Missed, power.Tick(clock.Now));
        Assert.Null(power.Left(clock.Now));
        Assert.Empty(runs);
    }

    [Fact]
    public void Waking_up_right_after_the_time_without_the_warning_never_shuts_down()
    {
        var clock = new Clock();
        var runs = new List<PowerAction>();
        var power = Make(clock, runs);
        power.Schedule(PowerAction.Shutdown, 15, clock.Now);
        clock.Now += 15 * Minute + 3000;
        Assert.Equal(PowerEvent.Missed, power.Tick(clock.Now));
        Assert.Null(power.Left(clock.Now));
        Assert.Empty(runs);
    }

    [Fact]
    public void Presses_closer_than_the_gap_never_confirm_however_long_they_go_on()
    {
        var clock = new Clock();
        var runs = new List<PowerAction>();
        var power = Make(clock, runs);
        for (var i = 0; i < 30; i++)
        {
            power.Press(PowerAction.Shutdown, clock.Now);
            clock.Now += 500;
        }
        Assert.Empty(runs);
    }

    [Fact]
    public void The_confirmation_time_left_shrinks_from_the_first_press()
    {
        var clock = new Clock();
        var power = Make(clock, []);
        power.Press(PowerAction.Restart, clock.Now);
        Assert.Equal(TimeSpan.FromSeconds(2), power.ConfirmLeft(clock.Now + 3000));
        Assert.Equal(TimeSpan.Zero, power.ConfirmLeft(clock.Now + Power.ConfirmMs));
    }

    [Fact]
    public void The_schedule_counts_down_on_its_own_timer_with_no_widget()
    {
        var clock = new Clock();
        var runs = new List<PowerAction>();
        TimeSpan? wait = null;
        Action? due = null;
        var power = new Power(action => { runs.Add(action); return true; }, () => clock.Now, (next, then) => (wait, due) = (next, then));
        var reports = new List<PowerEvent>();
        power.Reported += reports.Add;
        power.Schedule(PowerAction.Shutdown, 15, clock.Now);
        for (var i = 0; i < 40 && wait is { } span; i++)
        {
            clock.Now += (long)span.TotalMilliseconds;
            due!();
        }
        Assert.Null(wait);
        Assert.Equal(new[] { PowerEvent.Warn }, reports);
        Assert.Equal(new[] { PowerAction.Shutdown }, runs);
    }

    [Fact]
    public void A_refused_shutdown_is_reported()
    {
        var clock = new Clock();
        var power = Make(clock, [], accept: false);
        var reports = new List<PowerEvent>();
        power.Reported += reports.Add;
        power.Schedule(PowerAction.Shutdown, 15, clock.Now);
        clock.Now += 14 * Minute;
        power.Tick(clock.Now);
        clock.Now += Minute;
        power.Tick(clock.Now);
        Assert.Equal(new[] { PowerEvent.Warn, PowerEvent.Refused }, reports);
    }

    [Fact]
    public void Two_widgets_show_the_same_schedule_and_their_ticks_fire_nothing()
    {
        var clock = new Clock();
        var runs = new List<PowerAction>();
        var power = Make(clock, runs);
        var first = Widget(power, "power:1");
        var second = Widget(power, "power:2");
        first.Schedule(PowerAction.Shutdown, 15);
        first.Tick(DateTime.Now);
        second.Tick(DateTime.Now);
        Assert.Equal("15m", first.Remaining);
        Assert.Equal("15m", second.Remaining);
        clock.Now += 15 * Minute;
        second.Tick(DateTime.Now);
        Assert.Empty(runs);
    }

    [Fact]
    public void Switching_the_action_and_extending_run_the_new_action_later()
    {
        var clock = new Clock();
        var runs = new List<PowerAction>();
        var power = Make(clock, runs);
        power.Schedule(PowerAction.Lock, 10, clock.Now);
        power.Schedule(PowerAction.Suspend, 30, clock.Now);
        Assert.Equal(PowerAction.Suspend, power.ScheduledAction);
        clock.Now += 20 * Minute;
        power.Extend(clock.Now);
        Assert.Equal(TimeSpan.FromMinutes(25), power.Left(clock.Now));
        clock.Now += 24 * Minute;
        Assert.Equal(PowerEvent.Warn, power.Tick(clock.Now));
        clock.Now += Minute;
        Assert.Equal(PowerEvent.Done, power.Tick(clock.Now));
        Assert.Equal(new[] { PowerAction.Suspend }, runs);
    }

    [Fact]
    public void A_full_screen_app_postpones_the_action_by_fifteen_minutes_instead_of_running_it()
    {
        var clock = new Clock();
        var runs = new List<PowerAction>();
        var power = new Power(action => { runs.Add(action); return true; }, () => clock.Now, null, () => true);
        power.Schedule(PowerAction.Shutdown, 15, clock.Now);
        clock.Now += 14 * Minute;
        power.Tick(clock.Now);
        clock.Now += Minute;
        Assert.Equal(PowerEvent.Postponed, power.Tick(clock.Now));
        Assert.Empty(runs);
        Assert.Equal(TimeSpan.FromMinutes(15), power.Left(clock.Now));
        Assert.True(power.Postponed);
        Assert.False(power.Warning);
        power.Cancel();
        Assert.False(power.Postponed);
    }

    [Fact]
    public void A_one_minute_schedule_warns_at_once_and_runs_on_its_own_timer()
    {
        var clock = new Clock();
        var runs = new List<PowerAction>();
        TimeSpan? wait = null;
        Action? due = null;
        var power = new Power(action => { runs.Add(action); return true; }, () => clock.Now, (next, then) => (wait, due) = (next, then));
        var reports = new List<PowerEvent>();
        power.Reported += reports.Add;
        power.Schedule(PowerAction.Shutdown, 1, clock.Now);
        Assert.Equal(new[] { PowerEvent.Warn }, reports);
        Assert.True(power.Warning);
        clock.Now += (long)wait!.Value.TotalMilliseconds;
        due!();
        Assert.Equal(new[] { PowerAction.Shutdown }, runs);
        Assert.Equal(new[] { PowerEvent.Warn }, reports);
        Assert.False(power.Warning);
    }

    [Theory]
    [InlineData(Loc.English, "Sleep at ")]
    [InlineData(Loc.Portuguese, "Suspender às ")]
    public void The_tip_names_the_scheduled_action(string language, string start)
    {
        var before = Loc.Instance.Language;
        try
        {
            Loc.Instance.Set(language);
            var widget = Widget(Make(new Clock(), []));
            widget.Schedule(PowerAction.Suspend, 30);
            widget.Tick(DateTime.Now);
            Assert.StartsWith(start, widget.Tip);
        }
        finally
        {
            Loc.Instance.Set(before);
        }
    }

    [Fact]
    public void Cancelling_in_the_last_instant_keeps_the_action_from_running()
    {
        var clock = new Clock();
        var runs = new List<PowerAction>();
        var power = Make(clock, runs);
        power.Schedule(PowerAction.Lock, 1, clock.Now);
        clock.Now += Minute - 1;
        power.Tick(clock.Now);
        power.Cancel();
        clock.Now += 1;
        Assert.Equal(PowerEvent.None, power.Tick(clock.Now));
        Assert.Empty(runs);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(720, true)]
    [InlineData(721, false)]
    public void The_minutes_field_takes_one_to_seven_hundred_twenty(int minutes, bool valid) =>
        Assert.Equal(valid, Power.ValidMinutes(minutes));

    [Fact]
    public void A_film_left_playing_does_not_keep_the_pc_on()
    {
        Assert.True(Power.Busy(true, TimeSpan.FromMinutes(2)));
        Assert.False(Power.Busy(true, TimeSpan.FromMinutes(40)));
        Assert.False(Power.Busy(false, TimeSpan.Zero));
    }
}
