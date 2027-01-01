using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Text;
using WinDock.Services;

namespace WinDock.Tests;

public class AgendaTests
{
    static readonly DateTime From = new(2027, 1, 1);
    static readonly DateTime To = new(2027, 3, 1);
    static readonly DateTime T0 = new(2027, 1, 1, 9, 0, 0);
    static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;

    static string Calendar(params string[] events) =>
        "BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//teste//PT\r\n" + string.Concat(events) + "END:VCALENDAR\r\n";

    static string Entry(string uid, params string[] lines) =>
        $"BEGIN:VEVENT\r\nUID:{uid}\r\nDTSTAMP:20260101T000000Z\r\n" + string.Concat(lines.Select(l => l + "\r\n")) + "END:VEVENT\r\n";

    static AgendaRead Parse(string text, TimeZoneInfo? local = null) =>
        Agenda.Parse(new MemoryStream(Encoding.UTF8.GetBytes(text)), From, To, local ?? Utc);

    static string Good => Entry("bom", "SUMMARY:Bom", "DTSTART:20270110T100000Z", "DTEND:20270110T110000Z");

    sealed class Answer(Func<HttpResponseMessage> response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel) => Task.FromResult(response());
    }

    static Task<AgendaRead> Read(string body, HttpStatusCode status = HttpStatusCode.OK)
    {
        var http = new HttpClient(new Answer(() => new HttpResponseMessage(status) { Content = new StringContent(body) }));
        return Agenda.Read("https://exemplo.test/agenda.ics", http, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Event_time_is_converted_to_the_local_zone()
    {
        var local = TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon");

        var read = Parse(Calendar(Entry("a", "SUMMARY:  Reunião\\n  de   teste ", "DTSTART;TZID=America/Bahia:20270110T100000", "DTEND;TZID=America/Bahia:20270110T113000")), local);

        Assert.Equal(new AgendaEvent("Reunião de teste", new(2027, 1, 10, 13, 0, 0), new(2027, 1, 10, 14, 30, 0), false), Assert.Single(read.Events!));
        Assert.Equal(0, read.Skipped);
    }

    [Fact]
    public void Weekly_series_honours_exdate_and_a_moved_date()
    {
        var read = Parse(Calendar(
            Entry("s", "SUMMARY:Aula", "DTSTART:20270104T100000Z", "DTEND:20270104T110000Z", "RRULE:FREQ=WEEKLY;COUNT=4", "EXDATE:20270111T100000Z"),
            Entry("s", "SUMMARY:Aula movida", "RECURRENCE-ID:20270118T100000Z", "DTSTART:20270119T150000Z", "DTEND:20270119T160000Z")));

        Assert.Equal(new[] { new DateTime(2027, 1, 4, 10, 0, 0), new(2027, 1, 19, 15, 0, 0), new(2027, 1, 25, 10, 0, 0) }, read.Events!.Select(e => e.Start));
        Assert.Equal("Aula movida", read.Events![1].Title);
    }

    [Fact]
    public void All_day_event_that_began_before_the_range_keeps_its_dates()
    {
        var read = Parse(Calendar(
            Entry("h", "SUMMARY:Cedo", "DTSTART:20270101T000000Z", "DTEND:20270101T010000Z"),
            Entry("d", "SUMMARY:Viagem", "DTSTART;VALUE=DATE:20261231", "DTEND;VALUE=DATE:20270103"),
            Entry("u", "SUMMARY:Folga", "DTSTART;VALUE=DATE:20270101")), TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo"));

        Assert.Equal(new AgendaEvent("Viagem", new(2026, 12, 31), new(2027, 1, 3), true), read.Events![0]);
        Assert.Equal(new AgendaEvent("Folga", new(2027, 1, 1), new(2027, 1, 2), true), read.Events[1]);
        Assert.Equal("Cedo", read.Events[2].Title);
    }

    [Fact]
    public void Yearly_birthday_since_1990_shows_this_year()
    {
        var read = Parse(Calendar(Entry("n", "SUMMARY:Aniversário", "DTSTART;VALUE=DATE:19900215", "RRULE:FREQ=YEARLY")));

        Assert.Equal(new AgendaEvent("Aniversário", new(2027, 2, 15), new(2027, 2, 16), true), Assert.Single(read.Events!));
    }

    [Fact]
    public void Windows_zone_name_is_understood_and_floating_time_is_kept()
    {
        var read = Parse(Calendar(
            Entry("w", "DTSTART;TZID=E. South America Standard Time:20270110T100000", "DTEND;TZID=E. South America Standard Time:20270110T110000"),
            Entry("f", "SUMMARY:Solto", "DTSTART:20270111T080000", "DTEND:20270111T090000")), TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo"));

        Assert.Equal(new AgendaEvent("", new(2027, 1, 10, 22, 0, 0), new(2027, 1, 10, 23, 0, 0), false), read.Events![0]);
        Assert.Equal(new AgendaEvent("Solto", new(2027, 1, 11, 8, 0, 0), new(2027, 1, 11, 9, 0, 0), false), read.Events[1]);
    }

    [Theory]
    [InlineData("DTSTART:20270105T100000Z", "RRULE:FREQ=SECONDLY")]
    [InlineData("DTSTART;TZID=Meu Fuso:20270105T100000", "SUMMARY:Ruim")]
    [InlineData("DTSTART:20270105T100000Z", "RRULE:FREQ=DAILY;BYMONTH=2;BYMONTHDAY=30")]
    public async Task A_bad_event_is_skipped_without_taking_the_good_one(string start, string extra)
    {
        var watch = Stopwatch.StartNew();

        var read = await Task.Run(() => Parse(Calendar(Entry("ruim", start, extra), Good))).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal("Bom", Assert.Single(read.Events!).Title);
        Assert.Equal(1, read.Skipped);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void Cancelled_events_and_dates_do_not_show_nor_count()
    {
        var read = Parse(Calendar(
            Entry("c", "DTSTART:20270105T100000Z", "STATUS:CANCELLED"),
            Entry("s", "DTSTART:20270104T100000Z", "RRULE:FREQ=WEEKLY;COUNT=2"),
            Entry("s", "RECURRENCE-ID:20270111T100000Z", "DTSTART:20270111T100000Z", "STATUS:CANCELLED")));

        Assert.Equal(new DateTime(2027, 1, 4, 10, 0, 0), Assert.Single(read.Events!).Start);
        Assert.Equal(0, read.Skipped);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<!DOCTYPE html><html><body>Entrar</body></html>")]
    public async Task Html_and_empty_replies_are_broken(string body)
    {
        var read = await Read(body);

        Assert.Null(read.Events);
        Assert.Equal(FeedFailure.Broken, read.Failure);
    }

    [Fact]
    public async Task Read_reports_status_and_size_failures()
    {
        Assert.Equal(FeedFailure.Status, (await Read("", HttpStatusCode.NotFound)).Failure);
        Assert.Equal(FeedFailure.TooLarge, (await Read(new string('a', Agenda.MaxBytes + 1))).Failure);
        Assert.Equal(FeedFailure.None, (await Read(Calendar())).Failure);
    }

    [Theory]
    [InlineData("https://exemplo.test/a.ics", "https://exemplo.test/a.ics")]
    [InlineData(" webcal://exemplo.test/a.ics ", "https://exemplo.test/a.ics")]
    [InlineData("http://exemplo.test/a.ics", null)]
    [InlineData("https://usuario:senha@exemplo.test/a.ics", null)]
    [InlineData("https://exemplo.test/a b.ics", null)]
    [InlineData(null, null)]
    public void Only_secure_addresses_are_accepted(string? text, string? expected) => Assert.Equal(expected, Agenda.Address(text));

    [Fact]
    public void A_failed_read_keeps_the_previous_events_and_refresh_waits()
    {
        var reads = new Queue<AgendaRead>([
            new([new("Bom", T0, T0.AddHours(1), false)], 2, FeedFailure.None),
            new(null, 0, FeedFailure.Timeout)]);
        var monitor = new AgendaMonitor("https://exemplo.test/a.ics", _ => Task.FromResult(reads.Dequeue()));
        var updates = 0;
        monitor.Updated += () => updates++;

        monitor.Tick(T0);
        monitor.Tick(T0.AddMinutes(14));
        Assert.Equal(T0.AddMinutes(15), monitor.Due);
        Assert.Equal(1, updates);

        Assert.True(monitor.Refresh(T0.AddMinutes(1)));
        Assert.False(monitor.Refresh(T0.AddMinutes(1).AddSeconds(4)));
        monitor.Tick(T0.AddMinutes(1));

        Assert.True(monitor.Loaded);
        Assert.Equal(FeedFailure.Timeout, monitor.Failure);
        Assert.Equal("Bom", Assert.Single(monitor.Events).Title);
        Assert.Equal(2, monitor.Skipped);
        Assert.Equal(2, updates);
    }

    [Fact]
    public void Old_event_with_unknown_zone_leaves_before_being_read()
    {
        var read = Parse(Calendar(Entry("velho", "SUMMARY:Velho", "DTSTART;TZID=Meu Fuso:20160105T100000", "DTEND;TZID=Meu Fuso:20160105T110000"), Good));

        Assert.Equal("Bom", Assert.Single(read.Events!).Title);
        Assert.Equal(0, read.Skipped);
    }

    [Fact]
    public void Weekly_series_from_2016_keeps_showing_in_the_window()
    {
        var read = Parse(Calendar(Entry("s", "SUMMARY:Aula", "DTSTART:20160104T100000Z", "DTEND:20160104T110000Z", "RRULE:FREQ=WEEKLY")));

        Assert.Equal(new DateTime(2027, 1, 4, 10, 0, 0), read.Events![0].Start);
        Assert.Equal(8, read.Events.Count);
        Assert.Equal(0, read.Skipped);
    }

    [Fact]
    public void Exceptions_bring_an_occurrence_into_the_window_and_take_another_out()
    {
        var read = Parse(Calendar(
            Entry("s", "SUMMARY:Aula", "DTSTART:20160104T100000Z", "DTEND:20160104T110000Z", "RRULE:FREQ=WEEKLY"),
            Entry("s", "SUMMARY:Aula movida", "RECURRENCE-ID:20270118T100000Z", "DTSTART:20270119T150000Z", "DTEND:20270119T160000Z"),
            Entry("s", "SUMMARY:Aula adiada", "RECURRENCE-ID:20270125T100000Z", "DTSTART:20270315T100000Z", "DTEND:20270315T110000Z"),
            Entry("s", "SUMMARY:Aula antiga", "RECURRENCE-ID:20160111T100000Z", "DTSTART:20270120T150000Z", "DTEND:20270120T160000Z")));

        Assert.Equal(new[] { new DateTime(2027, 1, 4, 10, 0, 0), new(2027, 1, 11, 10, 0, 0), new(2027, 1, 19, 15, 0, 0), new(2027, 1, 20, 15, 0, 0), new(2027, 2, 1, 10, 0, 0), new(2027, 2, 8, 10, 0, 0), new(2027, 2, 15, 10, 0, 0), new(2027, 2, 22, 10, 0, 0) },
            read.Events!.Select(e => e.Start));
    }

    [Fact]
    public void Multi_day_event_that_began_months_before_the_window_appears()
    {
        var read = Parse(Calendar(Entry("v", "SUMMARY:Congresso", "DTSTART;VALUE=DATE:20261001", "DTEND;VALUE=DATE:20270105")));

        Assert.Equal(new AgendaEvent("Congresso", new(2026, 10, 1), new(2027, 1, 5), true), Assert.Single(read.Events!));
    }

    [Fact]
    public void Long_event_with_duration_that_began_before_the_window_appears()
    {
        var read = Parse(Calendar(Entry("l", "SUMMARY:Longo", "DTSTART:20261201T100000Z", "DURATION:P60D")));

        Assert.Equal(new AgendaEvent("Longo", new(2026, 12, 1, 10, 0, 0), new(2027, 1, 30, 10, 0, 0), false), Assert.Single(read.Events!));
    }

    [Fact]
    public void Alarm_duration_does_not_change_the_event_end()
    {
        var read = Parse(Calendar(Entry("a", "SUMMARY:Reunião", "DTSTART:20270110T100000Z", "DTEND:20270110T110000Z",
            "BEGIN:VALARM", "TRIGGER:-PT15M", "DURATION:PT5H", "ACTION:DISPLAY", "END:VALARM")));

        Assert.Equal(new AgendaEvent("Reunião", new(2027, 1, 10, 10, 0, 0), new(2027, 1, 10, 11, 0, 0), false), Assert.Single(read.Events!));
    }

    [Fact]
    public void Folded_summary_stays_whole_and_folded_description_does_not_break_the_event()
    {
        var read = Parse(Calendar(
            Entry("f", "SUMMARY:Reunião longa", "  de planejamento", "DTSTART:20270110T100000Z", "DTEND:20270110T110000Z"),
            Entry("d", "SUMMARY:Pauta", "DTSTART:20270111T100000Z", "DTEND:20270111T110000Z", "DESCRIPTION:linha um", " DTSTART:19990101T000000Z")));

        Assert.Equal(new[] { "Reunião longa de planejamento", "Pauta" }, read.Events!.Select(e => e.Title));
        Assert.Equal(0, read.Skipped);
    }

    [Fact]
    public void Five_thousand_old_events_do_not_weigh_on_memory()
    {
        var old = Enumerable.Range(0, 5000).Select(i => Entry($"antigo{i}", "SUMMARY:Antigo", "DTSTART:20160105T100000Z", "DTEND:20160105T110000Z", "DESCRIPTION:" + new string('a', 250)));
        var bytes = Encoding.UTF8.GetBytes(Calendar(old.Append(Good).ToArray()));

        var before = GC.GetAllocatedBytesForCurrentThread();
        var read = Agenda.Parse(new MemoryStream(bytes), From, To, Utc);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal("Bom", Assert.Single(read.Events!).Title);
        Assert.True(allocated < 60 * 1024 * 1024, $"alocou {allocated} bytes");
    }
}
