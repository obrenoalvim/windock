using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;

namespace WinDock.Services;

public sealed record AgendaEvent(string Title, DateTime Start, DateTime End, bool AllDay);

public sealed record AgendaRead(IReadOnlyList<AgendaEvent>? Events, int Skipped, FeedFailure Failure);

public sealed class AgendaMonitor(string address, Func<string, Task<AgendaRead>> read)
{
    bool busy;
    DateTime due = DateTime.MinValue;
    DateTime manual = DateTime.MinValue;

    public event Action? Updated;

    public string Address { get; } = address;
    public IReadOnlyList<AgendaEvent> Events { get; private set; } = [];
    public int Skipped { get; private set; }
    public FeedFailure Failure { get; private set; }
    public bool Loaded { get; private set; }
    public DateTime Due => busy ? DateTime.MaxValue : due;

    public void Tick(DateTime now)
    {
        if (busy || now < due) return;
        busy = true;
        _ = Check(now);
    }

    public bool Refresh(DateTime now)
    {
        if (now < manual + Agenda.Cooldown) return false;
        manual = due = now;
        return true;
    }

    async Task Check(DateTime now)
    {
        try
        {
            var result = await read(Address);
            if (result.Events is { } events)
            {
                (Events, Skipped, Failure, Loaded) = (events, result.Skipped, FeedFailure.None, true);
            }
            else
            {
                Failure = result.Failure;
            }
        }
        finally
        {
            due = now + Agenda.Every;
            busy = false;
            Updated?.Invoke();
        }
    }
}

public static class Agenda
{
    public const int MaxBytes = 10 * 1024 * 1024;
    const int MaxTitle = 200;
    const int MaxOccurrences = 2000;
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(5);
    static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);
    static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);

    static readonly Dictionary<string, AgendaMonitor> Monitors = [];
    static readonly HttpClient Http = new(new SocketsHttpHandler { MaxAutomaticRedirections = Uptime.MaxRedirects }) { Timeout = Timeout.InfiniteTimeSpan };

    public static AgendaMonitor For(string address)
    {
        if (!Monitors.TryGetValue(address, out var monitor)) Monitors[address] = monitor = new AgendaMonitor(address, a => Task.Run(() => Read(a, Http, Limit)));
        return monitor;
    }

    public static string? Address(string? text)
    {
        var address = (text ?? "").Trim();
        if (address.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) address = "https://" + address["webcal://".Length..];
        return Uptime.Address(address) is { } valid && valid.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? valid : null;
    }

    public static (DateTime From, DateTime To) Window(DateTime today)
    {
        var from = new DateTime(today.Year, today.Month, 1).AddMonths(-1);
        return (from, from.AddMonths(13));
    }

    public static async Task<AgendaRead> Read(string address, HttpClient http, TimeSpan limit)
    {
        try
        {
            using var cancel = new CancellationTokenSource(limit);
            using var response = await http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, cancel.Token);
            if (!response.IsSuccessStatusCode) return Failed(FeedFailure.Status);
            await using var body = await response.Content.ReadAsStreamAsync(cancel.Token);
            using var captured = await Feeds.Capture(body, cancel.Token, MaxBytes);
            if (captured is null) return Failed(FeedFailure.TooLarge);
            var (from, to) = Window(DateTime.Today);
            return Parse(captured, from, to, TimeZoneInfo.Local);
        }
        catch (OperationCanceledException) { return Failed(FeedFailure.Timeout); }
        catch (Exception e) when (e is HttpRequestException or IOException) { return Failed(FeedFailure.NoReply); }
        catch (InvalidDataException) { return Failed(FeedFailure.Broken); }
    }

    public static AgendaRead Parse(Stream ical, DateTime from, DateTime to, TimeZoneInfo local)
    {
        using var reader = new StreamReader(ical, Encoding.UTF8);
        var calendar = Load(reader.ReadToEnd());
        var skipped = 0;
        List<CalendarEvent> usable = [];
        foreach (var entry in calendar.Events.Where(e => e.DtStart is not null))
        {
            if (Evaluable(entry)) usable.Add(entry);
            else if (!Cancelled(entry)) skipped++;
        }

        List<AgendaEvent> events = [];
        foreach (var group in usable.GroupBy(e => e.Uid).Select(g => g.ToList()))
        {
            try
            {
                events.AddRange(Occurrences(group, from, to, local));
            }
            catch (Exception)
            {
                skipped += group.Count(e => !Cancelled(e));
            }
        }
        return new AgendaRead(events.OrderBy(e => e.Start.Date).ThenByDescending(e => e.AllDay).ThenBy(e => e.Start).ToList(), skipped, FeedFailure.None);
    }

    static AgendaRead Failed(FeedFailure failure) => new(null, 0, failure);

    static Calendar Load(string text)
    {
        try
        {
            return Calendar.Load(text) ?? throw new InvalidDataException();
        }
        catch (Exception e) when (e is not InvalidDataException)
        {
            throw new InvalidDataException();
        }
    }

    static bool Cancelled(CalendarEvent entry) => string.Equals(entry.Status, "CANCELLED", StringComparison.OrdinalIgnoreCase);

    static bool Evaluable(CalendarEvent entry)
    {
#pragma warning disable CS0618
        var rules = entry.RecurrenceRules.Concat(entry.ExceptionRules);
#pragma warning restore CS0618
        if (rules.Any(r => r.Frequency is FrequencyType.Secondly or FrequencyType.Minutely or FrequencyType.Hourly)) return false;
        try
        {
            _ = entry.DtStart!.AsUtc;
            _ = entry.DtEnd?.AsUtc;
            _ = entry.RecurrenceIdentifier?.StartTime.AsUtc;
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    static List<AgendaEvent> Occurrences(List<CalendarEvent> group, DateTime from, DateTime to, TimeZoneInfo local)
    {
        var calendar = new Calendar();
        foreach (var entry in group) calendar.Events.Add(entry);
        var start = new CalDateTime(DateTime.SpecifyKind(from.AddDays(-2), DateTimeKind.Utc));
        return calendar.GetOccurrences<CalendarEvent>(start)
            .TakeWhile(o => Local(o.Period.StartTime, local) < to.AddDays(2))
            .Take(MaxOccurrences)
            .Where(o => o.Source is CalendarEvent source && !Cancelled(source))
            .Select(o => Event((CalendarEvent)o.Source, o.Period, local))
            .Where(e => e.Start < to && (e.End > from || e.Start >= from))
            .ToList();
    }

    static AgendaEvent Event(CalendarEvent source, Period period, TimeZoneInfo local)
    {
        var allDay = !period.StartTime.HasTime;
        var start = Local(period.StartTime, local);
        var end = period.EffectiveEndTime is { } last ? Local(last, local) : start;
        if (allDay && end <= start) end = start.AddDays(1);
        var title = Spaces.Replace(source.Summary ?? "", " ").Trim();
        return new AgendaEvent(title.Length > MaxTitle ? title[..MaxTitle] : title, start, end, allDay);
    }

    static DateTime Local(CalDateTime time, TimeZoneInfo local) =>
        !time.HasTime || time.TzId is null
            ? DateTime.SpecifyKind(time.Value, DateTimeKind.Unspecified)
            : DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(time.AsUtc, local), DateTimeKind.Unspecified);
}
