namespace WinDock.Services;

public static class Draws
{
    public const string Coin = "coin";
    public const string Die = "die";
    public const string List = "list";
    public static readonly string[] Modes = [Coin, Die, List];

    public const int MinSides = 2;
    public const int MaxSides = 100;
    public const int DefaultSides = 6;
    public const int MinOptions = 2;
    public const int MaxOptions = 50;
    public const int MaxOption = 60;

    public static string Mode(string? mode) => Modes.Contains(mode) ? mode! : Coin;

    public static int Sides(double value) => value is >= MinSides and <= MaxSides ? (int)value : DefaultSides;

    public static List<string> Options(string? text) =>
        (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Length > MaxOption ? line[..(char.IsHighSurrogate(line[MaxOption - 1]) ? MaxOption - 1 : MaxOption)].TrimEnd() : line)
            .Distinct()
            .Take(MaxOptions)
            .ToList();

    public static bool Heads(Func<int, int> next) => next(2) == 0;

    public static int Roll(int sides, Func<int, int> next) => next(sides) + 1;

    public static string? Pick(IReadOnlyList<string> options, ISet<string> drawn, bool unique, Func<int, int> next)
    {
        if (options.Count < MinOptions) return null;
        var pool = unique ? options.Where(o => !drawn.Contains(o)).ToList() : options.ToList();
        if (pool.Count == 0) return null;
        var pick = pool[next(pool.Count)];
        if (unique) drawn.Add(pick);
        return pick;
    }
}
