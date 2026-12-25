using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

public class KeepAwakeTests
{
    static readonly DateTime Now = new(2026, 12, 23, 14, 0, 0);
    const uint Released = 0x80000000, Held = 0x80000000 | 0x1 | 0x2;

    static (KeepAwake Keep, List<uint> Calls) Setup()
    {
        var calls = new List<uint>();
        return (new KeepAwake(flags => { calls.Add(flags); return flags; }), calls);
    }

    static KeepAwakeWidget Widget(KeepAwake keep, string key = "awake") =>
        new(key, new WidgetSpec { Kind = WidgetSpec.Awake }, keep);

    [Fact]
    public void Click_turns_on_without_end_and_keeps_the_system_awake()
    {
        var (keep, calls) = Setup();
        var awake = Widget(keep);
        awake.Click(Now);
        Assert.True(keep.On);
        Assert.Null(keep.Until);
        Assert.Equal(Held, calls.Last());
        awake.Tick(Now);
        Assert.Equal(Loc.T("awakeForever"), awake.Tip);
    }

    [Fact]
    public void Click_again_turns_off_and_lets_the_system_sleep()
    {
        var (keep, calls) = Setup();
        var awake = Widget(keep);
        awake.Click(Now);
        awake.Click(Now);
        Assert.False(keep.On);
        Assert.Equal(Released, calls.Last());
        awake.Tick(Now);
        Assert.Equal(Loc.T("awakeHint"), awake.Tip);
    }

    [Fact]
    public void Wheel_is_ignored_while_off_so_the_dock_can_switch_environments()
    {
        var (keep, _) = Setup();
        var awake = Widget(keep);
        Assert.False(awake.Wheel(1));
        Assert.False(keep.On);
    }

    [Fact]
    public void Wheel_walks_the_durations_and_stops_at_the_ends()
    {
        var (keep, _) = Setup();
        keep.Toggle();
        keep.Wheel(-1, Now);
        Assert.Equal(Now.AddHours(4).ToUniversalTime(), keep.Until);
        keep.Wheel(-1, Now);
        Assert.Equal(Now.AddHours(2).ToUniversalTime(), keep.Until);
        keep.Wheel(-1, Now);
        Assert.Equal(Now.AddHours(1).ToUniversalTime(), keep.Until);
        keep.Wheel(-1, Now);
        Assert.Equal(Now.AddMinutes(30).ToUniversalTime(), keep.Until);
        keep.Wheel(-5, Now);
        Assert.Equal(Now.AddMinutes(30).ToUniversalTime(), keep.Until);
        keep.Wheel(10, Now);
        Assert.Null(keep.Until);
        Assert.True(keep.On);
    }

    [Fact]
    public void A_timed_session_lasts_real_time_whatever_the_clock_offset()
    {
        var (keep, _) = Setup();
        keep.Toggle();
        var now = new DateTime(2026, 10, 12, 9, 0, 0, DateTimeKind.Local);
        keep.Wheel(-4, now);
        Assert.False(keep.Expire(now.ToUniversalTime().AddMinutes(29)));
        Assert.True(keep.Expire(now.ToUniversalTime().AddMinutes(31)));
    }

    [Fact]
    public void Turning_on_again_starts_without_end()
    {
        var (keep, _) = Setup();
        keep.Toggle();
        keep.Wheel(-2, Now);
        keep.Toggle();
        keep.Toggle();
        Assert.True(keep.On);
        Assert.Null(keep.Until);
    }

    [Fact]
    public void Timed_session_turns_itself_off_at_the_end_and_raises_once()
    {
        var (keep, calls) = Setup();
        var awake = Widget(keep);
        var alerts = new List<string>();
        awake.Alert += alerts.Add;
        awake.Click(Now);
        keep.Wheel(-4, Now);
        awake.Tick(Now.AddMinutes(29));
        Assert.True(keep.On);
        Assert.Empty(alerts);
        awake.Tick(Now.AddMinutes(30));
        Assert.False(keep.On);
        Assert.Equal(Released, calls.Last());
        var alert = Assert.Single(alerts);
        Assert.Equal(Loc.T("awakeEnded"), alert);
        awake.Tick(Now.AddMinutes(31));
        Assert.Single(alerts);
    }

    [Fact]
    public void Due_wakes_at_most_once_a_minute_and_only_while_a_timer_runs()
    {
        var (keep, _) = Setup();
        var awake = Widget(keep);
        Assert.Equal(DateTime.MaxValue, awake.Due(Now));
        awake.Click(Now);
        Assert.Equal(DateTime.MaxValue, awake.Due(Now));
        keep.Wheel(-4, Now);
        Assert.Equal(Now.AddMinutes(1), awake.Due(Now));
        Assert.Equal(Now.AddMinutes(30), awake.Due(Now.AddMinutes(29).AddSeconds(30)));
    }

    [Fact]
    public void Tip_shows_the_end_time_for_a_timed_session()
    {
        var (keep, _) = Setup();
        var awake = Widget(keep);
        awake.Click(Now);
        keep.Wheel(-4, Now);
        awake.Tick(Now);
        Assert.Equal(Loc.F("awakeUntil", Now.AddMinutes(30).ToString("HH:mm", Loc.Instance.Culture)), awake.Tip);
    }

    [Theory]
    [InlineData(-3, 30, "1h00")]
    [InlineData(-2, 30, "2h00")]
    [InlineData(-3, 60, "59m")]
    [InlineData(-2, 90, "1h59")]
    public void Time_left_rounds_up_to_the_minute_before_splitting_into_hours(int steps, int elapsedSeconds, string shown)
    {
        var (keep, _) = Setup();
        var awake = Widget(keep);
        awake.Click(Now);
        keep.Wheel(steps, Now);
        awake.Tick(Now.AddSeconds(elapsedSeconds));
        Assert.Equal(shown, awake.Remaining);
    }

    [Fact]
    public void Widgets_on_the_same_state_see_each_other()
    {
        var (keep, _) = Setup();
        var first = Widget(keep, "a");
        var second = Widget(keep, "b");
        first.Click(Now);
        Assert.Equal(DateTime.MinValue, second.DueAt);
        second.Tick(Now);
        Assert.Equal(Loc.T("awakeForever"), second.Tip);
        second.Click(Now);
        first.Tick(Now);
        Assert.False(keep.On);
        Assert.Equal(Loc.T("awakeHint"), first.Tip);
    }

    [Fact]
    public void Releasing_the_last_holder_lets_the_system_sleep()
    {
        var (keep, calls) = Setup();
        keep.Hold();
        keep.Hold();
        Widget(keep).Click(Now);
        keep.Release();
        Assert.True(keep.On);
        keep.Release();
        Assert.False(keep.On);
        Assert.Equal(Released, calls.Last());
    }
}
