using System.Globalization;
using System.Text.Json;

namespace WinDock.Services;

public sealed record CounterItem(string Name, int Value, int Step, bool Daily, DateOnly? Day);

public static class Counters
{
    public const int MaxCounters = 6;
    public const int MaxName = 30;
    public const int MaxShort = 8;
    public const int Limit = 999999;
    public const int MinStep = 1;
    public const int MaxStep = 1000;

    public static List<CounterItem> Parse(string? text)
    {
        try
        {
            var items = JsonSerializer.Deserialize<List<CounterItem>>(text ?? "[]");
            return (items ?? []).OfType<CounterItem>().Take(MaxCounters).Select(Normal).ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static string? Format(IEnumerable<CounterItem> items) => items.Any() ? JsonSerializer.Serialize(items) : null;

    public static string Clean(string? name)
    {
        var text = new string((name ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
        return text.Length > MaxName ? text[..(char.IsHighSurrogate(text[MaxName - 1]) ? MaxName - 1 : MaxName)] : text;
    }

    public static string Short(string name) => name.Length > MaxShort ? name[..(char.IsHighSurrogate(name[MaxShort - 1]) ? MaxShort - 1 : MaxShort)] : name;

    public static string Shown(int value) => value.ToString(CultureInfo.InvariantCulture);

    public static int Bound(int value) => Math.Clamp(value, -Limit, Limit);

    public static int ClampStep(int step) => Math.Clamp(step, MinStep, MaxStep);

    public static CounterItem Create(string name, DateOnly today) => new(Clean(name), 0, MinStep, false, today);

    public static CounterItem Shift(CounterItem item, int by) => item with { Value = Bound(item.Value + by) };

    public static CounterItem SetDaily(CounterItem item, bool on, DateOnly today) => item with { Daily = on, Day = today };

    public static CounterItem Turn(CounterItem item, DateOnly today)
    {
        if (!item.Daily || (item.Day is { } day && today <= day)) return item;
        return item with { Value = 0, Day = today };
    }

    static CounterItem Normal(CounterItem item) =>
        item with { Name = Clean(item.Name), Value = Bound(item.Value), Step = ClampStep(item.Step) };
}
