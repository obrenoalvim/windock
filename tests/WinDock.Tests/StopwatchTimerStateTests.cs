using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class StopwatchTimerStateTests
{
    static readonly DateTime Start = new(2020, 3, 1, 10, 0, 0);

    static StopwatchWidget Watch(string? text = null) => new("s", new WidgetSpec { Kind = WidgetSpec.Stopwatch, Text = text });

    static TimerWidget Timer(string? text = null) => new("t", new WidgetSpec { Kind = WidgetSpec.Timer, Minutes = 10, Text = text });

    [Fact]
    public void Running_stopwatch_keeps_counting_after_the_dock_closes()
    {
        var watch = Watch();
        watch.Click(Start);
        var reopened = Watch(watch.Spec.Text);
        Assert.True(reopened.Running);
        Assert.Equal(TimeSpan.FromMinutes(5), reopened.Elapsed(Start.AddMinutes(5)));
    }

    [Fact]
    public void Paused_stopwatch_reopens_on_the_same_value_with_its_laps()
    {
        var watch = Watch();
        watch.Click(Start);
        watch.Mark(Start.AddSeconds(20));
        watch.Click(Start.AddSeconds(42));
        var reopened = Watch(watch.Spec.Text);
        Assert.False(reopened.Running);
        Assert.Equal(TimeSpan.FromSeconds(42), reopened.Elapsed(Start.AddHours(3)));
        Assert.Single(reopened.Laps);
        Assert.Equal(TimeSpan.FromSeconds(20), reopened.Laps[0]);
    }

    [Fact]
    public void Clock_set_back_while_running_does_not_show_negative_time()
    {
        var watch = Watch();
        watch.Click(Start);
        Assert.Equal(TimeSpan.Zero, watch.Elapsed(Start.AddSeconds(-5)));
    }

    [Fact]
    public void Clock_set_back_before_reopening_keeps_the_stopwatch_and_its_laps()
    {
        var watch = Watch($"running|{DateTime.UtcNow.AddHours(1):o}|60000|5000");
        Assert.True(watch.Running);
        Assert.True(watch.Elapsed(DateTime.Now) >= TimeSpan.FromMinutes(1));
        Assert.Single(watch.Laps);
    }

    [Fact]
    public void Clock_set_back_before_reopening_keeps_the_timer_within_its_length()
    {
        var timer = Timer($"running|{DateTime.UtcNow.AddHours(1):o}|10");
        timer.Tick(DateTime.Now);
        Assert.True(timer.Running);
        Assert.Contains(timer.Text, new[] { "10:00", "09:59" });
    }

    [Theory]
    [InlineData("en", null, "Date passed")]
    [InlineData("pt", null, "Data passada")]
    [InlineData("en", "Trip", "Trip has passed")]
    [InlineData("pt", "Viagem", "Viagem já passou")]
    public void A_past_date_is_not_labelled_as_today(string language, string? name, string label)
    {
        var before = Loc.Instance.Language;
        Loc.Instance.Set(language);
        try
        {
            var widget = new CountdownWidget("c", new WidgetSpec { Kind = WidgetSpec.Countdown, Date = "2026-01-01", Label = name });
            widget.Tick(new DateTime(2026, 10, 12));
            Assert.Equal("0", widget.Text);
            Assert.Equal(label, widget.Label);
        }
        finally { Loc.Instance.Set(before); }
    }

    [Theory]
    [InlineData("lixo")]
    [InlineData("paused|||")]
    [InlineData("paused||abc|")]
    [InlineData("paused||1000|12,x")]
    public void Broken_stopwatch_text_starts_at_zero(string text)
    {
        var watch = Watch(text);
        Assert.False(watch.Running);
        Assert.Equal(TimeSpan.Zero, watch.Elapsed(Start));
        Assert.Empty(watch.Laps);
    }

    [Fact]
    public void Stopwatch_keeps_up_to_twenty_laps_and_tips_the_last_three()
    {
        var watch = Watch();
        watch.Click(Start);
        for (var i = 1; i <= 25; i++) watch.Mark(Start.AddSeconds(i * 10));
        Assert.Equal(20, watch.Laps.Count);
        watch.Tick(Start.AddSeconds(250));
        Assert.Equal(string.Join('\n', [watch.Label, Loc.F("stopwatchLapTip", 18, "03:00.0"), Loc.F("stopwatchLapTip", 19, "03:10.0"), Loc.F("stopwatchLapTip", 20, "03:20.0")]), watch.Tip);
    }

    [Fact]
    public void Mark_does_nothing_while_the_stopwatch_is_paused()
    {
        var watch = Watch();
        watch.Click(Start);
        watch.Click(Start.AddSeconds(5));
        watch.Mark(Start.AddSeconds(6));
        Assert.Empty(watch.Laps);
    }

    [Fact]
    public void Reset_clears_the_stopwatch_and_its_laps()
    {
        var watch = Watch();
        watch.Click(Start);
        watch.Mark(Start.AddSeconds(5));
        watch.Reset();
        Assert.False(watch.Running);
        Assert.Empty(Watch(watch.Spec.Text).Laps);
        Assert.Equal(TimeSpan.Zero, Watch(watch.Spec.Text).Elapsed(Start.AddHours(1)));
    }

    [Fact]
    public void Ticking_does_not_ask_to_save_but_acting_does()
    {
        var saves = 0;
        var watch = Watch();
        watch.Edited += _ => saves++;
        watch.Click(Start);
        Assert.Equal(1, saves);
        for (var i = 1; i <= 5; i++) watch.Tick(Start.AddSeconds(i));
        Assert.Equal(1, saves);

        var timer = Timer();
        timer.Edited += _ => saves++;
        timer.Click(Start);
        Assert.Equal(2, saves);
        for (var i = 1; i <= 5; i++) timer.Tick(Start.AddSeconds(i));
        Assert.Equal(2, saves);
    }

    [Fact]
    public void Running_timer_reopens_with_the_time_left()
    {
        var timer = Timer();
        timer.Click(Start);
        var reopened = Timer(timer.Spec.Text);
        reopened.Tick(Start.AddMinutes(3));
        Assert.True(reopened.Running);
        Assert.Equal("07:00", reopened.Text);
    }

    [Fact]
    public void Paused_timer_reopens_paused_with_the_same_time_left()
    {
        var timer = Timer();
        timer.Click(Start);
        timer.Click(Start.AddMinutes(2));
        var reopened = Timer(timer.Spec.Text);
        reopened.Tick(Start.AddHours(1));
        Assert.False(reopened.Running);
        Assert.True(reopened.Started);
        Assert.Equal("08:00", reopened.Text);
    }

    [Fact]
    public void Timer_that_ended_while_the_dock_was_closed_warns_once()
    {
        var alerts = new List<string>();
        var timer = Timer();
        timer.Click(Start);
        var spec = new WidgetSpec { Kind = WidgetSpec.Timer, Minutes = 10, Text = timer.Spec.Text };
        var first = new TimerWidget("a", spec);
        var second = new TimerWidget("b", spec);
        first.Alert += alerts.Add;
        second.Alert += alerts.Add;
        first.Tick(Start.AddMinutes(11));
        second.Tick(Start.AddMinutes(11));
        var again = Timer(spec.Text);
        again.Alert += alerts.Add;
        again.Tick(Start.AddMinutes(13));

        Assert.Equal([Loc.F("timerEnded", 10, Start.AddMinutes(10).ToString("HH:mm", Loc.Instance.Culture))], alerts);
        Assert.False(first.Started);
        Assert.False(second.Started);
    }

    [Theory]
    [InlineData("paused||9223372036854775807|")]
    [InlineData("paused||0|9223372036854775807")]
    [InlineData("paused|9223372036854775807|10")]
    [InlineData("paused|600000|181")]
    [InlineData("paused|600001|10")]
    public void Out_of_range_text_reads_as_zeroed(string text)
    {
        var watch = Watch(text);
        watch.Tick(Start);
        Assert.False(watch.Running);
        Assert.Equal(TimeSpan.Zero, watch.Elapsed(Start));

        var timer = Timer(text);
        timer.Tick(Start);
        Assert.False(timer.Started);
        Assert.Equal("10:00", timer.Text);
        Assert.Equal(0, timer.Progress);
    }

    [Fact]
    public void Changing_the_minutes_does_not_change_a_started_timer()
    {
        var alerts = new List<string>();
        var timer = Timer();
        timer.Click(Start);
        var reopened = new TimerWidget("t", new WidgetSpec { Kind = WidgetSpec.Timer, Minutes = 5, Text = timer.Spec.Text });
        reopened.Alert += alerts.Add;
        reopened.Tick(Start.AddMinutes(2));
        Assert.Equal("08:00", reopened.Text);
        Assert.Equal(0.2, reopened.Progress, 6);
        reopened.Tick(Start.AddMinutes(10));
        Assert.Equal([Loc.F("timerEnded", 10, Start.AddMinutes(10).ToString("HH:mm", Loc.Instance.Culture))], alerts);
        Assert.Equal("05:00", reopened.Text);
    }

    [Fact]
    public void Screens_that_share_a_widget_show_the_same_state()
    {
        var alerts = new List<string>();
        var spec = new WidgetSpec { Kind = WidgetSpec.Timer, Minutes = 10 };
        var first = new TimerWidget("a", spec);
        var second = new TimerWidget("b", spec);
        second.Alert += alerts.Add;
        var woke = 0;
        second.Woke += _ => woke++;

        first.Click(Start);
        Assert.True(second.Running);
        first.Reset();
        second.Tick(Start.AddMinutes(20));

        Assert.False(second.Running);
        Assert.Empty(alerts);
        Assert.Equal("idle", spec.Text);
        Assert.Equal(2, woke);
    }

    [Fact]
    public void Timers_of_every_environment_are_started_with_the_dock()
    {
        var timer = Timer();
        timer.Click(Start);
        var spec = new WidgetSpec { Kind = WidgetSpec.Timer, Minutes = 10, Text = timer.Spec.Text };
        var presets = new[]
        {
            new Preset { Id = "a", Widgets = [new WidgetSpec { Kind = WidgetSpec.Clock }] },
            new Preset { Id = "b", Widgets = [new WidgetSpec { Kind = WidgetSpec.Reminders }, spec] }
        };

        var found = DockViewModel.Alerting(presets).ToList();

        Assert.Equal([("b", 1), ("b", 1)], found.Select(f => (f.Env, f.Nth)));
        var alerts = new List<string>();
        var widget = WidgetTile.Create("k", found.Single(f => f.Spec == spec).Spec);
        widget.Alert += alerts.Add;
        widget.Tick(Start.AddHours(1));
        Assert.Single(alerts);
    }
}
