using System.Globalization;
using System.Text.RegularExpressions;

namespace WinDock.Services;

public sealed record Reminder(string Text, DateTime At, bool Daily);

public static class Reminders
{
    public const int Max = 20;
    public const int MaxText = 120;
    const string Stamp = "yyyy-MM-ddTHH:mm";
    static readonly Regex Hour = new(@"^(\d{1,2})(?:[:h](\d{2})?|(\d{2}))?$", RegexOptions.CultureInvariant);

    public static TimeSpan? ParseTime(string input)
    {
        var match = Hour.Match(input.Trim());
        if (!match.Success) return null;
        var minutes = match.Groups[2].Success ? match.Groups[2].Value : match.Groups[3].Success ? match.Groups[3].Value : "0";
        var hours = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
        var mins = int.Parse(minutes, CultureInfo.InvariantCulture);
        return hours > 23 || mins > 59 ? null : new TimeSpan(hours, mins, 0);
    }

    public static DateTime NextAt(DateTime now, TimeSpan time)
    {
        var at = now.Date + time;
        return at <= now ? at.AddDays(1) : at;
    }

    public static DateTime Due(IEnumerable<Reminder> items) => items.Select(r => r.At).DefaultIfEmpty(DateTime.MaxValue).Min();

    public static (List<Reminder> Kept, List<string> Fired) Fire(IEnumerable<Reminder> items, DateTime now)
    {
        var kept = new List<Reminder>();
        var fired = new List<string>();
        foreach (var item in items)
        {
            if (item.At > now)
            {
                kept.Add(item);
                continue;
            }
            fired.Add(item.Text);
            if (item.Daily) kept.Add(item with { At = NextDay(item.At, now) });
        }
        return (kept, fired);
    }

    static DateTime NextDay(DateTime at, DateTime now) => at.AddDays((now - at).Days + 1);

    public static List<Reminder> Parse(string? text) =>
        (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split('|', 3))
            .Where(parts => parts.Length == 3 && parts[1] is "0" or "1" && DateTime.TryParseExact(parts[0], Stamp, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            .Select(parts => new Reminder(Clean(parts[2]), DateTime.ParseExact(parts[0], Stamp, CultureInfo.InvariantCulture), parts[1] == "1"))
            .Where(r => r.Text.Length > 0)
            .Take(Max)
            .ToList();

    public static string? Format(IEnumerable<Reminder> items)
    {
        var text = string.Join('\n', items.Take(Max).Select(r => $"{r.At.ToString(Stamp, CultureInfo.InvariantCulture)}|{(r.Daily ? 1 : 0)}|{Clean(r.Text)}"));
        return text.Length == 0 ? null : text;
    }

    static string Clean(string text)
    {
        var line = text.ReplaceLineEndings(" ").Trim();
        return line.Length > MaxText ? line[..MaxText] : line;
    }
}
