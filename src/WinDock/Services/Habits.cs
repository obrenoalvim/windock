using System.Globalization;

namespace WinDock.Services;

public sealed record Habit(string Name, HashSet<DateOnly> Done);

public static class Habits
{
    public const int Max = 10;
    public const int MaxName = 40;
    public const int Window = 60;
    const string Stamp = "yyyy-MM-dd";

    public static List<Habit> Parse(string? text, DateOnly today) =>
        (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => Line(line, today))
            .OfType<Habit>()
            .Take(Max)
            .ToList();

    static Habit? Line(string line, DateOnly today)
    {
        var cut = line.LastIndexOf('|');
        if (cut < 0 || Clean(line[..cut]) is not { Length: > 0 } name) return null;
        var done = line[(cut + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Day)
            .OfType<DateOnly>()
            .Where(d => d >= today.AddDays(-Window))
            .ToHashSet();
        return new Habit(name, done);
    }

    static DateOnly? Day(string text) =>
        DateOnly.TryParseExact(text, Stamp, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    public static string? Format(IEnumerable<Habit> items)
    {
        var text = string.Join('\n', items.Take(Max).Select(h => $"{Clean(h.Name)}|{string.Join(',', h.Done.Order().Select(d => d.ToString(Stamp, CultureInfo.InvariantCulture)))}"));
        return text.Length == 0 ? null : text;
    }

    static string Clean(string text)
    {
        var line = text.ReplaceLineEndings(" ").Trim();
        return line.Length > MaxName ? line[..MaxName] : line;
    }

    public static void Toggle(Habit habit, DateOnly day)
    {
        if (!habit.Done.Remove(day)) habit.Done.Add(day);
    }

    public static int Streak(IReadOnlySet<DateOnly> done, DateOnly today)
    {
        var day = done.Contains(today) ? today : today.AddDays(-1);
        var count = 0;
        while (count < Window && done.Contains(day.AddDays(-count))) count++;
        return count;
    }

    public static IEnumerable<string> Missing(IEnumerable<Habit> items, DateOnly today) =>
        items.Where(h => !h.Done.Contains(today)).Select(h => h.Name);
}
