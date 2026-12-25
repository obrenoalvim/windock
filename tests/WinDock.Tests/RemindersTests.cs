using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

public class RemindersTests
{
    static readonly DateTime Now = new(2026, 12, 23, 10, 0, 0);

    [Theory]
    [InlineData("15:30", 15, 30)]
    [InlineData("15h30", 15, 30)]
    [InlineData("15h", 15, 0)]
    [InlineData("1530", 15, 30)]
    [InlineData("9", 9, 0)]
    [InlineData(" 9:05 ", 9, 5)]
    public void Time_accepts_the_usual_ways_of_typing_an_hour(string input, int hour, int minute) =>
        Assert.Equal(new TimeSpan(hour, minute, 0), Reminders.ParseTime(input));

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("25:00")]
    [InlineData("15:61")]
    [InlineData("15:3")]
    public void Time_rejects_what_is_not_an_hour(string input) =>
        Assert.Null(Reminders.ParseTime(input));

    [Fact]
    public void An_hour_already_past_today_means_tomorrow()
    {
        Assert.Equal(new DateTime(2026, 12, 23, 15, 0, 0), Reminders.NextAt(Now, new TimeSpan(15, 0, 0)));
        Assert.Equal(new DateTime(2026, 12, 24, 9, 0, 0), Reminders.NextAt(Now, new TimeSpan(9, 0, 0)));
        Assert.Equal(new DateTime(2026, 12, 24, 10, 0, 0), Reminders.NextAt(Now, new TimeSpan(10, 0, 0)));
    }

    [Fact]
    public void The_widget_keeps_time_while_hidden_only_when_it_has_reminders()
    {
        Assert.False(new ReminderWidget("r", new WidgetSpec { Kind = WidgetSpec.Reminders }).KeepsTime);
        var text = Reminders.Format([new Reminder("a", Now, false)]);
        Assert.True(new ReminderWidget("r", new WidgetSpec { Kind = WidgetSpec.Reminders, Text = text }).KeepsTime);
    }

    [Fact]
    public void Reminders_due_together_come_in_one_notice_and_leave_the_list()
    {
        var spec = new WidgetSpec { Kind = WidgetSpec.Reminders, Text = Reminders.Format([new Reminder("a", Now, false), new Reminder("b", Now, false)]) };
        var widget = new ReminderWidget("r", spec);
        var alerts = new List<string>();
        widget.Alert += alerts.Add;
        widget.Tick(Now);
        widget.Tick(Now);
        Assert.Equal(["a\nb"], alerts);
        Assert.Null(spec.Text);
    }

    [Fact]
    public void A_notice_raised_before_the_tray_exists_waits_for_it()
    {
        var main = new MainViewModel(new PresetStore(), new TaskbarService(), new Settings());
        main.Notify("cedo");
        var shown = new List<string>();
        main.Notice += shown.Add;
        main.Notify("depois");
        Assert.Equal(["cedo", "depois"], shown);
    }

    [Fact]
    public void Due_is_the_earliest_reminder_or_never_when_empty()
    {
        Assert.Equal(DateTime.MaxValue, Reminders.Due([]));
        var items = new[] { new Reminder("b", Now.AddHours(3), false), new Reminder("a", Now.AddHours(1), true) };
        Assert.Equal(Now.AddHours(1), Reminders.Due(items));
    }

    [Fact]
    public void Due_reminders_fire_once_and_a_daily_one_moves_to_the_next_future_day()
    {
        var items = new[]
        {
            new Reminder("diario", new DateTime(2026, 12, 20, 15, 30, 0), true),
            new Reminder("unico", new DateTime(2026, 12, 21, 10, 0, 0), false),
            new Reminder("depois", new DateTime(2026, 12, 23, 18, 0, 0), false),
        };
        var later = new DateTime(2026, 12, 23, 16, 0, 0);
        var (kept, fired) = Reminders.Fire(items, later);
        Assert.Equal(["diario", "unico"], fired);
        Assert.Equal(
            [new Reminder("diario", new DateTime(2026, 12, 24, 15, 30, 0), true), new Reminder("depois", new DateTime(2026, 12, 23, 18, 0, 0), false)],
            kept);
        var (_, again) = Reminders.Fire(kept, later);
        Assert.Empty(again);
    }

    [Fact]
    public void A_daily_reminder_missed_for_days_warns_once_and_lands_on_a_future_day()
    {
        var items = new[] { new Reminder("agua", new DateTime(2026, 12, 10, 8, 0, 0), true) };
        var (kept, fired) = Reminders.Fire(items, new DateTime(2026, 12, 23, 9, 0, 0));
        Assert.Single(fired);
        Assert.Equal(new DateTime(2026, 12, 24, 8, 0, 0), kept.Single().At);
    }

    [Fact]
    public void Format_and_parse_round_trip_and_keep_the_pipe_inside_the_text()
    {
        var items = new[] { new Reminder("pagar | conta", new DateTime(2026, 12, 24, 15, 30, 0), false), new Reminder("tomar agua", new DateTime(2026, 12, 25, 9, 0, 0), true) };
        var back = Reminders.Parse(Reminders.Format(items));
        Assert.Equal(items, back);
    }

    [Fact]
    public void Parse_skips_broken_lines_and_caps_the_list_and_the_text()
    {
        var tooLong = new string('x', Reminders.MaxText + 30);
        var lines = new List<string> { "isto nao e um lembrete", "2026-12-24T15:30|x|flag invalida", "2026-13-40T15:30|0|mes invalido", "2026-12-24T15:30|0|" };
        lines.Add($"2026-12-24T15:30|0|{tooLong}");
        for (var i = 0; i < Reminders.Max; i++) lines.Add($"2026-12-24T10:00|0|item {i}");
        var back = Reminders.Parse(string.Join('\n', lines));
        Assert.Equal(Reminders.Max, back.Count);
        Assert.Equal(Reminders.MaxText, back[0].Text.Length);
        Assert.Empty(Reminders.Parse(null));
    }
}
