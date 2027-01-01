using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class CalendarAgendaTests
{
    const string Address = "https://exemplo.test/agenda.ics";
    static readonly DateTime Now = new(2027, 1, 5, 13, 0, 0);

    static DateTime On(int day, int hour = 0, int minute = 0) => new(2027, 1, day, hour, minute, 0);

    static AgendaEvent Timed(string title, DateTime start, DateTime end) => new(title, start, end, false);

    static AgendaEvent AllDay(string title, DateTime start, DateTime end) => new(title, start, end, true);

    static AgendaMonitor Loaded(DateTime now, AgendaRead read)
    {
        var monitor = new AgendaMonitor(Address, _ => Task.FromResult(read));
        monitor.Tick(now);
        return monitor;
    }

    static CalendarWidget Widget(AgendaMonitor monitor) =>
        new("cal", new WidgetSpec { Kind = WidgetSpec.Calendar, Text = Address }, _ => monitor);

    static void Pt(Action check)
    {
        Loc.Instance.Set(Loc.Portuguese);
        try { check(); }
        finally { Loc.Instance.Set(Loc.English); }
    }

    [Fact]
    public void Multi_day_event_shows_on_each_day_it_touches_and_not_on_its_end_day()
    {
        var widget = Widget(Loaded(Now, new AgendaRead([AllDay("Viagem", new DateTime(2026, 12, 30), new DateTime(2027, 1, 3))], 0, FeedFailure.None)));

        Assert.Single(widget.EventsOn(new DateOnly(2026, 12, 30)));
        Assert.Single(widget.EventsOn(new DateOnly(2027, 1, 1)));
        Assert.Single(widget.EventsOn(new DateOnly(2027, 1, 2)));
        Assert.Empty(widget.EventsOn(new DateOnly(2027, 1, 3)));
        Assert.Empty(widget.EventsOn(new DateOnly(2026, 12, 29)));
    }

    [Fact]
    public void Event_ending_at_midnight_stays_on_its_own_day()
    {
        var widget = Widget(Loaded(Now, new AgendaRead([Timed("Festa", On(5, 22), On(6))], 0, FeedFailure.None)));

        Assert.Single(widget.EventsOn(new DateOnly(2027, 1, 5)));
        Assert.Empty(widget.EventsOn(new DateOnly(2027, 1, 6)));
    }

    [Fact]
    public void Event_without_duration_shows_on_its_start_day_even_at_midnight()
    {
        var widget = Widget(Loaded(Now, new AgendaRead([Timed("Prazo", On(5, 10), On(5, 10)), Timed("Meia-noite", On(7), On(7))], 0, FeedFailure.None)));

        Assert.Single(widget.EventsOn(new DateOnly(2027, 1, 5)));
        Assert.Empty(widget.EventsOn(new DateOnly(2027, 1, 4)));
        Assert.Empty(widget.EventsOn(new DateOnly(2027, 1, 6)));
        Assert.Single(widget.EventsOn(new DateOnly(2027, 1, 7)));
    }

    [Fact]
    public void Tip_names_the_next_event_until_it_ends()
    {
        var widget = Widget(Loaded(Now, new AgendaRead([Timed("Almoço", On(5, 12), On(5, 13, 30)), Timed("Dentista", On(5, 14), On(5, 15))], 0, FeedFailure.None)));

        Pt(() =>
        {
            widget.Tick(new DateTime(2027, 1, 5, 13, 0, 0));
            Assert.Contains("5 de janeiro", widget.Tip);
            Assert.Contains("12:00 Almoço", widget.Tip);

            widget.Tick(new DateTime(2027, 1, 5, 13, 45, 0));
            Assert.Contains("14:00 Dentista", widget.Tip);
            Assert.DoesNotContain("Almoço", widget.Tip);

            widget.Tick(new DateTime(2027, 1, 5, 15, 0, 0));
            Assert.DoesNotContain("Dentista", widget.Tip);
        });
    }

    [Fact]
    public void Due_is_midnight_without_an_agenda()
    {
        var widget = new CalendarWidget("cal", new WidgetSpec { Kind = WidgetSpec.Calendar }, _ => throw new InvalidOperationException());

        Assert.Equal(new DateTime(2027, 1, 6), widget.Due(Now));
    }

    [Fact]
    public void Due_wakes_when_the_event_in_progress_ends()
    {
        var widget = Widget(Loaded(Now, new AgendaRead([Timed("Café", On(5, 12, 50), On(5, 13, 10)), Timed("Dentista", On(5, 14), On(5, 15))], 0, FeedFailure.None)));

        Assert.Equal(new DateTime(2027, 1, 5, 13, 10, 0), widget.Due(Now));
    }

    [Fact]
    public void Linking_and_unlinking_the_agenda_writes_and_clears_the_address()
    {
        var widget = new CalendarWidget("cal", new WidgetSpec { Kind = WidgetSpec.Calendar }, _ => Loaded(Now, new AgendaRead([], 0, FeedFailure.None)));
        Assert.False(widget.Linked);

        widget.SetAddress(Address);
        Assert.True(widget.Linked);
        Assert.Equal(Address, widget.Spec.Text);

        widget.SetAddress(null);
        Assert.False(widget.Linked);
        Assert.Null(widget.Spec.Text);
    }

    [Fact]
    public void Exporting_an_environment_leaves_the_agenda_address_out()
    {
        var preset = new Preset { Name = "Trabalho", Widgets = [new WidgetSpec { Kind = WidgetSpec.Calendar, Text = Address }] };

        var json = PresetShare.Export(preset);

        Assert.Contains("\"calendar\"", json);
        Assert.DoesNotContain("exemplo.test", json);
    }

    [Fact]
    public void Status_says_when_the_file_is_not_an_agenda()
    {
        var widget = Widget(Loaded(Now, new AgendaRead(null, 0, FeedFailure.Broken)));

        widget.Tick(Now);

        Assert.Equal(Loc.T("agendaBroken"), widget.Status);
    }

    [Theory]
    [InlineData(FeedFailure.Timeout, "Could not read the calendar: it took too long to answer.")]
    [InlineData(FeedFailure.TooLarge, "Could not read the calendar: the file is larger than 10 MB.")]
    public void Status_gives_the_reason_for_other_failures(FeedFailure failure, string expected)
    {
        var widget = Widget(Loaded(Now, new AgendaRead(null, 0, failure)));

        widget.Tick(Now);

        Assert.Equal(expected, widget.Status);
    }

    [Fact]
    public void Agenda_covers_last_month_and_the_next_eleven() =>
        Assert.Equal((new DateTime(2026, 12, 1), new DateTime(2028, 1, 1)), Agenda.Window(new DateTime(2027, 1, 31)));

    [Fact]
    public void Status_counts_the_events_that_could_not_be_read()
    {
        var widget = Widget(Loaded(Now, new AgendaRead([Timed("Ok", On(5, 9), On(5, 10))], 2, FeedFailure.None)));

        widget.Tick(Now);

        Assert.Equal(Loc.F("agendaSkipped", 2), widget.Status);
    }

    [Fact]
    public void Agenda_texts_exist_in_both_languages()
    {
        var keys = Loc.Keys.Where(k => k.StartsWith("agenda", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(keys);

        foreach (var language in new[] { Loc.English, Loc.Portuguese })
        {
            Loc.Instance.Set(language);
            try
            {
                foreach (var key in keys)
                {
                    Assert.False(string.IsNullOrWhiteSpace(Loc.T(key)));
                    Assert.NotEqual(key, Loc.T(key));
                }
            }
            finally { Loc.Instance.Set(Loc.English); }
        }
    }
}
