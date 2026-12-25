using System.Globalization;
using System.Text.Json;

namespace WinDock.Services;

public sealed record ScoreItem(string Name, int Points);

public static class Scores
{
    public const int MinPlayers = 2;
    public const int MaxPlayers = 6;
    public const int MaxName = 20;
    public const int Limit = 9999;
    public static readonly int[] Steps = [1, 5, 10];

    public static List<ScoreItem> Start(Func<int, string> label) => [new(label(1), 0), new(label(2), 0)];

    public static List<ScoreItem> Parse(string? text, Func<int, string> label)
    {
        try
        {
            var items = JsonSerializer.Deserialize<List<ScoreItem>>(text ?? "[]");
            var players = (items ?? []).OfType<ScoreItem>().Take(MaxPlayers).Select(p => p with { Points = Bound(p.Points) }).ToList();
            if (players.Count < MinPlayers) return Start(label);
            for (var i = 0; i < players.Count; i++) players[i] = players[i] with { Name = Named(players, i, players[i].Name, label) };
            return players;
        }
        catch (JsonException)
        {
            return Start(label);
        }
    }

    public static string Format(IEnumerable<ScoreItem> items) => JsonSerializer.Serialize(items);

    public static string Clean(string? name)
    {
        var text = new string((name ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
        return text.Length > MaxName ? text[..(char.IsHighSurrogate(text[MaxName - 1]) ? MaxName - 1 : MaxName)] : text;
    }

    public static string Shown(int value) => value.ToString(CultureInfo.InvariantCulture);

    public static int Bound(int value) => Math.Clamp(value, -Limit, Limit);

    public static int Stepped(int step) => Steps.Contains(step) ? step : Steps[0];

    public static int Next(int step) => Steps[(Array.IndexOf(Steps, Stepped(step)) + 1) % Steps.Length];

    public static List<ScoreItem> Add(IReadOnlyList<ScoreItem> items, Func<int, string> label) =>
        items.Count >= MaxPlayers ? items.ToList() : items.Append(new ScoreItem(Named(items, items.Count, null, label), 0)).ToList();

    public static List<ScoreItem> Remove(IReadOnlyList<ScoreItem> items, int index) =>
        items.Count <= MinPlayers || index < 0 || index >= items.Count ? items.ToList() : items.Where((_, i) => i != index).ToList();

    public static List<ScoreItem> Rename(IReadOnlyList<ScoreItem> items, int index, string? name, Func<int, string> label) =>
        items.Select((p, i) => i == index ? p with { Name = Named(items, index, name, label) } : p).ToList();

    public static List<ScoreItem> Shift(IReadOnlyList<ScoreItem> items, int index, int by) =>
        items.Select((p, i) => i == index ? p with { Points = Bound(p.Points + by) } : p).ToList();

    public static List<ScoreItem> Zero(IReadOnlyList<ScoreItem> items) => items.Select(p => p with { Points = 0 }).ToList();

    public static int? Leader(IReadOnlyList<ScoreItem> items)
    {
        var top = items.Max(p => p.Points);
        var leaders = items.Select((p, i) => (p.Points, i)).Where(x => x.Points == top).ToList();
        return leaders.Count == 1 ? leaders[0].i : null;
    }

    public static (int First, int Second) Best(IReadOnlyList<ScoreItem> items)
    {
        var sorted = items.Select(p => p.Points).OrderByDescending(v => v).ToList();
        return (sorted[0], sorted.Count > 1 ? sorted[1] : 0);
    }

    static string Named(IReadOnlyList<ScoreItem> items, int index, string? name, Func<int, string> label)
    {
        var text = Clean(name);
        if (text.Length > 0) return text;
        for (var n = 1; ; n++)
        {
            var candidate = label(n);
            if (!items.Where((_, i) => i != index).Any(p => string.Equals(p.Name, candidate, StringComparison.OrdinalIgnoreCase))) return candidate;
        }
    }
}
