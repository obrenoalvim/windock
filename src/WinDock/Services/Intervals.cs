using System.Globalization;

namespace WinDock.Services;

public enum IntervalPhase { Prepare, Work, Rest }

public sealed record IntervalPlan(int Prepare, int Work, int Rest, int Sets);

public sealed record IntervalStep(IntervalPhase Phase, int Series, TimeSpan Start, TimeSpan Length);

public sealed record IntervalState(bool Started, bool Running, DateTime StartedAt, TimeSpan Stored, IntervalPlan? Plan)
{
    public static readonly IntervalState Idle = new(false, false, default, TimeSpan.Zero, null);
}

public static class Intervals
{
    public const int MinPrepare = 0, MaxPrepare = 60;
    public const int MinWork = 5, MaxWork = 600;
    public const int MinRest = 0, MaxRest = 600;
    public const int MinSets = 1, MaxSets = 50;

    public static bool Valid(IntervalPlan plan) =>
        plan.Prepare is >= MinPrepare and <= MaxPrepare && plan.Work is >= MinWork and <= MaxWork
        && plan.Rest is >= MinRest and <= MaxRest && plan.Sets is >= MinSets and <= MaxSets;

    public static TimeSpan Total(IntervalPlan plan) =>
        TimeSpan.FromSeconds(plan.Prepare + plan.Sets * plan.Work + (plan.Sets - 1) * plan.Rest);

    public static List<IntervalStep> Steps(IntervalPlan plan)
    {
        var steps = new List<IntervalStep>();
        var start = TimeSpan.Zero;
        void Add(IntervalPhase phase, int series, int seconds)
        {
            if (seconds == 0) return;
            var length = TimeSpan.FromSeconds(seconds);
            steps.Add(new(phase, series, start, length));
            start += length;
        }
        Add(IntervalPhase.Prepare, 0, plan.Prepare);
        for (var series = 1; series <= plan.Sets; series++)
        {
            Add(IntervalPhase.Work, series, plan.Work);
            if (series < plan.Sets) Add(IntervalPhase.Rest, series, plan.Rest);
        }
        return steps;
    }

    public static int Index(IntervalPlan plan, TimeSpan elapsed) =>
        Steps(plan).FindIndex(s => elapsed < s.Start + s.Length);

    public static TimeSpan End(IntervalPlan plan, TimeSpan elapsed) =>
        Steps(plan).Find(s => elapsed < s.Start + s.Length) is { } step ? step.Start + step.Length : Total(plan);

    public static TimeSpan Elapsed(IntervalState state, DateTime utc)
    {
        if (!state.Started) return TimeSpan.Zero;
        if (!state.Running) return state.Stored;
        var span = utc - state.StartedAt;
        return span > TimeSpan.Zero ? span : TimeSpan.Zero;
    }

    public static IntervalState Start(IntervalPlan plan, DateTime utc) => new(true, true, utc, TimeSpan.Zero, plan);

    public static IntervalState Pause(IntervalState state, DateTime utc) => new(true, false, default, Elapsed(state, utc), state.Plan);

    public static IntervalState Resume(IntervalState state, DateTime utc) => new(true, true, utc - state.Stored, TimeSpan.Zero, state.Plan);

    public static IntervalState Skip(IntervalState state, DateTime utc)
    {
        var plan = state.Plan!;
        var elapsed = Elapsed(state, utc);
        var steps = Steps(plan);
        var index = steps.FindIndex(s => elapsed < s.Start + s.Length);
        if (index < 0) return state;
        var next = index + 1 < steps.Count ? steps[index + 1].Start : Total(plan);
        return state.Running ? state with { StartedAt = utc - next } : state with { Stored = next };
    }

    public static string Format(IntervalState state) => !state.Started ? "idle"
        : state.Running ? $"running|{state.StartedAt.ToString("o", CultureInfo.InvariantCulture)}|{PlanText(state.Plan!)}"
        : $"paused|{(long)state.Stored.TotalMilliseconds}|{PlanText(state.Plan!)}";

    public static IntervalState Parse(string? text, DateTime nowUtc)
    {
        var parts = (text ?? "").Split('|');
        if (parts.Length != 3 || ParsePlan(parts[2]) is not { } plan) return IntervalState.Idle;
        var total = Total(plan);
        if (parts[0] == "running" && DateTime.TryParseExact(parts[1], "o", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var started))
        {
            var state = new IntervalState(true, true, started.ToUniversalTime(), TimeSpan.Zero, plan);
            return state.StartedAt > nowUtc + total || Elapsed(state, nowUtc) >= total ? IntervalState.Idle : state;
        }
        if (parts[0] == "paused" && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var stored)
            && stored >= 0 && stored < total.TotalMilliseconds)
            return new(true, false, default, TimeSpan.FromMilliseconds(stored), plan);
        return IntervalState.Idle;
    }

    static string PlanText(IntervalPlan plan) => $"{plan.Prepare},{plan.Work},{plan.Rest},{plan.Sets}";

    static IntervalPlan? ParsePlan(string text)
    {
        var values = text.Split(',').Select(p => int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : -1).ToArray();
        if (values.Length != 4) return null;
        var plan = new IntervalPlan(values[0], values[1], values[2], values[3]);
        return Valid(plan) ? plan : null;
    }
}
