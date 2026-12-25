using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

public class IntervalTests
{
    static readonly DateTime Start = new(2026, 12, 24, 10, 0, 0, DateTimeKind.Utc);
    static readonly IntervalPlan Plan = new(10, 40, 20, 3);
    static readonly TimeSpan Total = TimeSpan.FromSeconds(170);

    [Fact]
    public void Phases_come_in_order_and_there_is_no_rest_after_the_last_effort()
    {
        var steps = Intervals.Steps(Plan).Select(s => (s.Phase, s.Series, (int)s.Start.TotalSeconds, (int)s.Length.TotalSeconds));
        Assert.Equal(
            new[] { (IntervalPhase.Prepare, 0, 0, 10), (IntervalPhase.Work, 1, 10, 40), (IntervalPhase.Rest, 1, 50, 20), (IntervalPhase.Work, 2, 70, 40), (IntervalPhase.Rest, 2, 110, 20), (IntervalPhase.Work, 3, 130, 40) },
            steps);
        Assert.Equal(Total, Intervals.Total(Plan));
    }

    [Fact]
    public void Zero_preparation_and_zero_rest_leave_no_empty_phase()
    {
        var plan = new IntervalPlan(0, 5, 0, 2);
        Assert.Equal(2, Intervals.Steps(plan).Count);
        Assert.All(Intervals.Steps(plan), s => Assert.Equal(IntervalPhase.Work, s.Phase));
        Assert.Equal(TimeSpan.FromSeconds(10), Intervals.Total(plan));
    }

    [Theory]
    [InlineData(0, 5, 0, 1, true)]
    [InlineData(60, 600, 600, 50, true)]
    [InlineData(61, 40, 20, 8, false)]
    [InlineData(-1, 40, 20, 8, false)]
    [InlineData(10, 4, 20, 8, false)]
    [InlineData(10, 601, 20, 8, false)]
    [InlineData(10, 40, -1, 8, false)]
    [InlineData(10, 40, 601, 8, false)]
    [InlineData(10, 40, 20, 0, false)]
    [InlineData(10, 40, 20, 51, false)]
    public void Options_keep_inside_their_limits(int prepare, int work, int rest, int sets, bool valid) =>
        Assert.Equal(valid, Intervals.Valid(new(prepare, work, rest, sets)));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(9, 0)]
    [InlineData(10, 1)]
    [InlineData(49, 1)]
    [InlineData(50, 2)]
    [InlineData(70, 3)]
    [InlineData(130, 5)]
    [InlineData(169, 5)]
    public void The_phase_comes_from_the_elapsed_time(int seconds, int index) =>
        Assert.Equal(index, Intervals.Index(Plan, TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Past_the_total_there_is_no_phase_left()
    {
        Assert.Equal(-1, Intervals.Index(Plan, Total));
        Assert.Equal(-1, Intervals.Index(Plan, TimeSpan.FromHours(3)));
    }

    [Fact]
    public void Pause_keeps_the_time_and_resume_goes_on_from_it()
    {
        var paused = Intervals.Pause(Intervals.Start(Plan, Start), Start.AddSeconds(25));
        Assert.Equal(TimeSpan.FromSeconds(25), Intervals.Elapsed(paused, Start.AddMinutes(30)));
        var resumed = Intervals.Resume(paused, Start.AddMinutes(30));
        Assert.Equal(TimeSpan.FromSeconds(35), Intervals.Elapsed(resumed, Start.AddMinutes(30).AddSeconds(10)));
    }

    [Fact]
    public void Skip_jumps_to_the_start_of_the_next_phase_running_or_paused()
    {
        var running = Intervals.Skip(Intervals.Start(Plan, Start), Start.AddSeconds(15));
        Assert.Equal(TimeSpan.FromSeconds(50), Intervals.Elapsed(running, Start.AddSeconds(15)));
        var paused = Intervals.Skip(Intervals.Pause(Intervals.Start(Plan, Start), Start.AddSeconds(15)), Start.AddMinutes(5));
        Assert.Equal(TimeSpan.FromSeconds(50), Intervals.Elapsed(paused, Start.AddMinutes(9)));
    }

    [Fact]
    public void The_workout_ends_when_the_total_time_is_reached()
    {
        var running = Intervals.Start(Plan, Start);
        Assert.True(Intervals.Elapsed(running, Start.AddSeconds(169)) < Total);
        Assert.True(Intervals.Elapsed(running, Start.AddSeconds(170)) >= Total);
    }

    [Fact]
    public void Skipping_the_last_phase_takes_the_workout_to_its_end()
    {
        var last = Intervals.Skip(Intervals.Start(Plan, Start), Start.AddSeconds(131));
        Assert.True(Intervals.Elapsed(last, Start.AddSeconds(131)) >= Total);
    }

    [Fact]
    public void A_long_gap_goes_past_the_end_without_replaying_phases()
    {
        var saved = Intervals.Format(Intervals.Start(Plan, Start));
        var later = Start.AddHours(2);
        Assert.Equal(-1, Intervals.Index(Plan, Intervals.Elapsed(Intervals.Start(Plan, Start), later)));
        Assert.Equal(IntervalState.Idle, Intervals.Parse(saved, later));
    }

    [Fact]
    public void A_clock_set_back_holds_the_first_phase_and_a_clock_far_ahead_is_ignored()
    {
        var saved = Intervals.Format(Intervals.Start(Plan, Start));
        var back = Intervals.Parse(saved, Start.AddSeconds(-30));
        Assert.True(back.Running);
        Assert.Equal(TimeSpan.Zero, Intervals.Elapsed(back, Start.AddSeconds(-30)));
        Assert.Equal(IntervalState.Idle, Intervals.Parse(saved, Start.AddHours(-1)));
    }

    [Fact]
    public void Running_and_paused_workouts_come_back_from_their_saved_text()
    {
        var running = Intervals.Start(Plan, Start);
        Assert.Equal(running, Intervals.Parse(Intervals.Format(running), Start.AddSeconds(25)));
        var paused = Intervals.Pause(running, Start.AddSeconds(25));
        Assert.Equal(paused, Intervals.Parse(Intervals.Format(paused), Start.AddHours(1)));
    }

    [Fact]
    public void A_stopped_workout_is_saved_as_idle()
    {
        Assert.Equal(IntervalState.Idle, Intervals.Parse(Intervals.Format(IntervalState.Idle), Start));
    }

    [Theory]
    [InlineData("lixo")]
    [InlineData("")]
    [InlineData("running|x|10,40,20,8")]
    [InlineData("running|2026-12-24T10:00:00.0000000Z|10,40,20")]
    [InlineData("running|2026-12-24T10:00:00.0000000Z|10,40,20,0")]
    [InlineData("paused|-5|10,40,20,8")]
    [InlineData("paused|470000|10,40,20,8")]
    [InlineData("paused|1000|10,4,20,8")]
    [InlineData("paused|abc|10,40,20,8")]
    public void Broken_text_starts_idle(string text) =>
        Assert.Equal(IntervalState.Idle, Intervals.Parse(text, Start));
}

[Collection("Language")]
public class IntervalWidgetTests
{
    static IntervalWidget Widget(string? text = null) => new("i", new WidgetSpec { Kind = WidgetSpec.Interval, Text = text });

    [Fact]
    public void Stopped_the_tile_shows_the_total_and_running_it_shows_the_phase_with_its_series()
    {
        var widget = Widget();
        widget.Tick(DateTime.Now);
        Assert.Equal("07:50", widget.Text);
        var now = DateTime.Now;
        widget.Start(now);
        widget.Tick(now.AddSeconds(12));
        Assert.Equal(Loc.F("intervalWork", 1, 8), widget.PhaseText);
        Assert.Equal(widget.PhaseText, widget.Label);
        Assert.Equal("00:38", widget.Text);
        widget.Pause(now.AddSeconds(12));
        Assert.Equal($"{widget.PhaseText} · {Loc.T("paused")}", widget.Label);
    }

    [Fact]
    public void An_option_changed_during_a_workout_waits_for_the_next_one()
    {
        var widget = Widget();
        var now = DateTime.Now;
        widget.Start(now);
        widget.Spec.Set("work", 60);
        widget.Tick(now.AddSeconds(10));
        Assert.Equal("00:40", widget.Text);
        widget.Start(now);
        widget.Tick(now.AddSeconds(10));
        Assert.Equal("01:00", widget.Text);
    }

    [Fact]
    public void Each_phase_change_chimes_once_and_the_end_gives_one_notice()
    {
        var widget = Widget();
        var chimes = 0;
        var notices = new List<string>();
        widget.Chimed += () => chimes++;
        widget.Alert += notices.Add;
        var now = DateTime.Now;
        widget.Start(now);
        widget.Tick(now.AddSeconds(5));
        Assert.Equal(0, chimes);
        widget.Tick(now.AddSeconds(10));
        widget.Tick(now.AddSeconds(11));
        Assert.Equal(1, chimes);
        widget.Tick(now.AddSeconds(50));
        Assert.Equal(2, chimes);
        widget.Tick(now.AddSeconds(470));
        Assert.Equal(new[] { Loc.T("intervalDone") }, notices);
        Assert.False(widget.Started);
        widget.Tick(now.AddSeconds(471));
        Assert.Single(notices);
    }

    [Theory]
    [InlineData(10, "00:40")]
    [InlineData(45, "00:05")]
    [InlineData(50, "00:20")]
    public void During_a_workout_the_number_is_the_time_left_in_the_phase(int seconds, string left)
    {
        var widget = Widget();
        var now = DateTime.Now;
        widget.Start(now);
        widget.Tick(now.AddSeconds(seconds));
        Assert.Equal(left, widget.Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Skipping_the_last_phase_gives_the_end_notice(bool paused)
    {
        var widget = Widget();
        var notices = new List<string>();
        widget.Alert += notices.Add;
        var now = DateTime.Now;
        widget.Start(now);
        widget.Tick(now.AddSeconds(465));
        if (paused) widget.Pause(now.AddSeconds(465));
        widget.Skip(now.AddSeconds(465));
        Assert.False(widget.Started);
        Assert.Equal(new[] { Loc.T("intervalDone") }, notices);
    }

    [Fact]
    public void A_workout_that_ended_while_the_dock_was_closed_shows_stopped_without_notice()
    {
        var text = Intervals.Format(Intervals.Start(new(10, 40, 20, 8), DateTime.UtcNow.AddHours(-2)));
        var widget = Widget(text);
        var notices = 0;
        widget.Alert += _ => notices++;
        widget.Tick(DateTime.Now);
        Assert.False(widget.Started);
        Assert.Equal("07:50", widget.Text);
        Assert.Equal(0, notices);
    }

    [Fact]
    public void A_workout_running_when_the_dock_restarts_comes_back_on_the_right_phase()
    {
        var now = DateTime.Now;
        var first = Widget();
        first.Start(now);
        var reopened = Widget(first.Spec.Text);
        reopened.Tick(now.AddSeconds(55));
        Assert.Equal(Loc.F("intervalRest", 1, 8), reopened.PhaseText);
    }
}
