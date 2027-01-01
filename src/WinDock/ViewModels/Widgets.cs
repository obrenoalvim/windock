using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using WinDock.Models;
using WinDock.Services;

namespace WinDock.ViewModels;

public sealed record CompactFace(string Value, string Caption = "", string? Glyph = null, string? Symbol = null,
    double Ring = -1, System.Windows.Media.ImageSource? Image = null, bool Alert = false, string? Tip = null,
    double InnerRing = -1, System.Windows.Media.Brush? Tint = null, System.Windows.Media.Brush? InnerTint = null, double Bar = -1,
    string? Paper = null, bool Dim = false, bool Logo = false)
{
    public bool HasLogo => Image is not null && Logo;
    public bool HasPaper => Paper is not null;
    public bool HasBar => Bar >= 0;
    public bool HasInnerRing => InnerRing >= 0;
    public bool HasTint => Tint is not null;
    public bool HasGlyph => !string.IsNullOrEmpty(Glyph);
    public bool HasSymbol => !string.IsNullOrEmpty(Symbol);
    public bool HasValue => Value.Length > 0;
    public bool HasCaption => Caption.Length > 0;
    public bool HasRing => Ring >= 0;
    public bool HasImage => Image is not null && !Logo;
}

public abstract partial class WidgetTile(string key, WidgetSpec spec) : DockTile, IDisposable
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Spoken))]
    CompactFace? face;

    protected abstract CompactFace Compact();

    public override string Spoken => string.Join(", ", new[] { Loc.T("widget_" + Kind), Face?.Tip }.Where(s => !string.IsNullOrEmpty(s)));

    public void RefreshFace() => Face = Compact();

    public bool Square(bool byDefault) => Spec.Size is { } size ? size == WidgetSpec.SquareSize : byDefault && this is not (NoteWidget or Cs2Widget);

    string? applied = spec.Size;

    public void Resize(string size)
    {
        Spec.Size = applied = size;
        Save();
    }

    public bool TakeResize()
    {
        if (applied == Spec.Size) return false;
        applied = Spec.Size;
        return true;
    }

    public override string Key { get; } = key;
    public WidgetSpec Spec { get; private set; } = spec;
    public string Kind => Spec.Kind;
    public bool Wide => !WidgetSpec.SingleSize.Contains(Kind);
    public virtual bool CanReset => false;
    public virtual bool HasPanel => false;
    public virtual bool KeepsTime => false;

    public virtual DateTime Due(DateTime now) => now.AddSeconds(30);

    public DateTime DueAt { get; set; }
    public event Action<WidgetTile>? Woke;

    public void Poke()
    {
        DueAt = DateTime.MinValue;
        Woke?.Invoke(this);
    }

    public virtual void Dispose() { }

    public static DateTime NextMinute(DateTime now) => now.Date.AddHours(now.Hour).AddMinutes(now.Minute + 1);

    public static DateTime NextSecond(DateTime now, TimeSpan remaining)
    {
        var part = remaining.Ticks % TimeSpan.TicksPerSecond;
        return now.AddTicks(part > 0 ? part : TimeSpan.TicksPerSecond);
    }

    public event Action<string>? Alert;
    public event Action<string>? Confirmed;
    public event Action<WidgetTile>? Edited;

    public abstract void Tick(DateTime now);
    public virtual void Click(DateTime now) { }
    public virtual void Reset() { }
    public virtual bool Wheel(int steps) => false;

    public void Apply(WidgetSpec spec)
    {
        Spec = spec;
        OnApply();
        Poke();
    }

    protected virtual void OnApply() { }

    public void Commit()
    {
        Save();
        Apply(Spec);
    }

    protected double Option(string key) => WidgetOptions.Read(Spec, key);

    protected void Raise(string text) => Alert?.Invoke(text);

    protected void Confirm(string text) => Confirmed?.Invoke(text);

    protected void Save() => Edited?.Invoke(this);

    protected static readonly TimeSpan Second = TimeSpan.FromMilliseconds(900);

    public static string Clock(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes:00}:{t.Seconds:00}";

    public static WidgetTile Create(string key, WidgetSpec spec) => spec.Kind switch
    {
        WidgetSpec.Pomodoro => new PomodoroWidget(key, spec),
        WidgetSpec.Stopwatch => new StopwatchWidget(key, spec),
        WidgetSpec.Timer => new TimerWidget(key, spec),
        WidgetSpec.Interval => new IntervalWidget(key, spec),
        WidgetSpec.Countdown => new CountdownWidget(key, spec),
        WidgetSpec.WorldClock => new WorldClockWidget(key, spec),
        WidgetSpec.Progress => new ProgressWidget(key, spec),
        WidgetSpec.Activity => new ActivityWidget(key, spec),
        WidgetSpec.Battery => new BatteryWidget(key, spec),
        WidgetSpec.Disk => new DiskWidget(key, spec),
        WidgetSpec.Servers => new ServersWidget(key, spec, ServerActions.Real, ServerScan.Shared),
        WidgetSpec.Shots => new ShotsWidget(key, spec),
        WidgetSpec.Photos => new PhotosWidget(key, spec),
        WidgetSpec.Usage => new UsageWidget(key, spec, UsageMeter.Shared),
        WidgetSpec.Peripherals => new PeripheralsWidget(key, spec),
        WidgetSpec.Claude => new ClaudeWidget(key, spec),
        WidgetSpec.Music => new MusicWidget(key, spec),
        WidgetSpec.Weather => new WeatherWidget(key, spec),
        WidgetSpec.Mic => new MicWidget(key, spec),
        WidgetSpec.Network => new NetworkWidget(key, spec),
        WidgetSpec.Note => new NoteWidget(key, spec),
        WidgetSpec.Todo => new TodoWidget(key, spec),
        WidgetSpec.Snippets => new SnippetsWidget(key, spec),
        WidgetSpec.Clipboard => new ClipboardWidget(key, spec, ClipHistory.Shared),
        WidgetSpec.Water => new WaterWidget(key, spec),
        WidgetSpec.Currency => new CurrencyWidget(key, spec),
        WidgetSpec.Rigdeck => new RigdeckWidget(key, spec),
        WidgetSpec.Steam or WidgetSpec.Epic or WidgetSpec.Gog or WidgetSpec.Ea or WidgetSpec.Ubisoft or WidgetSpec.BattleNet => new GamesWidget(key, spec, Games.ForKind(spec.Kind)),
        WidgetSpec.Uninstall => new UninstallWidget(key, spec),
        WidgetSpec.Convert => new ConvertWidget(key, spec),
        WidgetSpec.Shelf => new ShelfWidget(key, spec),
        WidgetSpec.Cleanup => new CleanupWidget(key, spec),
        WidgetSpec.Cs2 => new Cs2Widget(key, spec),
        WidgetSpec.ColorPicker => new ColorPickWidget(key, spec),
        WidgetSpec.TextGrab => new TextGrabWidget(key, spec, TextGrabHistory.Shared, TextGrab.ReadAsync, TextGrab.Copy),
        WidgetSpec.Search => new SearchWidget(key, spec),
        WidgetSpec.Units => new UnitsWidget(key, spec),
        WidgetSpec.Calc => new CalcWidget(key, spec),
        WidgetSpec.Draw => new DrawWidget(key, spec),
        WidgetSpec.Counter => new CounterWidget(key, spec),
        WidgetSpec.Score => new ScoreWidget(key, spec),
        WidgetSpec.Uptime => new UptimeWidget(key, spec, Uptime.For),
        WidgetSpec.Feed => new FeedWidget(key, spec, Feeds.For),
        WidgetSpec.GitHub => new GitHubWidget(key, spec, GitHubMonitor.Shared),
        WidgetSpec.Password => new PasswordWidget(key, spec),
        WidgetSpec.QrCode => new QrWidget(key, spec),
        WidgetSpec.Reminders => new ReminderWidget(key, spec),
        WidgetSpec.Habits => new HabitWidget(key, spec),
        WidgetSpec.Calendar => new CalendarWidget(key, spec, Agenda.For),
        WidgetSpec.Awake => new KeepAwakeWidget(key, spec, KeepAwake.Shared),
        WidgetSpec.Power => new PowerWidget(key, spec, Power.Shared),
        _ => new ClockWidget(key, spec)
    };
}

public sealed partial class SearchWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const string SearchGlyph = "\uE721";

    protected override CompactFace Compact() => new("", Glyph: SearchGlyph, Tip: Tip);

    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    [ObservableProperty] string tip = "";

    public override void Tick(DateTime now) => Tip = Loc.T("searchWidgetHint");
}

public sealed partial class ClockWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    protected override CompactFace Compact() => new(Time, DateTime.Now.ToString("ddd d", Loc.Instance.Culture).Replace(".", ""), Tip: Hint ?? Date);

    [ObservableProperty] string time = "";
    [ObservableProperty] string date = "";
    [ObservableProperty] string? hint;
    [ObservableProperty] bool analog;
    [ObservableProperty] bool showSeconds;
    [ObservableProperty] DateTime moment;

    bool Seconds => Option("seconds") > 0;

    public override void Tick(DateTime now)
    {
        var culture = Loc.Instance.Culture;
        var pt = Loc.Instance.Language == Loc.Portuguese;
        var h24 = Option("hours") switch { 1 => true, 2 => false, _ => pt };
        Time = now.ToString((h24 ? "HH:mm" : "h:mm") + (Seconds ? ":ss" : ""), culture);
        Date = now.ToString(pt ? "ddd, d MMM" : "ddd, MMM d", culture).Replace(".", "");
        Analog = Option("face") > 0;
        Hint = Analog ? $"{Time} · {Date}" : null;
        ShowSeconds = Seconds;
        Moment = now;
    }

    public override void Click(DateTime now) => ShellGuard.Notifications();

    public override DateTime Due(DateTime now) =>
        Seconds ? now.AddTicks(TimeSpan.TicksPerSecond - now.Ticks % TimeSpan.TicksPerSecond) : NextMinute(now);
}

public sealed partial class WorldClockWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    protected override CompactFace Compact() => new(Hour, City, Tip: Tip);

    [ObservableProperty] string time = "";
    [ObservableProperty] string hour = "";
    [ObservableProperty] string city = "";
    [ObservableProperty] string offset = "";
    [ObservableProperty] string tip = "";
    [ObservableProperty] string marker = "";
    [ObservableProperty] bool analog;
    [ObservableProperty] DateTime moment;

    public override DateTime Due(DateTime now) => NextMinute(now);

    public static string DayMark(DateTime local, DateTime there)
    {
        var days = (there.Date - local.Date).Days;
        return days > 0 ? "+1" : days < 0 ? "-1" : "";
    }

    public static string TimeText(DateTime there, bool h24) =>
        h24 ? there.ToString("HH:mm", CultureInfo.InvariantCulture) : there.ToString("h:mm tt", CultureInfo.InvariantCulture);

    public static string OffsetText(TimeSpan diff)
    {
        if (diff == TimeSpan.Zero) return Loc.T("sameTime");
        var abs = diff.Duration();
        var minutes = abs.Minutes > 0 ? $":{abs.Minutes:00}" : "";
        return $"{(diff < TimeSpan.Zero ? "-" : "+")}{(int)abs.TotalHours}{minutes} h";
    }

    public override void Tick(DateTime now)
    {
        var entry = WorldCities.All[(int)Option("city")];
        var zone = TimeZoneInfo.FindSystemTimeZoneById(entry.Zone);
        var utc = now.ToUniversalTime();
        var there = TimeZoneInfo.ConvertTimeFromUtc(utc, zone);
        var pt = Loc.Instance.Language == Loc.Portuguese;
        var h24 = Option("hours") switch { 1 => true, 2 => false, _ => pt };
        var culture = Loc.Instance.Culture;
        var day = there.ToString(pt ? "ddd, d MMM" : "ddd, MMM d", culture).Replace(".", "");
        var mark = DayMark(utc.ToLocalTime(), there);
        Time = TimeText(there, h24);
        Hour = h24 ? Time : there.ToString("h:mm", CultureInfo.InvariantCulture);
        Analog = Option("face") > 0;
        Moment = there;
        Marker = h24 ? Time : there.ToString("tt", CultureInfo.InvariantCulture);
        City = Loc.T(entry.Key);
        Offset = OffsetText(zone.GetUtcOffset(utc) - TimeZoneInfo.Local.GetUtcOffset(utc));
        Tip = $"{City} · {(h24 && !Analog ? "" : $"{Time} · ")}{(mark.Length > 0 ? $"{day} {mark}" : day)} · {Offset}";
    }
}

public enum PomodoroPhase { Idle, Focus, Extra, Break }

public sealed partial class PomodoroWidget : WidgetTile
{
    protected override CompactFace Compact() => new(Text, Label, Ring: Progress, Tip: Done.Length > 0 ? $"{Label} · {Done}" : Label);

    sealed class Cycle
    {
        public PomodoroPhase Phase;
        public bool Running;
        public DateTime EndsAt, Day;
        public TimeSpan Left, Length, Slept;
        public int Completed, Today;
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<WidgetSpec, Cycle> Cycles = new();
    static readonly TimeSpan Nap = TimeSpan.FromSeconds(10);
    static event Action<Cycle>? Shared;

    Cycle cycle;

    public PomodoroWidget(string key, WidgetSpec spec) : base(key, spec)
    {
        cycle = Cycles.GetValue(spec, _ => new Cycle());
        Shared += OnShared;
    }

    void OnShared(Cycle changed)
    {
        if (ReferenceEquals(changed, cycle)) Poke();
    }

    void Share() => Shared?.Invoke(cycle);

    public override void Dispose()
    {
        Shared -= OnShared;
        base.Dispose();
    }

    public Func<TimeSpan> Idle { get; set; } = UserIdle.Elapsed;
    public Func<TimeSpan> Slept { get; set; } = UserIdle.Slept;
    public bool Smart => Spec.Mode == WidgetSpec.PomodoroSmart;
    public PomodoroPhase Phase => cycle.Phase;
    public bool Running => cycle.Running;
    public override bool KeepsTime => Running;
    public override DateTime Due(DateTime now) =>
        Phase == PomodoroPhase.Extra ? now.AddSeconds(1) : Running ? NextSecond(now, cycle.EndsAt - now.ToUniversalTime()) : DateTime.MaxValue;
    public int Completed => cycle.Completed;
    public int Today => cycle.Today;
    public override bool CanReset => Phase != PomodoroPhase.Idle;

    int Focus => (int)Option(WidgetSpec.MinutesKey);
    TimeSpan IdleLimit => TimeSpan.FromSeconds(Option("idle"));

    [ObservableProperty] string text = "25:00";
    [ObservableProperty] string label = "";
    [ObservableProperty] string done = "";
    [ObservableProperty] double progress;
    [ObservableProperty] bool isBreak;

    protected override void OnApply()
    {
        var current = cycle;
        cycle = Cycles.GetValue(Spec, _ => current);
        if (Phase != PomodoroPhase.Extra || Smart) return;
        StartBreak(DateTime.UtcNow, TimeSpan.Zero);
        Share();
    }

    public override void Click(DateTime now)
    {
        var utc = now.ToUniversalTime();
        if (!SleptThrough(utc))
        {
            if (Phase == PomodoroPhase.Extra) StartBreak(utc, utc - cycle.EndsAt);
            else if (Phase == PomodoroPhase.Idle) Begin(PomodoroPhase.Focus, TimeSpan.FromMinutes(Focus), utc);
            else if (Running)
            {
                cycle.Left = cycle.EndsAt - utc;
                cycle.Running = false;
            }
            else
            {
                cycle.EndsAt = utc + cycle.Left;
                cycle.Running = true;
            }
        }
        Share();
        Tick(now);
    }

    public override void Reset()
    {
        cycle.Phase = PomodoroPhase.Idle;
        cycle.Running = false;
        Share();
        Tick(DateTime.Now);
    }

    void Begin(PomodoroPhase phase, TimeSpan duration, DateTime utc)
    {
        cycle.Phase = phase;
        cycle.Length = duration;
        cycle.EndsAt = utc + duration;
        cycle.Left = duration;
        cycle.Slept = Slept();
        cycle.Running = true;
    }

    void StartBreak(DateTime utc, TimeSpan extra)
    {
        var bonus = TimeSpan.FromSeconds(Math.Floor(Math.Max(0, extra.TotalSeconds) * Option("bonus") / 100));
        var pause = TimeSpan.FromMinutes(Completed % (int)Option("rounds") == 0 ? Option("longBreak") : Option("shortBreak")) + bonus;
        Begin(PomodoroPhase.Break, pause, utc);
        Raise(bonus > TimeSpan.Zero
            ? Loc.F("pomodoroBreakBonus", Clock(pause), Clock(bonus))
            : Loc.F("pomodoroBreak", (int)pause.TotalMinutes));
    }

    void CountFocus()
    {
        var ended = cycle.EndsAt.ToLocalTime().Date;
        cycle.Completed++;
        if (ended != cycle.Day) (cycle.Day, cycle.Today) = (ended, 0);
        cycle.Today++;
    }

    void FinishFocus(DateTime utc)
    {
        CountFocus();
        if (Smart && Idle() < IdleLimit) cycle.Phase = PomodoroPhase.Extra;
        else StartBreak(utc, TimeSpan.Zero);
    }

    bool SleptThrough(DateTime utc)
    {
        var total = Slept();
        var asleep = total - cycle.Slept;
        cycle.Slept = total;
        var past = utc - cycle.EndsAt;
        if (!Smart || asleep < Nap || past <= TimeSpan.Zero) return false;
        if (Phase == PomodoroPhase.Focus && Running) CountFocus();
        else if (Phase != PomodoroPhase.Extra) return false;
        StartBreak(utc, past - asleep);
        return true;
    }

    bool Advance(DateTime utc)
    {
        if (SleptThrough(utc)) return true;
        if (Phase == PomodoroPhase.Extra)
        {
            var idle = Idle();
            if (idle < IdleLimit) return false;
            StartBreak(utc, utc - idle - cycle.EndsAt);
            return true;
        }
        if (!Running || utc < cycle.EndsAt) return false;
        if (Phase == PomodoroPhase.Focus) FinishFocus(utc);
        else
        {
            if (Option("auto") > 0) Begin(PomodoroPhase.Focus, TimeSpan.FromMinutes(Focus), utc);
            else (cycle.Phase, cycle.Running) = (PomodoroPhase.Idle, false);
            Raise(Loc.T("pomodoroFocus"));
        }
        return true;
    }

    public override void Tick(DateTime now)
    {
        var utc = now.ToUniversalTime();
        if (Advance(utc)) Share();

        var extra = Phase == PomodoroPhase.Extra;
        var remaining = Phase == PomodoroPhase.Idle ? TimeSpan.FromMinutes(Focus) : Running ? cycle.EndsAt - utc : cycle.Left;
        if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
        Done = Today > 0 && now.Date == cycle.Day ? Today.ToString(CultureInfo.InvariantCulture) : "";
        Text = extra ? "+" + Clock(utc > cycle.EndsAt ? utc - cycle.EndsAt : TimeSpan.Zero) : Clock(remaining + TimeSpan.FromMilliseconds(999));
        Progress = extra ? 1 : Phase == PomodoroPhase.Idle || cycle.Length <= TimeSpan.Zero ? 0 : 1 - remaining / cycle.Length;
        IsBreak = Phase == PomodoroPhase.Break;
        Label = Phase switch
        {
            PomodoroPhase.Focus => Running ? Loc.T("focus") : Loc.T("paused"),
            PomodoroPhase.Extra => Loc.T("pomodoroExtra"),
            PomodoroPhase.Break => Running ? Loc.T("break") : Loc.T("paused"),
            _ => Loc.T("pomodoro")
        };
    }
}

public abstract class SavedWidget<T> : WidgetTile
{
    static event Action<WidgetSpec>? Shared;

    string? read;
    T state;

    protected SavedWidget(string key, WidgetSpec spec, T empty) : base(key, spec)
    {
        state = empty;
        Shared += OnShared;
    }

    void OnShared(WidgetSpec changed)
    {
        if (ReferenceEquals(changed, Spec)) Poke();
    }

    public override void Dispose()
    {
        Shared -= OnShared;
        base.Dispose();
    }

    protected abstract T Read(string? text);
    protected abstract string Write(T value);

    protected T State
    {
        get
        {
            if (Spec.Text != read) (read, state) = (Spec.Text, Read(Spec.Text));
            return state;
        }
        set
        {
            Spec.Text = Write(value);
            Save();
            Share();
        }
    }

    protected void Share() => Shared?.Invoke(Spec);
}

public sealed record StopwatchState(bool Running, TimeSpan Stored, DateTime StartedAt, IReadOnlyList<TimeSpan> Laps)
{
    public static readonly StopwatchState Stopped = new(false, TimeSpan.Zero, default, []);
}

public sealed partial class StopwatchWidget(string key, WidgetSpec spec) : SavedWidget<StopwatchState>(key, spec, StopwatchState.Stopped)
{
    public const int MaxLaps = 20;
    static readonly long MaxMilliseconds = (long)TimeSpan.FromDays(3650).TotalMilliseconds;

    protected override CompactFace Compact() => new(Text.Split('.')[0], Label, Glyph: "\uE916", Tip: Tip);

    protected override StopwatchState Read(string? text) => Parse(text, DateTime.UtcNow);
    protected override string Write(StopwatchState value) => Format(value);

    public bool Running => State.Running;
    public IReadOnlyList<TimeSpan> Laps => State.Laps;
    public bool CanMark => Running && State.Laps.Count < MaxLaps;
    public override DateTime Due(DateTime now) => Running ? now.AddMilliseconds(200) : DateTime.MaxValue;
    public override bool CanReset => Running || State.Stored > TimeSpan.Zero || State.Laps.Count > 0;

    [ObservableProperty] string text = "00:00.0";
    [ObservableProperty] string label = "";
    [ObservableProperty] string tip = "";

    public TimeSpan Elapsed(DateTime now)
    {
        var span = Running ? now.ToUniversalTime() - State.StartedAt : TimeSpan.Zero;
        return State.Stored + (span > TimeSpan.Zero ? span : TimeSpan.Zero);
    }

    public static StopwatchState Parse(string? text, DateTime nowUtc)
    {
        var parts = (text ?? "").Split('|');
        if (parts.Length != 4 || !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var stored) || stored > MaxMilliseconds) return StopwatchState.Stopped;
        var laps = new List<TimeSpan>();
        if (parts[3].Length > 0)
            foreach (var part in parts[3].Split(','))
            {
                if (!long.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var lap) || lap > MaxMilliseconds) return StopwatchState.Stopped;
                laps.Add(TimeSpan.FromMilliseconds(lap));
            }
        if (parts[0] == "paused") return new(false, TimeSpan.FromMilliseconds(stored), default, laps);
        if (parts[0] == "running" && DateTime.TryParseExact(parts[1], "o", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var started))
            return new(true, TimeSpan.FromMilliseconds(stored), started.ToUniversalTime() < nowUtc ? started.ToUniversalTime() : nowUtc, laps);
        return StopwatchState.Stopped;
    }

    public static string Format(StopwatchState s) =>
        $"{(s.Running ? "running" : "paused")}|{(s.Running ? s.StartedAt.ToString("o", CultureInfo.InvariantCulture) : "")}|{(long)s.Stored.TotalMilliseconds}|{string.Join(',', s.Laps.Select(l => (long)l.TotalMilliseconds))}";

    public override void Click(DateTime now)
    {
        State = Running
            ? State with { Running = false, Stored = Elapsed(now), StartedAt = default }
            : State with { Running = true, StartedAt = now.ToUniversalTime() };
        Tick(now);
    }

    public void Mark(DateTime now)
    {
        if (!CanMark) return;
        State = State with { Laps = [.. State.Laps, Elapsed(now)] };
        Tick(now);
    }

    public override void Reset()
    {
        State = StopwatchState.Stopped;
        Tick(DateTime.Now);
    }

    static string Show(TimeSpan t) => t.TotalHours >= 1 ? Clock(t) : $"{t.Minutes:00}:{t.Seconds:00}.{t.Milliseconds / 100}";

    public override void Tick(DateTime now)
    {
        var t = Elapsed(now);
        Text = Show(t);
        Label = Running ? Loc.T("stopwatch") : t > TimeSpan.Zero ? Loc.T("paused") : Loc.T("stopwatchStart");
        Tip = string.Join('\n', State.Laps.Select((lap, i) => Loc.F("stopwatchLapTip", i + 1, Show(lap))).TakeLast(3).Prepend(Label));
    }
}

public sealed record TimerState(bool Started, bool Running, DateTime EndsAt, TimeSpan Left, int Minutes)
{
    public static readonly TimerState Idle = new(false, false, default, TimeSpan.Zero, 0);
}

public sealed partial class TimerWidget(string key, WidgetSpec spec) : SavedWidget<TimerState>(key, spec, TimerState.Idle)
{
    const int MaxMinutes = 180;

    protected override CompactFace Compact() => new(Text, Label, Ring: Progress, Tip: Label);

    protected override TimerState Read(string? text) => Parse(text, DateTime.UtcNow);
    protected override string Write(TimerState value) => Format(value);

    int Chosen => Math.Clamp(Spec.Minutes ?? 10, 1, MaxMinutes);

    public bool Running => State.Running;
    public bool Started => State.Started;
    public override bool KeepsTime => Running;
    public override DateTime Due(DateTime now) => Running ? NextSecond(now, State.EndsAt - now.ToUniversalTime()) : DateTime.MaxValue;
    public override bool CanReset => Started;

    [ObservableProperty] string text = "";
    [ObservableProperty] string label = "";
    [ObservableProperty] double progress;

    public static TimerState Parse(string? text, DateTime nowUtc)
    {
        var parts = (text ?? "").Split('|');
        if (parts.Length != 3 || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var minutes) || minutes is < 1 or > MaxMinutes) return TimerState.Idle;
        var total = TimeSpan.FromMinutes(minutes);
        if (parts[0] == "running" && DateTime.TryParseExact(parts[1], "o", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var ends))
            return new(true, true, ends.ToUniversalTime() < nowUtc + total ? ends.ToUniversalTime() : nowUtc + total, TimeSpan.Zero, minutes);
        if (parts[0] == "paused" && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var left) && left <= (long)total.TotalMilliseconds)
            return new(true, false, default, TimeSpan.FromMilliseconds(left), minutes);
        return TimerState.Idle;
    }

    public static string Format(TimerState s) => !s.Started ? "idle"
        : s.Running ? $"running|{s.EndsAt.ToString("o", CultureInfo.InvariantCulture)}|{s.Minutes}"
        : $"paused|{(long)s.Left.TotalMilliseconds}|{s.Minutes}";

    public override void Click(DateTime now)
    {
        var utc = now.ToUniversalTime();
        if (!Started) State = new(true, true, utc.AddMinutes(Chosen), TimeSpan.Zero, Chosen);
        else if (Running) State = State with { Running = false, EndsAt = default, Left = TimeSpan.FromTicks(Math.Max(0, (State.EndsAt - utc).Ticks)) };
        else State = State with { Running = true, EndsAt = utc + State.Left, Left = TimeSpan.Zero };
        Tick(now);
    }

    public override void Reset()
    {
        State = TimerState.Idle;
        Tick(DateTime.Now);
    }

    public override bool Wheel(int steps)
    {
        if (Started) return false;
        Spec.Minutes = Math.Clamp(Chosen + steps, 1, MaxMinutes);
        Save();
        Share();
        Tick(DateTime.Now);
        return true;
    }

    public override void Tick(DateTime now)
    {
        var utc = now.ToUniversalTime();
        if (Running && utc >= State.EndsAt)
        {
            var ended = State;
            State = TimerState.Idle;
            Raise(Loc.F("timerEnded", ended.Minutes, ended.EndsAt.ToLocalTime().ToString("HH:mm", Loc.Instance.Culture)));
        }
        var total = TimeSpan.FromMinutes(Started ? State.Minutes : Chosen);
        var remaining = !Started ? total : Running ? State.EndsAt - utc : State.Left;
        if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;
        Text = Clock(remaining + TimeSpan.FromMilliseconds(999));
        Progress = Started ? 1 - remaining / total : 0;
        Label = !Started ? Loc.T("timerHint") : Running ? Loc.T("timer") : Loc.T("paused");
    }
}

public sealed partial class IntervalWidget(string key, WidgetSpec spec) : SavedWidget<IntervalState>(key, spec, IntervalState.Idle)
{
    protected override CompactFace Compact() => new(Text, PhaseText.Replace(' ', '\n'), Ring: Progress, Tip: Label);

    protected override IntervalState Read(string? text) => Intervals.Parse(text, DateTime.UtcNow);
    protected override string Write(IntervalState value) => Intervals.Format(value);

    int? lastStep;

    public event Action? Chimed;

    public bool Running => State.Running;
    public bool Started => State.Started;
    public IntervalPhase? Phase { get; private set; }
    public string PhaseText { get; private set; } = "";
    public override bool HasPanel => true;
    public override bool KeepsTime => Running;
    public override bool CanReset => Started;

    [ObservableProperty] string text = "";
    [ObservableProperty] string label = "";
    [ObservableProperty] double progress;

    IntervalPlan Chosen => new((int)Option("prepare"), (int)Option("work"), (int)Option("rest"), (int)Option("sets"));

    public override DateTime Due(DateTime now)
    {
        if (!Running) return DateTime.MaxValue;
        var plan = State.Plan!;
        var elapsed = Intervals.Elapsed(State, now.ToUniversalTime());
        return NextSecond(now, Intervals.End(plan, elapsed) - elapsed);
    }

    public void Start(DateTime now)
    {
        State = Intervals.Start(Chosen, now.ToUniversalTime());
        Tick(now);
    }

    public void Pause(DateTime now)
    {
        if (!Running) return;
        State = Intervals.Pause(State, now.ToUniversalTime());
        Tick(now);
    }

    public void Resume(DateTime now)
    {
        if (!Started || Running) return;
        State = Intervals.Resume(State, now.ToUniversalTime());
        Tick(now);
    }

    public void Skip(DateTime now)
    {
        if (!Started) return;
        var utc = now.ToUniversalTime();
        var next = Intervals.Skip(State, utc);
        if (Intervals.Elapsed(next, utc) >= Intervals.Total(next.Plan!)) Finish();
        else State = next;
        Tick(now);
    }

    public override void Reset()
    {
        State = IntervalState.Idle;
        Tick(DateTime.Now);
    }

    public override void Tick(DateTime now)
    {
        var utc = now.ToUniversalTime();
        if (Started && Intervals.Elapsed(State, utc) >= Intervals.Total(State.Plan!)) Finish();
        Show(utc);
    }

    void Finish()
    {
        State = IntervalState.Idle;
        Raise(Loc.T("intervalDone"));
    }

    void Show(DateTime utc)
    {
        var state = State;
        if (!state.Started)
        {
            lastStep = null;
            Phase = null;
            PhaseText = "";
            var total = Intervals.Total(Chosen);
            Text = Clock(total);
            Progress = 0;
            Label = Loc.T("intervalHint");
            return;
        }
        var plan = state.Plan!;
        var elapsed = Intervals.Elapsed(state, utc);
        var index = Intervals.Index(plan, elapsed);
        if (lastStep is { } previous && previous != index) Chimed?.Invoke();
        lastStep = index;
        var step = Intervals.Steps(plan)[index];
        Phase = step.Phase;
        PhaseText = PhaseName(step, plan.Sets);
        Text = Clock(step.Start + step.Length - elapsed + TimeSpan.FromMilliseconds(999));
        Progress = elapsed / Intervals.Total(plan);
        Label = state.Running ? PhaseText : $"{PhaseText} · {Loc.T("paused")}";
    }

    static string PhaseName(IntervalStep step, int sets) => step.Phase switch
    {
        IntervalPhase.Work => Loc.F("intervalWork", step.Series, sets),
        IntervalPhase.Rest => Loc.F("intervalRest", step.Series, sets),
        _ => Loc.T("intervalPrepare")
    };
}

public sealed partial class CountdownWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    protected override CompactFace Compact() => new(Text, Label, Tip: Label);

    static readonly string[] Fixed = ["yyyy-MM-dd", "dd/MM/yyyy", "d/M/yyyy"];
    static readonly string[] Yearly = ["MM-dd", "dd/MM", "d/M"];

    [ObservableProperty] string text = "";
    [ObservableProperty] string label = "";

    public static DateTime? Target(string? date, DateTime today)
    {
        var day = today.Date;
        var input = string.IsNullOrWhiteSpace(date) ? "12-25" : date.Trim();
        if (DateTime.TryParseExact(input, Fixed, CultureInfo.InvariantCulture, DateTimeStyles.None, out var exact)) return exact.Date;
        if (!DateTime.TryParseExact("2000-" + Normalize(input), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var yearly)) return null;
        var next = OnYear(yearly, day.Year);
        return next < day ? OnYear(yearly, day.Year + 1) : next;
    }

    static string Normalize(string input)
    {
        foreach (var f in Yearly)
            if (DateTime.TryParseExact("2000|" + input, "yyyy|" + f, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                return d.ToString("MM-dd", CultureInfo.InvariantCulture);
        return input;
    }

    static DateTime OnYear(DateTime monthDay, int year) =>
        new(year, monthDay.Month, Math.Min(monthDay.Day, DateTime.DaysInMonth(year, monthDay.Month)));

    public override DateTime Due(DateTime now) => now.Date.AddDays(1);

    public static int? DaysLeft(string? date, DateTime today) =>
        Target(date, today) is { } t ? Math.Max(0, (t - today.Date).Days) : null;

    public override void Tick(DateTime now)
    {
        var name = string.IsNullOrWhiteSpace(Spec.Label) ? (string.IsNullOrWhiteSpace(Spec.Date) ? Loc.T("christmas") : "") : Spec.Label!;
        if (DaysLeft(Spec.Date, now) is not { } days)
        {
            Text = "?";
            Label = Loc.T("countdownBad");
            return;
        }
        Text = days.ToString(CultureInfo.InvariantCulture);
        Label = days switch
        {
            0 when Target(Spec.Date, now) < now.Date => name.Length > 0 ? Loc.F("wasPast", name) : Loc.T("datePast"),
            0 => name.Length > 0 ? Loc.F("todayIs", name) : Loc.T("today"),
            1 => name.Length > 0 ? Loc.F("dayTo", name) : Loc.T("dayLeft"),
            _ => name.Length > 0 ? Loc.F("daysTo", name) : Loc.T("daysLeft")
        };
    }
}

public sealed partial class ProgressWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    protected override CompactFace Compact() => new(Text, Label, Ring: Value, Tip: Label);

    public static readonly string[] Periods = ["day", "week", "month", "year"];

    int period = Math.Max(0, Array.IndexOf(Periods, spec.Label ?? "day"));

    [ObservableProperty] string text = "";
    [ObservableProperty] string label = "";
    [ObservableProperty] double value;

    public static double Fraction(string period, DateTime now)
    {
        var (start, end) = period switch
        {
            "week" => (now.Date.AddDays(-(((int)now.DayOfWeek + 6) % 7)), now.Date.AddDays(7 - (((int)now.DayOfWeek + 6) % 7))),
            "month" => (new DateTime(now.Year, now.Month, 1), new DateTime(now.Year, now.Month, 1).AddMonths(1)),
            "year" => (new DateTime(now.Year, 1, 1), new DateTime(now.Year + 1, 1, 1)),
            _ => (now.Date, now.Date.AddDays(1))
        };
        return Math.Clamp((now - start) / (end - start), 0, 1);
    }

    public override DateTime Due(DateTime now)
    {
        var days = Periods[period] switch { "week" => 7, "month" => 30, "year" => 365, _ => 1 };
        return now.AddMinutes(Math.Max(1, days * 24 * 60 / 200.0));
    }

    public override void Click(DateTime now)
    {
        period = (period + 1) % Periods.Length;
        Spec.Label = Periods[period];
        Save();
        Tick(now);
    }

    public override void Tick(DateTime now)
    {
        var f = Fraction(Periods[period], now);
        Value = f;
        Text = $"{Math.Floor(f * 100):0}%";
        Label = Loc.T("progress_" + Periods[period]);
    }
}

public sealed partial class ActivityWidget(string key, WidgetSpec spec, SharedReading<MachineLoad>? source = null) : WidgetTile(key, spec)
{
    protected override CompactFace Compact() => new(CpuText, $"RAM {RamText}", Ring: Cpu, Tip: $"CPU {CpuText} · RAM {RamText} · GPU {GpuText}");

    static readonly SharedReading<MachineLoad> Machine = ReadMachine();
    readonly SharedReading<MachineLoad> source = source ?? Machine;
    bool holding;
    DateTime last;

    static SharedReading<MachineLoad> ReadMachine()
    {
        var stats = new SystemStats();
        var gpu = new GpuMeter();
        return new(_ => new(stats.Cpu(), SystemStats.Ram(), gpu.Sample()), gpu.Dispose);
    }

    public override void Dispose()
    {
        if (holding) source.Release();
        holding = false;
    }

    public override DateTime Due(DateTime now) => now.AddSeconds(1);

    [ObservableProperty] double cpu;
    [ObservableProperty] string cpuText = "";
    [ObservableProperty] string ramText = "";
    [ObservableProperty] string gpuText = "";

    public override void Tick(DateTime now)
    {
        if (now - last < Second) return;
        last = now;
        if (!holding)
        {
            holding = true;
            source.Hold();
        }
        var (c, r, gpu) = source.Read(now);
        Cpu = c / 100;
        CpuText = $"{c:0}%";
        RamText = $"{r:0}%";
        GpuText = gpu is { } g ? $"{g:0}%" : "—";
    }
}
public sealed partial class BatteryWidget : WidgetTile
{
    protected override CompactFace Compact() => new(Text, Ring: Level, Tip: Tip);

    public BatteryWidget(string key, WidgetSpec spec) : base(key, spec) =>
        Microsoft.Win32.SystemEvents.PowerModeChanged += PowerChanged;

    void PowerChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
    {
        if (e.Mode == Microsoft.Win32.PowerModes.StatusChange) System.Windows.Application.Current?.Dispatcher.BeginInvoke(Poke);
    }

    public override void Dispose()
    {
        Microsoft.Win32.SystemEvents.PowerModeChanged -= PowerChanged;
        base.Dispose();
    }

    public override DateTime Due(DateTime now) => Present ? now.AddMinutes(1) : DateTime.MaxValue;

    public bool Present { get; private set; }


    [ObservableProperty] string text = "";
    [ObservableProperty] string glyph = "";
    [ObservableProperty] string tip = "";
    [ObservableProperty] double level;

    public override void Tick(DateTime now)
    {
        var battery = SystemStats.Battery();
        Present = battery.Present;
        Text = battery.Present ? $"{battery.Percent}%" : Loc.T("plugged");
        Level = battery.Present ? battery.Percent / 100.0 : 1;
        Glyph = battery.Present ? SystemTile.BatteryGlyphFor(battery.Percent, battery.Charging) : "\uE945";
        Tip = SystemTile.DescribeBattery(battery);
    }
}

public sealed partial class DiskWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const string DiskGlyph = "\uEDA2";
    const double LowShare = 0.10, RecoverShare = 0.12;

    static readonly HashSet<string> Warned = new(StringComparer.OrdinalIgnoreCase);
    bool reading;

    [ObservableProperty] string tip = "";

    public event Action? Changed;

    public IReadOnlyList<Disk> Found { get; private set; } = [];
    public Disk? Shown => Disks.Shown(Found, Spec.Text);

    protected override CompactFace Compact() => Shown is { } disk
        ? new(disk.Letter, Ring: disk.Used, Alert: disk.FreeShare < LowShare, Tip: Tip)
        : new("", Glyph: DiskGlyph, Tip: Tip, Dim: true);

    public override DateTime Due(DateTime now) => now.AddSeconds(60);
    public override bool HasPanel => true;

    public override void Tick(DateTime now) => Reread();

    public async void Reread()
    {
        if (reading) return;
        reading = true;
        try { Show(await Disks.ReadAsync(Disks.Drives)); }
        finally { reading = false; }
    }

    public void Show(IReadOnlyList<Disk> disks)
    {
        Found = disks;
        var culture = Loc.Instance.Culture;
        if (Shown is { } disk)
        {
            Tip = $"{disk.Letter} {Loc.F("diskSpace", Disks.Size(disk.Free, culture), Disks.Size(disk.Total, culture))}";
            Warn(disk);
        }
        else Tip = Loc.T("diskNone");
        RefreshFace();
        Changed?.Invoke();
    }

    public void Choose(string root)
    {
        Spec.Text = root;
        Save();
        Show(Found);
    }

    void Warn(Disk disk)
    {
        if (disk.FreeShare >= RecoverShare) Warned.Remove(disk.Root);
        else if (disk.FreeShare < LowShare && Warned.Add(disk.Root))
            Raise(Loc.F("diskLow", disk.Letter, Disks.Size(disk.Free, Loc.Instance.Culture)));
    }
}

public sealed partial class ShotsWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const string ShotsGlyph = "\uE722";

    protected override CompactFace Compact() => new("", Glyph: ShotsGlyph, Tip: Tip);

    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    [ObservableProperty] string tip = "";

    public void Copy(string path)
    {
        try
        {
            if (Screenshots.Load(path) is not { } image) return;
            System.Windows.Clipboard.SetImage(image);
            Confirm(Loc.T("shotCopied"));
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            Confirm(Loc.T("colorCopyBusy"));
        }
    }

    public override void Tick(DateTime now) => Tip = Loc.T("widget_shots");
}

public sealed partial class PhotosWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const string PhotosGlyph = "\uE8B9";

    PhotoDeck? deck;
    int generation;
    DateTime shownAt;

    public event Action? Changed;

    public System.Windows.Media.ImageSource? Image { get; private set; }
    public string? Current { get; private set; }
    public string Folder => string.IsNullOrWhiteSpace(Spec.Text) ? Photos.DefaultFolder() : Spec.Text;

    protected override CompactFace Compact() => new("", Image: Image, Glyph: Image is null ? PhotosGlyph : null, Tip: Loc.T("widget_photos"));

    public override bool HasPanel => true;
    int Period => (int)Option(Photos.PeriodKey);

    public override DateTime Due(DateTime now) => Photos.NextTurn(shownAt, Period);

    public override void Tick(DateTime now)
    {
        if (Photos.Due(now, shownAt, Period)) Show(1);
    }

    public override bool Wheel(int steps)
    {
        Show(steps > 0 ? -1 : 1);
        return true;
    }

    public void Step(int direction) => Show(direction);

    public void Choose(string folder)
    {
        Spec.Text = folder;
        Save();
        deck = null;
        Show(1);
    }

    async void Show(int direction)
    {
        var gen = ++generation;
        shownAt = DateTime.Now;
        var folder = Folder;
        var tries = 0;
        do
        {
            if (deck is null || direction > 0 && deck.PassDone)
            {
                var files = await Task.Run(() => Photos.Files(folder));
                if (gen != generation) return;
                if (deck is null) deck = new PhotoDeck(files, Random.Shared);
                else deck.Refill(files);
            }
            var file = direction < 0 ? deck.Previous() : deck.Next();
            if (file is null) break;
            var image = await Task.Run(() => Photos.Load(file));
            if (gen != generation) return;
            if (image is null) continue;
            (Image, Current) = (image, file);
            Refresh();
            return;
        }
        while (++tries < deck.Count);
        deck = null;
        (Image, Current) = (null, null);
        Refresh();
    }

    void Refresh()
    {
        RefreshFace();
        Changed?.Invoke();
    }
}

public sealed partial class UsageWidget(string key, WidgetSpec spec, UsageMeter meter) : WidgetTile(key, spec)
{
    public const string UsageGlyph = "\uE81C";

    string shown = "";

    [ObservableProperty] string tip = "";

    protected override CompactFace Compact() => new(shown, Glyph: UsageGlyph, Tip: Tip);

    public override bool HasPanel => true;

    public override void Tick(DateTime now)
    {
        var day = DateOnly.FromDateTime(now);
        var total = meter.Data.Total(day);
        shown = AppUsage.Short(total);
        Tip = meter.Data.Top(day, 1) is [var top]
            ? Loc.F("usageTip", AppUsage.Long(total), UsageMeter.Friendly(top.App))
            : Loc.T("usageEmpty");
        RefreshFace();
    }
}

public sealed record PeripheralRow(Peripheral Device, bool Asleep, int LowAt)
{
    public string Name => Device.Name;
    public string Glyph => Peripherals.Glyph(Device.Kind);
    public double Level => Device.Percent / 100.0;
    public string Text => Device.Charging ? $"⚡{Device.Percent}%" : $"{Device.Percent}%";
    public bool Low => IsLow(Device, LowAt);

    public static bool IsLow(Peripheral device, int lowAt) => !device.Charging && device.Percent <= lowAt;

    public string Describe() =>
        $"{Name} · {Device.Percent}%" + (Device.Charging ? $" · {Loc.T("peripheralCharging")}" : "") + (Asleep ? $" · {Loc.T("peripheralAsleep")}" : "");
}

public sealed partial class PeripheralsWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    static readonly TimeSpan Every = TimeSpan.FromMinutes(5), Forget = TimeSpan.FromHours(6);
    static readonly HashSet<string> Warned = new(StringComparer.OrdinalIgnoreCase);

    protected override CompactFace Compact() => Rows.FirstOrDefault() is { } first
        ? new(first.Text, Glyph: first.Glyph, Ring: first.Level, Alert: first.Low, Tip: Tip, Dim: first.Asleep)
        : new("—", Glyph: Peripherals.Glyph(PeripheralKind.Other), Tip: Tip, Dim: true);

    readonly Dictionary<string, (Peripheral Device, DateTime Seen)> known = new(StringComparer.OrdinalIgnoreCase);
    int LowAt => (int)Option("low");
    Task? running;
    DateTime lastRead = DateTime.MinValue;

    public override DateTime Due(DateTime now) => running is null ? lastRead + Every : DateTime.MaxValue;

    [ObservableProperty] IReadOnlyList<PeripheralRow> rows = [];
    [ObservableProperty] IReadOnlyList<PeripheralRow> top = [];
    [ObservableProperty] bool empty = true;
    [ObservableProperty] string tip = Loc.T("peripheralsSearching");

    public override void Tick(DateTime now)
    {
        if (running is null && now - lastRead >= Every) running = Read(now);
    }

    public override void Click(DateTime now) => lastRead = DateTime.MinValue;

    async Task Read(DateTime now)
    {
        lastRead = now;
        try { Show(await Peripherals.ReadAsync(), now); }
        finally
        {
            running = null;
            Poke();
        }
    }

    public void Show(IReadOnlyList<Peripheral> found, DateTime now)
    {
        foreach (var device in found) known[device.Name] = (device, now);
        foreach (var name in known.Where(k => now - k.Value.Seen > Forget).Select(k => k.Key).ToList()) known.Remove(name);
        Rows = [.. known.Values.Select(k => new PeripheralRow(k.Device, k.Seen < now, LowAt)).OrderBy(r => r.Asleep).ThenBy(r => r.Device.Percent)];
        Top = [.. Rows.Take(3)];
        Empty = Rows.Count == 0;
        Tip = Empty ? Loc.T("peripheralsNone") : string.Join("\n", Rows.Select(r => r.Describe()));
        Warn(found);
    }

    void Warn(IEnumerable<Peripheral> found)
    {
        foreach (var device in found)
        {
            if (!PeripheralRow.IsLow(device, LowAt)) Warned.Remove(device.Name);
            else if (Warned.Add(device.Name)) Raise(Loc.F("peripheralLow", device.Name, device.Percent));
        }
    }
}

public sealed partial class ClaudeWidget : WidgetTile
{
    public ClaudeWidget(string key, WidgetSpec spec) : base(key, spec)
    {
        ClaudeUsage.Shared.Updated += Poke;
        ClaudeSessions.Shared.Changed += Poke;
        ClaudeSessions.Shared.Watch();
    }

    public override void Dispose()
    {
        ClaudeUsage.Shared.Updated -= Poke;
        ClaudeSessions.Shared.Changed -= Poke;
        base.Dispose();
    }

    static readonly TimeSpan Recent = TimeSpan.FromMinutes(2);
    static readonly HashSet<string> Told = [];

    [ObservableProperty] bool waiting;

    void Listen(DateTime now)
    {
        var open = ClaudeSessions.Read(ClaudeSessions.Dir, now.ToUniversalTime());
        Waiting = open.Any(s => s.State == ClaudeSessionState.Waiting);
        foreach (var session in open)
        {
            if (session.State == ClaudeSessionState.Working || now.ToUniversalTime() - session.At > Recent) continue;
            if (Told.Add($"{session.Id}:{session.State}:{session.At.Ticks}"))
                Raise(Loc.F(session.State == ClaudeSessionState.Waiting ? "claudeWaiting" : "claudeDone", session.Name));
        }
    }

    public override DateTime Due(DateTime now) => now.AddMinutes(1);

    static readonly System.Windows.Media.Brush SessionTint = Frozen("#E58A68"), WeekTint = Frozen("#F2C3A6"), HotTint = Frozen("#FFFFFF");

    static System.Windows.Media.Brush Frozen(string hex)
    {
        var brush = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }

    protected override CompactFace Compact() => new(ClaudeUsage.Shared.Last is null ? "—" : "", Ring: Session, InnerRing: Week, Alert: Hot || Waiting, Tip: Tip, Dim: Stale,
        Tint: Hot ? HotTint : SessionTint, InnerTint: Hot ? HotTint : WeekTint);

    static readonly HashSet<string> Alerted = [];
    static bool primed;

    IEnumerable<int> Thresholds => new[] { (int)Option("warn1"), (int)Option("warn2") }.Distinct().Order();

    public override bool HasPanel => true;

    [ObservableProperty] double session;
    [ObservableProperty] double week;
    [ObservableProperty] string sessionText = "—";
    [ObservableProperty] string weekText = "—";
    [ObservableProperty] bool hot;
    [ObservableProperty] bool hasMark;
    [ObservableProperty] System.Windows.GridLength markDone = new(0, System.Windows.GridUnitType.Star);
    [ObservableProperty] System.Windows.GridLength markRest = new(1, System.Windows.GridUnitType.Star);
    [ObservableProperty] bool stale = true;
    [ObservableProperty] string tip = "Claude";

    public override void Tick(DateTime now)
    {
        var usage = ClaudeUsage.Shared;
        usage.Tick(now);
        var limits = usage.Last;
        Session = (limits?.Session ?? 0) / 100;
        Week = (limits?.Week ?? 0) / 100;
        SessionText = limits?.Session is { } s ? $"{s:0}%" : "—";
        WeekText = limits?.Week is { } w ? $"{w:0}%" : "—";
        var mark = ClaudeUsage.DailyMark(limits?.WeekReset, now);
        HasMark = mark is not null;
        MarkDone = new System.Windows.GridLength(mark?.Percent ?? 0, System.Windows.GridUnitType.Star);
        MarkRest = new System.Windows.GridLength(100 - (mark?.Percent ?? 0), System.Windows.GridUnitType.Star);
        Hot = Math.Max(limits?.Session ?? 0, limits?.Week ?? 0) >= Option("hot");
        Stale = usage.Status != ClaudeStatus.Ok;
        Tip = limits is null
            ? $"Claude · {Loc.T(StatusKey(usage.Status))}"
            : $"Claude · {Loc.T("claudeSession")} {SessionText} · {Loc.T("claudeWeek")} {WeekText}";
        if (limits is not null && usage.Status == ClaudeStatus.Ok) Warn(limits);
        Listen(now);
        if (Waiting) Tip += $" · {Loc.T("claudeWaitingState")}";
    }

    public static IEnumerable<(string Name, int Threshold, string Key)> Crossings(ClaudeLimits limits, IEnumerable<int> thresholds)
    {
        foreach (var (name, used, reset) in new[] { ("claudeSession", limits.Session, limits.SessionReset), ("claudeWeek", limits.Week, limits.WeekReset) })
            foreach (var t in thresholds)
                if (used >= t) yield return (name, t, $"{name}:{t}:{Window(reset):O}");
    }

    static DateTime? Window(DateTime? reset) =>
        reset is { } r ? new DateTime((r.Ticks + TimeSpan.TicksPerMinute * 30) / TimeSpan.TicksPerHour * TimeSpan.TicksPerHour, r.Kind) : null;

    void Warn(ClaudeLimits limits)
    {
        foreach (var (name, threshold, key) in Crossings(limits, Thresholds))
            if (Alerted.Add(key) && primed) Raise(Loc.F("claudeAlert", Loc.T(name), threshold));
        primed = true;
    }

    static string StatusKey(ClaudeStatus status) => status switch
    {
        ClaudeStatus.NoLogin => "claudeNoLoginShort",
        ClaudeStatus.Expired => "claudeExpiredShort",
        ClaudeStatus.Offline => "claudeOfflineShort",
        ClaudeStatus.RateLimited => "claudeRateLimitedShort",
        ClaudeStatus.Failed => "claudeFailedShort",
        _ => "claudeLoadingShort"
    };
}

public sealed partial class MusicWidget : WidgetTile
{
    protected override CompactFace Compact() =>
        new("", HasCover ? "" : Title, Glyph: HasCover ? null : "\uE8D6", Image: Cover, Tip: Tip, Bar: Idle ? -1 : Progress);

    public MusicWidget(string key, WidgetSpec spec) : base(key, spec)
    {
        MediaSessions.Shared.Changed += Show;
        MediaSessions.Shared.Start();
        Show();
    }

    public override void Dispose()
    {
        MediaSessions.Shared.Changed -= Show;
        base.Dispose();
    }

    public override bool HasPanel => true;

    [ObservableProperty] string title = "";
    [ObservableProperty] string artist = "";
    [ObservableProperty] System.Windows.Media.ImageSource? cover;
    [ObservableProperty] System.Windows.Media.ImageSource? backdrop;
    [ObservableProperty] bool hasCover;
    [ObservableProperty] double progress = -1;
    [ObservableProperty] bool hasProgress;
    [ObservableProperty] bool playing;
    [ObservableProperty] bool idle = true;
    [ObservableProperty] string toggleGlyph = "\uE768";
    [ObservableProperty] string tip = "";

    const string LyricsKey = "lyrics";
    const string LyricsAllowedKey = "lyricsOk";

    public bool LyricsOn => Spec.Get(LyricsKey, 0) == 1;

    public bool LyricsAllowed => Spec.Get(LyricsAllowedKey, 0) == 1;

    public void SetLyrics(bool on)
    {
        Spec.Set(LyricsKey, on ? 1 : 0);
        Save();
    }

    public void AllowLyrics()
    {
        Spec.Set(LyricsAllowedKey, 1);
        Save();
    }

    public override DateTime Due(DateTime now) => Playing && HasProgress ? now.AddSeconds(1) : DateTime.MaxValue;

    void Show()
    {
        var media = MediaSessions.Shared.Current;
        Idle = media is null;
        Title = media?.Title ?? Loc.T("musicIdle");
        Artist = media?.Artist ?? "";
        if (!ReferenceEquals(Cover, media?.Cover)) Backdrop = Smear(media?.Cover);
        Cover = media?.Cover;
        HasCover = Cover is not null;
        Track(media);
        Playing = media?.Playing ?? false;
        ToggleGlyph = Playing ? "\uE769" : "\uE768";
        Tip = media is null ? Loc.T("musicIdle") : media.Artist.Length > 0 ? $"{media.Title} · {media.Artist}" : media.Title;
        Poke();
    }

    public override void Tick(DateTime now)
    {
        if (Idle) Title = Loc.T("musicIdle");
        Track(MediaSessions.Shared.Current);
    }

    void Track(MediaInfo? media)
    {
        var p = MediaSessions.Progress(media);
        Progress = p < 0 ? p : Math.Round(p * 200) / 200;
        HasProgress = Progress >= 0;
    }

    static readonly System.Windows.Media.Brush Plate = (System.Windows.Media.Brush)new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x2D, 0x2F, 0x3A)).GetAsFrozen();

    public static System.Windows.Media.ImageSource? Smear(System.Windows.Media.ImageSource? cover)
    {
        if (cover is null) return null;
        var visual = new System.Windows.Media.DrawingVisual();
        System.Windows.Media.RenderOptions.SetBitmapScalingMode(visual, System.Windows.Media.BitmapScalingMode.HighQuality);
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Plate, null, new System.Windows.Rect(0, 0, 8, 3));
            dc.DrawImage(cover, new System.Windows.Rect(-4, -6.5, 16, 16));
        }
        var small = new System.Windows.Media.Imaging.RenderTargetBitmap(8, 3, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        small.Render(visual);
        small.Freeze();
        return small;
    }
}

public sealed partial class WeatherWidget : WidgetTile
{
    protected override CompactFace Compact() => new(Temp, Symbol: Glyph, Tip: Tip, Dim: Stale);

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<WidgetSpec, Weather> Services = new();
    Weather? heard;

    public WeatherWidget(string key, WidgetSpec spec) : base(key, spec) => Listen();

    void Listen()
    {
        if (heard == Service) return;
        if (heard is not null) heard.Updated -= Poke;
        heard = Service;
        heard.Updated += Poke;
    }

    protected override void OnApply() => Listen();

    public override void Dispose()
    {
        if (heard is not null) heard.Updated -= Poke;
        heard = null;
    }

    public override DateTime Due(DateTime now) => Service.Due;

    public Weather Service => Services.GetValue(Spec, _ => new());
    public override bool HasPanel => true;

    [ObservableProperty] string temp = "—";
    [ObservableProperty] string glyph = "\u2601";
    [ObservableProperty] string condition = "";
    [ObservableProperty] string place = "";
    [ObservableProperty] bool day = true;
    [ObservableProperty] bool stale = true;
    [ObservableProperty] string tip = "";

    public override void Tick(DateTime now)
    {
        Service.Fahrenheit = Option("unit") switch { 1 => false, 2 => true, _ => Weather.RegionUsesFahrenheit };
        Service.Tick(now, Spec.Label);
        Show();
    }

    void Show()
    {
        if (Service.Last is not { } report)
        {
            Temp = "—";
            Glyph = "\u2601";
            Condition = Loc.T(StatusKey(Service.Status));
            Place = Service.Place ?? "";
            Day = true;
            Stale = true;
            Tip = Condition;
            return;
        }
        var (glyph, key) = Weather.Describe(report.Code, report.Day);
        Temp = Service.Show(report.Temp);
        Glyph = glyph;
        Condition = Loc.T(key);
        Place = report.Place;
        Day = report.Day;
        Stale = Service.Status != WeatherStatus.Ok;
        Tip = $"{report.Place} · {Condition} · {Temp}" + (Weather.RainNote(report) is { } rain ? $" · {rain}" : "");
    }

    public static string StatusKey(WeatherStatus status) => status switch
    {
        WeatherStatus.NoPlace => "weatherNoPlace",
        WeatherStatus.NotFound => "weatherNotFound",
        WeatherStatus.Offline => "weatherOffline",
        WeatherStatus.Limited => "weatherLimited",
        _ => "weatherLoading"
    };
}

public sealed partial class MicWidget : WidgetTile
{
    protected override CompactFace Compact() => new("", Glyph: Glyph, Alert: Muted, Tip: Tip);

    public MicWidget(string key, WidgetSpec spec) : base(key, spec)
    {
        Audio.Watch();
        Audio.Changed += Poke;
    }

    public override void Dispose()
    {
        Audio.Changed -= Poke;
        base.Dispose();
    }

    public override DateTime Due(DateTime now) => DateTime.MaxValue;


    [ObservableProperty] string glyph = "";
    [ObservableProperty] bool muted;
    [ObservableProperty] bool present;
    [ObservableProperty] string tip = "";

    public override void Tick(DateTime now) => Refresh();

    public void Refresh()
    {
        var mic = Audio.ReadMic();
        Present = mic is not null;
        Muted = mic?.Muted ?? false;
        Glyph = Audio.MicGlyph(mic);
        Tip = mic is null ? Loc.T("noMic") : $"{mic.Device ?? Loc.T("microphone")} · {Loc.T(mic.Muted ? "micMuted" : "micOn")}";
    }

    public override void Click(DateTime now)
    {
        Audio.ToggleMic();
        Refresh();
    }
}

public sealed partial class NetworkWidget(string key, WidgetSpec spec, SharedReading<(double Down, double Up)>? source = null) : WidgetTile(key, spec)
{
    protected override CompactFace Compact() => new(Down, $"\u2191 {Up}", Tip: $"\u2193 {Down} \u00B7 \u2191 {Up}");

    static readonly SharedReading<(double Down, double Up)> Machine = new(new NetworkMeter().Sample);
    readonly SharedReading<(double Down, double Up)> source = source ?? Machine;
    DateTime last;

    public override DateTime Due(DateTime now) => now.AddSeconds(1);

    [ObservableProperty] string down = "—";
    [ObservableProperty] string up = "—";

    public override void Tick(DateTime now)
    {
        if (now - last < Second) return;
        last = now;
        var (d, u) = source.Read(now);
        Down = NetworkMeter.Rate(d);
        Up = NetworkMeter.Rate(u);
    }
}

public sealed partial class NoteWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    protected override CompactFace Compact() => new("", Paper: Text, Tip: Text);

    public override bool HasPanel => true;

    [ObservableProperty] string text = "";
    [ObservableProperty] bool empty = true;

    public string Note
    {
        get => Spec.Text ?? "";
        set
        {
            var clean = value.Trim();
            if (clean == Note) return;
            Spec.Text = clean.Length == 0 ? null : clean;
            Save();
            Tick(DateTime.Now);
            Poke();
        }
    }

    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    public override void Tick(DateTime now)
    {
        Empty = string.IsNullOrWhiteSpace(Spec.Text);
        Text = Empty ? Loc.T("noteEmpty") : Spec.Text!;
    }
}

public sealed record TodoItem(string Text, bool Done);

public sealed partial class TodoWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    const string DoneMark = "[x] ", OpenMark = "[ ] ";

    protected override CompactFace Compact()
    {
        var items = Items;
        var value = Left > 0 ? Left.ToString(CultureInfo.InvariantCulture) : items.Count > 0 ? "\u2713" : "+";
        return new(value, Loc.T("todoShort"), Ring: items.Count > 0 ? Progress : -1, Tip: Tip);
    }

    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    [ObservableProperty] int left;
    [ObservableProperty] string count = "";
    [ObservableProperty] string next = "";
    [ObservableProperty] double progress;
    [ObservableProperty] string tip = "";

    public IReadOnlyList<TodoItem> Items => Parse(Spec.Text);

    public string Draft { get; set; } = "";

    public static List<TodoItem> Parse(string? text) =>
        (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.StartsWith(DoneMark.Trim(), StringComparison.OrdinalIgnoreCase) ? new TodoItem(line[3..].Trim(), true)
                : new TodoItem(line.StartsWith(OpenMark.Trim()) ? line[3..].Trim() : line, false))
            .Where(i => i.Text.Length > 0)
            .ToList();

    public static string? Format(IEnumerable<TodoItem> items)
    {
        var text = string.Join('\n', items.Select(i => (i.Done ? DoneMark : OpenMark) + i.Text.ReplaceLineEndings(" ").Trim()));
        return text.Length == 0 ? null : text;
    }

    public void Set(IEnumerable<TodoItem> items)
    {
        Spec.Text = Format(items);
        Save();
        Tick(DateTime.Now);
        RefreshFace();
    }

    public override void Tick(DateTime now)
    {
        var items = Items;
        Left = items.Count(i => !i.Done);
        Next = items.FirstOrDefault(i => !i.Done)?.Text ?? "";
        Progress = items.Count == 0 ? 0 : (double)(items.Count - Left) / items.Count;
        Count = items.Count == 0 ? Loc.T("todoEmpty") : Left == 0 ? Loc.T("todoAllDone") : Loc.F(Left == 1 ? "todoLeftOne" : "todoLeft", Left);
        Tip = Next.Length > 0 ? $"{Count} · {Next}" : Count;
    }
}

public sealed partial class WaterWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    const int MaxCups = 99;

    protected override CompactFace Compact() => new(Text, Label, Ring: Value, Tip: Tip);

    public override bool CanReset => Parse(Spec.Text, DateTime.Now) > 0;
    public override DateTime Due(DateTime now) => now.Date.AddDays(1);

    [ObservableProperty] string text = "0";
    [ObservableProperty] string label = "";
    [ObservableProperty] double value;
    [ObservableProperty] string tip = "";

    int Goal => (int)Option("goal");

    public static int Parse(string? text, DateTime today)
    {
        var parts = (text ?? "").Split('|');
        return parts.Length == 2 && parts[0] == Day(today) && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var cups) ? Math.Min(cups, MaxCups) : 0;
    }

    public static string Format(int cups, DateTime today) => $"{Day(today)}|{cups}";

    static string Day(DateTime today) => today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public override void Click(DateTime now) => Add(1, now);

    public override bool Wheel(int steps)
    {
        Add(steps, DateTime.Now);
        return true;
    }

    public override void Reset() => Add(-MaxCups, DateTime.Now);

    void Add(int steps, DateTime now)
    {
        var before = Parse(Spec.Text, now);
        var after = Math.Clamp(before + steps, 0, MaxCups);
        if (after == before) return;
        Spec.Text = Format(after, now);
        Save();
        Tick(now);
        RefreshFace();
        if (before < Goal && after >= Goal) Raise(Loc.F("waterGoal", Goal));
    }

    public override void Tick(DateTime now)
    {
        var cups = Parse(Spec.Text, now);
        Text = cups.ToString(CultureInfo.InvariantCulture);
        Label = Loc.F("waterOf", Goal);
        Value = Math.Min(1, (double)cups / Goal);
        Tip = Loc.F("waterTip", cups, Goal);
    }
}

public sealed partial class KeepAwakeWidget : WidgetTile
{
    public const string CupGlyph = "\uEC32";
    readonly KeepAwake keep;

    public KeepAwakeWidget(string key, WidgetSpec spec, KeepAwake keep) : base(key, spec)
    {
        this.keep = keep;
        keep.Changed += Poke;
    }

    public override void Dispose()
    {
        keep.Changed -= Poke;
        base.Dispose();
    }

    protected override CompactFace Compact() => new(Remaining, Glyph: CupGlyph, Dim: !keep.On, Tip: Tip);

    [ObservableProperty] string remaining = "";
    [ObservableProperty] string tip = "";

    public override bool KeepsTime => keep.Until is not null;
    public override DateTime Due(DateTime now) =>
        keep.Until?.ToLocalTime() is { } end ? (end < NextMinute(now) ? end : NextMinute(now)) : DateTime.MaxValue;

    public override void Click(DateTime now)
    {
        keep.Toggle();
        Tick(now);
        RefreshFace();
    }

    public override bool Wheel(int steps)
    {
        if (!keep.On) return false;
        keep.Wheel(steps, DateTime.Now);
        Tick(DateTime.Now);
        RefreshFace();
        return true;
    }

    public override void Tick(DateTime now)
    {
        if (keep.Expire(now)) Raise(Loc.T("awakeEnded"));
        Remaining = keep.Until is { } end ? Left(end - now.ToUniversalTime()) : "";
        Tip = !keep.On ? Loc.T("awakeHint")
            : keep.Until is { } until ? Loc.F("awakeUntil", until.ToLocalTime().ToString("HH:mm", Loc.Instance.Culture))
            : Loc.T("awakeForever");
    }

    static string Left(TimeSpan left)
    {
        var minutes = (int)Math.Ceiling(left.TotalMinutes);
        return minutes >= 60 ? $"{minutes / 60}h{minutes % 60:00}" : $"{minutes}m";
    }
}

public sealed partial class PowerWidget : WidgetTile
{
    public const string PowerGlyph = "\uE7E8";
    readonly Power power;

    public PowerWidget(string key, WidgetSpec spec, Power power) : base(key, spec)
    {
        this.power = power;
        power.Changed += Poke;
    }

    public override void Dispose()
    {
        power.Changed -= Poke;
        base.Dispose();
    }

    public override bool HasPanel => true;
    protected override CompactFace Compact() => new(Remaining, Glyph: PowerGlyph, Tip: Tip);

    [ObservableProperty] string remaining = "";
    [ObservableProperty] string tip = "";

    public PowerAction? Pending => power.Pending(power.Now);

    public TimeSpan ConfirmLeft => power.ConfirmLeft(power.Now);

    public DateTime? ShutdownAt => power.Left(power.Now) is { } left ? DateTime.Now + left : null;

    public PowerAction? ScheduledAction => power.ScheduledAction;

    public TimeSpan? Left => power.Left(power.Now);

    public bool Postponed => power.Postponed;

    public event Action? CountChanged
    {
        add => power.Changed += value;
        remove => power.Changed -= value;
    }

    public static string ActionKey(PowerAction action) => action switch
    {
        PowerAction.Lock => "powerLock",
        PowerAction.Suspend => "powerSuspend",
        PowerAction.SignOut => "powerSignOut",
        PowerAction.Restart => "powerRestart",
        _ => "powerShutdown"
    };

    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    public override void Tick(DateTime now)
    {
        Remaining = power.Left(power.Now) is { } left ? $"{(int)Math.Ceiling(left.TotalMinutes)}m" : "";
        Tip = ShutdownAt is { } at && ScheduledAction is { } action
            ? Loc.F("powerAt", Loc.T(ActionKey(action)), at.ToString("HH:mm", Loc.Instance.Culture))
            : Loc.T("powerHint");
    }

    public void Press(PowerAction action) => power.Press(action, power.Now);

    public void Schedule(PowerAction action, int minutes) => power.Schedule(action, minutes, power.Now);

    public void Extend() => power.Extend(power.Now);

    public void Cancel() => power.Cancel();
}

public sealed partial class ColorPickWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const string EyedropperGlyph = "\uEF3C";
    const int Keep = 8;

    protected override CompactFace Compact() => new(Code, Glyph: HasColor ? null : EyedropperGlyph, Tip: Tip);

    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    [ObservableProperty] string code = "";
    [ObservableProperty] System.Windows.Media.Brush? swatch;
    [ObservableProperty] bool hasColor;
    [ObservableProperty] string tip = "";

    public static string Hex(int r, int g, int b) => $"#{r:X2}{g:X2}{b:X2}";

    static bool IsHex(string text) => Regex.IsMatch(text, "^#[0-9A-Fa-f]{6}$");

    public static List<string> Parse(string? text) =>
        (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(IsHex).Select(c => c.ToUpperInvariant()).Distinct().Take(Keep).ToList();

    public IReadOnlyList<string> Recent => Parse(Spec.Text);

    public static string Add(string? text, string hex)
    {
        var colors = Parse(text);
        if (IsHex(hex))
        {
            colors.Remove(hex.ToUpperInvariant());
            colors.Insert(0, hex.ToUpperInvariant());
        }
        return string.Join(' ', colors.Take(Keep));
    }

    public void Pick(string hex)
    {
        Spec.Text = Add(Spec.Text, hex);
        Save();
        Tick(DateTime.Now);
        RefreshFace();
        try
        {
            System.Windows.Clipboard.SetDataObject(hex, true);
            Confirm(Loc.F("colorCopied", hex));
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            Confirm(Loc.T("colorCopyBusy"));
        }
    }

    public override void Tick(DateTime now)
    {
        var colors = Parse(Spec.Text);
        HasColor = colors.Count > 0;
        Code = HasColor ? colors[0] : "";
        Swatch = HasColor ? new System.Windows.Media.SolidColorBrush(WidgetLooks.Hex(colors[0])) : null;
        Tip = HasColor ? Loc.F("colorPickRecent", string.Join(" ", colors)) : Loc.T("colorPickHint");
    }
}

public sealed partial class TextGrabWidget(string key, WidgetSpec spec, TextGrabHistory history, Func<System.Drawing.Bitmap, Task<ScreenRead>> read, Func<string, bool> copy) : WidgetTile(key, spec)
{
    public const string ScanGlyph = "\uE8FE";
    static int latest;

    protected override CompactFace Compact() => new("", Glyph: ScanGlyph, Tip: Tip);

    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    [ObservableProperty] string tip = "";

    public IReadOnlyList<string> Recent => history.Items;

    public void Clear() => history.Clear();

    public async Task Capture(System.Drawing.Bitmap area)
    {
        var ticket = ++latest;
        ScreenRead result;
        try { result = await read(area); }
        catch (Exception e)
        {
            App.Log(e);
            if (ticket == latest) Fail();
            return;
        }
        finally { area.Dispose(); }

        if (result.Text.Length > 0) history.Add(result.Text);
        if (ticket != latest) return;
        if (!result.HasLanguage) Confirm(Loc.T("textGrabNoLanguage"));
        else if (result.Text.Length == 0) Confirm(Loc.T("textGrabNone"));
        else CopyText(result.Text);
    }

    public void Fail() => Confirm(Loc.T("textGrabFailed"));

    public void CopyText(string text) =>
        Confirm(copy(text) ? Loc.F("textGrabCopied", TextGrab.Preview(text)) : Loc.T("colorCopyBusy"));

    public override void Tick(DateTime now) => Tip = Loc.T("textGrabHint");
}

public sealed record SnippetItem(string Name = "", string Text = "");

public sealed partial class SnippetsWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const int MaxItems = 30, MaxText = 4000;
    public const string CopyGlyph = "\uE8C8";
    static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    protected override CompactFace Compact() => new("", Glyph: CopyGlyph, Tip: Tip);

    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    [ObservableProperty] string tip = "";

    public (SnippetItem? Original, SnippetItem Item)? Draft { get; set; }

    public IReadOnlyList<SnippetItem> Items => Parse(Spec.Text);

    public static List<SnippetItem> Parse(string? text)
    {
        try
        {
            return (JsonSerializer.Deserialize<List<SnippetItem>>(text ?? "[]", Json) ?? [])
                .Where(i => i?.Text is { Length: > 0 and <= MaxText })
                .Take(MaxItems).Select(i => i with { Name = i.Name ?? "" }).ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static string? Format(IEnumerable<SnippetItem> items)
    {
        var list = items.ToList();
        return list.Count == 0 ? null : JsonSerializer.Serialize(list, Json);
    }

    public static bool Fits(IEnumerable<SnippetItem> items)
    {
        var list = items.ToList();
        return list.Count <= MaxItems && list.All(i => i.Text.Length <= MaxText);
    }

    public static string Label(SnippetItem item) =>
        item.Name.Trim() is { Length: > 0 } name ? name : item.Text.Trim().Split('\n')[0].Trim();

    public bool Set(IEnumerable<SnippetItem> items)
    {
        var list = items.ToList();
        if (!Fits(list)) return false;
        Spec.Text = Format(list);
        Save();
        Tick(DateTime.Now);
        RefreshFace();
        return true;
    }

    public void Copy(SnippetItem item)
    {
        try
        {
            System.Windows.Clipboard.SetDataObject(item.Text, true);
            Confirm(Loc.T("snippetCopied"));
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            Confirm(Loc.T("colorCopyBusy"));
        }
    }

    public override void Tick(DateTime now) => Tip = Loc.T("snippetsHint");
}

public sealed partial class ClipboardWidget(string key, WidgetSpec spec, ClipHistory history) : WidgetTile(key, spec)
{
    public const int MaxPins = 10;
    public const string ClipGlyph = "\uE77F";

    protected override CompactFace Compact() => new("", Glyph: ClipGlyph, Tip: Tip);

    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    [ObservableProperty] string tip = "";

    public IReadOnlyList<string> Pins => SnippetsWidget.Parse(Spec.Text).Select(i => i.Text).Take(MaxPins).ToList();

    public IReadOnlyList<string> Recent
    {
        get
        {
            var pins = Pins;
            return history.Items.Where(t => !pins.Contains(t)).ToList();
        }
    }

    public static string Label(string text) => SnippetsWidget.Label(new SnippetItem("", text));

    public static bool Fits(IEnumerable<string> pins)
    {
        var list = pins.Select(t => new SnippetItem("", t)).ToList();
        return list.Count <= MaxPins && SnippetsWidget.Fits(list);
    }

    public bool SetPinned(string text, bool pinned)
    {
        var pins = Pins.Where(p => p != text).ToList();
        if (pinned) pins.Add(text);
        if (!Fits(pins)) return false;
        Spec.Text = SnippetsWidget.Format(pins.Select(t => new SnippetItem("", t)));
        Save();
        return true;
    }

    public void Forget(string text)
    {
        SetPinned(text, false);
        if (history.Items.ToList().IndexOf(text) is var at and >= 0) history.Remove(at);
    }

    public void Clear() => history.Clear();

    public void Copy(string text)
    {
        try
        {
            System.Windows.Clipboard.SetDataObject(text, true);
            Confirm(Loc.T("snippetCopied"));
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            Confirm(Loc.T("colorCopyBusy"));
        }
    }

    public override void Tick(DateTime now) => Tip = Loc.T("clipHint");
}

public sealed partial class UnitsWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const string UnitsGlyph = "\uE8CB";

    protected override CompactFace Compact() => new("", Glyph: UnitsGlyph, Tip: Tip);

    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    [ObservableProperty] string tip = "";

    public (Quantity Kind, string From, string To) Pair => Units.Read(Spec.Text);

    public void Set(Quantity kind, string from, string to)
    {
        Spec.Text = $"{kind.Id} {from} {to}";
        Save();
    }

    public void Copy(string text)
    {
        try
        {
            System.Windows.Clipboard.SetDataObject(text, true);
            Confirm(Loc.F("unitsCopied", text));
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            Confirm(Loc.T("colorCopyBusy"));
        }
    }

    public override void Tick(DateTime now) => Tip = Loc.T("unitsHint");
}

public sealed partial class CalcWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const string CalcGlyph = "\uE8EF";
    const int Capacity = 5;

    readonly List<string> recent = [];

    protected override CompactFace Compact() => new("", Glyph: CalcGlyph, Tip: Tip);

    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    [ObservableProperty] string tip = "";

    public IReadOnlyList<string> Recent => recent;

    public void Remember(string expression)
    {
        recent.Remove(expression);
        recent.Insert(0, expression);
        if (recent.Count > Capacity) recent.RemoveAt(Capacity);
    }

    public void Copy(string text)
    {
        try
        {
            System.Windows.Clipboard.SetDataObject(text, true);
            Confirm(Loc.F("calcCopied", text));
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            Confirm(Loc.T("colorCopyBusy"));
        }
    }

    public override void Tick(DateTime now) => Tip = Loc.T("calcHint");
}

public sealed partial class PasswordWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const string PasswordGlyph = "\uE72E";

    protected override CompactFace Compact() => new("", Glyph: PasswordGlyph, Tip: Tip);

    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    [ObservableProperty] string tip = "";

    public PasswordOptions Options => Passwords.Read(Spec.Text);

    public void Set(PasswordOptions options)
    {
        Spec.Text = Passwords.Format(options);
        Save();
    }

    public void Copy(string text)
    {
        try
        {
            System.Windows.Clipboard.SetDataObject(Passwords.Package(text), true);
            Confirm(Loc.T("passwordCopied"));
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            Confirm(Loc.T("colorCopyBusy"));
        }
    }

    public override void Tick(DateTime now) => Tip = Loc.T("passwordHint");
}

public sealed partial class QrWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const string QrGlyph = "\uED14";

    protected override CompactFace Compact() => new("", Glyph: QrGlyph, Tip: Tip);

    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    [ObservableProperty] string tip = "";

    public void Copy(bool[,] modules)
    {
        try
        {
            var span = QrCode.Span(modules);
            System.Windows.Clipboard.SetImage(QrCode.Render(modules, (512 + span - 1) / span));
            Confirm(Loc.T("qrCopied"));
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            Confirm(Loc.T("colorCopyBusy"));
        }
    }

    public override void Tick(DateTime now) => Tip = Loc.T("qrHint");
}

public sealed partial class ReminderWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const string BellGlyph = "\uEA8F";

    protected override CompactFace Compact() => new("", Glyph: BellGlyph, Tip: Tip);

    public override bool HasPanel => true;
    public override bool KeepsTime => Items.Count > 0;
    public override DateTime Due(DateTime now) => Reminders.Due(Items);

    [ObservableProperty] string next = "";
    [ObservableProperty] string tip = "";

    public IReadOnlyList<Reminder> Items => Reminders.Parse(Spec.Text);

    public void Set(IEnumerable<Reminder> items)
    {
        Spec.Text = Reminders.Format(items);
        Save();
        Tick(DateTime.Now);
        RefreshFace();
    }

    public override void Tick(DateTime now)
    {
        var (kept, fired) = Reminders.Fire(Items, now);
        if (fired.Count > 0)
        {
            Spec.Text = Reminders.Format(kept);
            Save();
        }
        if (fired.Count > 0) Raise(string.Join('\n', fired));
        var first = kept.MinBy(r => r.At);
        Next = first is null ? "" : first.At.ToString("HH:mm", CultureInfo.InvariantCulture);
        Tip = first is null ? Loc.T("remindersHint") : $"{Next} · {first.Text}";
    }
}

public sealed partial class HabitWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const string HabitGlyph = "\uE787";

    DateOnly day;

    [ObservableProperty] string tip = "";

    public event Action? Changed;

    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => now.Date.AddDays(1);

    public List<Habit> Read(DateOnly today) => Habits.Parse(Spec.Text, today);

    protected override CompactFace Compact()
    {
        var items = Read(day);
        if (items.Count == 0) return new("", Glyph: HabitGlyph, Tip: Tip);
        var done = items.Count(h => h.Done.Contains(day));
        return new($"{done}/{items.Count}", Ring: done / (double)items.Count, Tip: Tip);
    }

    public void Set(IEnumerable<Habit> items)
    {
        Spec.Text = Habits.Format(items);
        Save();
        Tick(DateTime.Now);
    }

    public override void Tick(DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var turned = today != day;
        day = today;
        var items = Read(today);
        var missing = Habits.Missing(items, today).ToList();
        Tip = items.Count == 0 ? Loc.T("habitsHint")
            : missing.Count == 0 ? Loc.T("habitsAllDone")
            : Loc.F("habitsMissing", Hint(missing));
        RefreshFace();
        if (turned) Changed?.Invoke();
    }

    static string Hint(IReadOnlyList<string> missing)
    {
        var names = string.Join(", ", missing.Take(3));
        return missing.Count > 3 ? $"{names} {Loc.F("habitsMore", missing.Count - 3)}" : names;
    }
}

public sealed partial class DrawWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const string DrawGlyph = "\uE8B1";
    const int Keep = 5;

    readonly List<string> recent = [];
    readonly HashSet<string> drawn = [];

    [ObservableProperty] string tip = "";

    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    public string Mode => Draws.Mode(Spec.Mode);
    public int Sides => Draws.Sides(Spec.Get("sides", Draws.DefaultSides));
    public string Entries => Spec.Text ?? "";
    public IReadOnlyList<string> Options => Draws.Options(Spec.Text);
    public IReadOnlyList<string> Recent => recent;
    public bool Unique { get; set; }
    public bool AllDrawn => Mode == Draws.List && Unique && Options.Count >= Draws.MinOptions && Options.All(drawn.Contains);

    protected override CompactFace Compact() => new(recent.FirstOrDefault() ?? "", Glyph: DrawGlyph, Tip: Tip);

    public void SetMode(string mode)
    {
        Spec.Mode = mode;
        Save();
    }

    public void SetSides(int sides)
    {
        Spec.Set("sides", sides);
        Save();
    }

    public void SetOptions(string text)
    {
        Spec.Text = text.Length == 0 ? null : text;
        Save();
    }

    public void Restart() => drawn.Clear();

    public string? Roll()
    {
        var result = Mode switch
        {
            Draws.Coin => Draws.Heads(RandomNumberGenerator.GetInt32) ? Loc.T("drawHeads") : Loc.T("drawTails"),
            Draws.Die => Draws.Roll(Sides, RandomNumberGenerator.GetInt32).ToString(CultureInfo.InvariantCulture),
            _ => Draws.Pick(Options, drawn, Unique, RandomNumberGenerator.GetInt32)
        };
        if (result is null) return null;
        recent.Insert(0, result);
        if (recent.Count > Keep) recent.RemoveAt(Keep);
        Show();
        return result;
    }

    public override void Tick(DateTime now) => Show();

    void Show()
    {
        Tip = recent.Count == 0 ? Loc.T("drawHint") : Loc.F("drawLast", recent[0]);
        RefreshFace();
    }
}

public sealed partial class CounterWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const string CounterGlyph = "\uE710";

    [ObservableProperty] string tip = "";

    public event Action? Changed;

    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => now.Date.AddDays(1);

    static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public IReadOnlyList<CounterItem> Items => Counters.Parse(Spec.Text);

    protected override CompactFace Compact()
    {
        var items = Items;
        return items.Count == 0
            ? new("", Glyph: CounterGlyph, Tip: Tip)
            : new(Counters.Shown(items[0].Value), Counters.Short(items[0].Name), Tip: Tip);
    }

    public void Add() => Edit(items =>
    {
        if (items.Count < Counters.MaxCounters) items.Add(Counters.Create(Loc.F("counterName", items.Count + 1), Today));
    });

    public void Remove(int index) => Edit(items =>
    {
        if (index < items.Count) items.RemoveAt(index);
    });

    public void MoveUp(int index) => Edit(items =>
    {
        if (index > 0 && index < items.Count) (items[index - 1], items[index]) = (items[index], items[index - 1]);
    });

    public void Rename(int index, string name) => Change(index, item => item with { Name = Counters.Clean(name) });

    public void SetStep(int index, int step) => Change(index, item => item with { Step = Counters.ClampStep(step) });

    public void Nudge(int index, int direction) => Change(index, item => Counters.Shift(item, direction * item.Step));

    public void Zero(int index) => Change(index, item => item with { Value = 0 });

    public void SetDaily(int index, bool on) => Change(index, item => Counters.SetDaily(item, on, Today));

    public void Restore(IReadOnlyList<CounterItem> items) => Store(items);

    void Change(int index, Func<CounterItem, CounterItem> change) => Edit(items =>
    {
        if (index < items.Count) items[index] = change(items[index]);
    });

    void Edit(Action<List<CounterItem>> edit)
    {
        var items = Items.ToList();
        edit(items);
        Store(items);
    }

    void Store(IEnumerable<CounterItem> items)
    {
        Spec.Text = Counters.Format(items);
        Save();
        Show();
    }

    public override void Tick(DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var items = Items;
        var turned = items.Select(item => Counters.Turn(item, today)).ToList();
        var changed = !turned.SequenceEqual(items);
        if (changed)
        {
            Spec.Text = Counters.Format(turned);
            Save();
        }
        Show();
        if (changed) Changed?.Invoke();
    }

    void Show()
    {
        var items = Items;
        Tip = items.Count == 0
            ? Loc.T("counterHint")
            : string.Join(", ", items.Select(item => $"{item.Name}: {Counters.Shown(item.Value)}"));
        RefreshFace();
    }
}

public sealed partial class ScoreWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const string ScoreGlyph = "\uE734";

    [ObservableProperty] string tip = "";

    IReadOnlyList<ScoreItem>? before, after;

    public override bool HasPanel => true;

    static string Label(int number) => Loc.F("scoreName", number);

    public IReadOnlyList<ScoreItem> Items => Scores.Parse(Spec.Text, Label);
    public int Step => Scores.Stepped((int)Spec.Get("step", Scores.Steps[0]));
    public bool CanUndo => before is not null;

    protected override CompactFace Compact()
    {
        var (first, second) = Scores.Best(Items);
        return new(Scores.Shown(first), Scores.Shown(second), Tip: Tip);
    }

    public void Add() => Change(items => Scores.Add(items, Label));

    public void Remove(int index) => Change(items => Scores.Remove(items, index));

    public void Rename(int index, string name)
    {
        var current = Items;
        var next = Scores.Rename(current, index, name, Label);
        if (next.SequenceEqual(current)) return;
        before = before?.Count == next.Count ? before.Select((p, i) => p with { Name = next[i].Name }).ToList() : null;
        after = after?.Count == next.Count ? after.Select((p, i) => p with { Name = next[i].Name }).ToList() : null;
        Store(next);
    }

    public void Nudge(int index, int direction) => Change(items => Scores.Shift(items, index, direction * Step));

    public void Zero() => Change(Scores.Zero);

    public void SetStep(int step)
    {
        Spec.Set("step", Scores.Stepped(step));
        Save();
    }

    public void Undo()
    {
        if (before is not { } previous || after is not { } applied) return;
        var current = Items;
        before = after = null;
        if (current.SequenceEqual(applied)) Store(previous);
        else if (current.Count == applied.Count && previous.Count == applied.Count)
            Store(current.Select((p, i) => p.Points == applied[i].Points ? p with { Points = previous[i].Points } : p).ToList());
    }

    void Change(Func<IReadOnlyList<ScoreItem>, List<ScoreItem>> edit)
    {
        var current = Items;
        var next = edit(current);
        if (next.SequenceEqual(current)) return;
        before = current;
        after = next;
        Store(next);
    }

    void Store(IEnumerable<ScoreItem> items)
    {
        Spec.Text = Scores.Format(items);
        Save();
        Show();
    }

    public override void Tick(DateTime now) => Show();

    void Show()
    {
        Tip = string.Join(", ", Items.Select(item => $"{item.Name}: {Scores.Shown(item.Points)}"));
        RefreshFace();
    }
}

public sealed partial class ServersWidget : WidgetTile
{
    public const string ServersGlyph = "\uE774";
    static readonly TimeSpan Watched = TimeSpan.FromSeconds(5), Idle = TimeSpan.FromSeconds(30), Remember = TimeSpan.FromMinutes(5);

    readonly ServerActions actions;
    readonly ServerScan scan;
    bool showAll;
    (Server Server, DateTime At)? stopped;

    public event Action? Changed;

    [ObservableProperty] string tip = "";

    public ServersWidget(string key, WidgetSpec spec, ServerActions actions, ServerScan scan) : base(key, spec)
    {
        this.actions = actions;
        this.scan = scan;
        Tip = Describe();
        scan.Updated += Refresh;
    }

    public override void Dispose() => scan.Updated -= Refresh;

    public bool Watching { get; set; }

    public bool ShowAll
    {
        get => showAll;
        set
        {
            showAll = value;
            Show();
        }
    }

    public IReadOnlyList<Server> Shown => LocalServers.Shown(scan.Found, showAll);

    TimeSpan Every => Watching ? Watched : Idle;

    public override bool HasPanel => true;

    protected override CompactFace Compact() => new(Shown.Count.ToString(CultureInfo.InvariantCulture), Glyph: ServersGlyph, Tip: Tip);

    public override DateTime Due(DateTime now) => scan.Busy ? now.AddSeconds(1) : scan.At + Every;

    public override void Tick(DateTime now)
    {
        if (!scan.Busy && now - scan.At >= Every) _ = scan.Run(now);
    }

    public void Reread() => _ = scan.Run(DateTime.Now);

    public bool CanStop(Server server) => LocalServers.CanStop(server, Environment.ProcessId);

    public void Open(Server server)
    {
        try { actions.Open(LocalServers.Address(server.Port)); }
        catch (System.ComponentModel.Win32Exception) { Raise(Loc.T("serversOpenFailed")); }
    }

    public void Copy(Server server)
    {
        Confirm(Loc.T(actions.Copy(LocalServers.Address(server.Port)) ? "serversCopied" : "colorCopyBusy"));
    }

    public async Task Stop(Server target)
    {
        var found = await actions.Read();
        var now = DateTime.Now;
        switch (LocalServers.Stop(target, found, actions.Kill, Environment.ProcessId))
        {
            case StopResult.Stopped:
                stopped = (target, now);
                Raise(Loc.F("serversStopped", target.Name));
                Reread();
                return;
            case StopResult.Changed:
                Raise(Loc.T("serversChanged"));
                break;
            case StopResult.Refused:
                Raise(Loc.T("serversRefused"));
                break;
            default:
                Raise(Loc.F("serversFailed", target.Name));
                break;
        }
        scan.Store(found, now);
    }

    void Refresh()
    {
        Show();
        Poke();
    }

    string Describe() => Shown is { Count: > 0 } shown ? string.Join("\n", shown.Select(s => $"{s.Port} · {s.Name}")) : Loc.T("serversNone");

    void Show()
    {
        Tip = Describe();
        if (stopped is { } gone)
        {
            if (scan.At - gone.At > Remember) stopped = null;
            else if (scan.Found.Any(s => s.Port == gone.Server.Port && s.Name == gone.Server.Name
                && (s.Pid != gone.Server.Pid || s.Started != gone.Server.Started)))
            {
                stopped = null;
                Raise(Loc.F("serversRestarted", gone.Server.Name));
            }
        }
        RefreshFace();
        Changed?.Invoke();
    }
}

public sealed partial class UptimeWidget(string key, WidgetSpec spec, Func<string, UptimeMonitor> monitors) : WidgetTile(key, spec)
{
    UptimeMonitor? watched;

    [ObservableProperty] string pair = "";
    [ObservableProperty] string value = "—";
    [ObservableProperty] string change = "";
    [ObservableProperty] string tip = "";
    [ObservableProperty] bool stale = true;

    public event Action? Changed;

    public override bool HasPanel => true;
    public UptimeMonitor? Monitor => Uptime.Address(Spec.Text) is { } address ? monitors(address) : null;
    public string Detail { get; private set; } = "";

    public override DateTime Due(DateTime now) => Monitor?.Due ?? DateTime.MaxValue;

    protected override CompactFace Compact() => new(Value, Pair, Tip: Tip, Dim: Stale);

    public override void Tick(DateTime now)
    {
        var monitor = Watch();
        monitor?.Tick(now);
        if (monitor?.Latest is { } latest && Option("alert") > 0 && monitor.Claim(latest))
            Raise(Loc.F(latest.Fell ? "uptimeFell" : "uptimeBack", Uptime.Name(Spec.Label, monitor.Address)));
        Show();
    }

    public void SetAddress(string address, string? label)
    {
        Spec.Text = address;
        Spec.Label = Counters.Clean(label) is { Length: > 0 } name ? name : null;
        Save();
        Watch();
        Poke();
    }

    protected override void OnApply() => Watch();

    public override void Dispose()
    {
        if (watched is not null) watched.Updated -= Poke;
        watched = null;
    }

    UptimeMonitor? Watch()
    {
        var monitor = Monitor;
        if (monitor == watched) return monitor;
        if (watched is not null) watched.Updated -= Poke;
        if (monitor is not null) monitor.Updated += Poke;
        return watched = monitor;
    }

    public void CheckNow()
    {
        if (Monitor is { } monitor && monitor.Refresh(DateTime.Now)) Poke();
    }

    public static string Reason(UptimeFailure failure) => Loc.T(failure switch
    {
        UptimeFailure.Timeout => "uptimeTimeout",
        UptimeFailure.NoName => "uptimeNoName",
        UptimeFailure.Certificate => "uptimeCertificate",
        _ => "uptimeNoReply"
    });

    static string StateLabel(UptimeState state) => state switch
    {
        UptimeState.Up => "● " + Loc.T("uptimeUp"),
        UptimeState.Error => "▲ " + Loc.T("uptimeError"),
        UptimeState.Down => "✕ " + Loc.T("uptimeDown"),
        _ => "○ " + Loc.T("uptimeOffline")
    };

    void Show()
    {
        var monitor = Monitor;
        if (monitor is null)
        {
            Pair = Loc.T("widget_uptime");
            Value = "—";
            Change = "";
            Detail = "";
            Tip = Loc.T("uptimeNoAddress");
        }
        else
        {
            var last = monitor.Last;
            Pair = Uptime.Name(Spec.Label, monitor.Address);
            Value = monitor.State switch
            {
                UptimeState.Up when last is not null => $"{last.Ms} ms",
                UptimeState.Error when last?.Status is { } code => code.ToString(CultureInfo.InvariantCulture),
                _ => "—"
            };
            Change = monitor.State is { } state ? StateLabel(state) : Loc.T("uptimeWaiting");
            var reason = monitor.State is UptimeState.Down && last is not null ? Reason(last.Failure) : null;
            var since = monitor.State is not null ? Loc.F("uptimeSince", AppUsage.Long((DateTime.Now - monitor.Since).TotalSeconds)) : null;
            Detail = string.Join(" · ", new[] { reason, since }.Where(s => !string.IsNullOrEmpty(s)));
            Tip = string.Join(" · ", new[] { Pair, Change, Detail }.Where(s => s.Length > 0));
        }
        Stale = monitor?.State is not (UptimeState.Up or UptimeState.Error);
        RefreshFace();
        Changed?.Invoke();
    }
}

public sealed partial class FeedWidget(string key, WidgetSpec spec, Func<string, FeedMonitor> monitors) : WidgetTile(key, spec)
{
    const string Icon = "\uE774";
    FeedMonitor? watched;

    [ObservableProperty] string pair = "";
    [ObservableProperty] string value = "—";
    [ObservableProperty] string change = "";
    [ObservableProperty] string tip = "";
    [ObservableProperty] bool stale = true;

    public event Action? Changed;

    public override bool HasPanel => true;
    public FeedMonitor? Monitor => Uptime.Address(Spec.Text) is { } address ? monitors(address) : null;
    public string Status { get; private set; } = "";

    DateTimeOffset? Seen => DateTimeOffset.TryParse(Spec.Date, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var seen) ? seen : null;

    public override DateTime Due(DateTime now) => Monitor?.Due ?? DateTime.MaxValue;

    protected override CompactFace Compact() => new(Value, Pair, Glyph: Icon, Tip: Tip, Dim: Stale);

    public override void Tick(DateTime now)
    {
        var monitor = Watch();
        monitor?.Tick(now);
        if (Seen is null && monitor?.Loaded == true) Stamp(DateTimeOffset.Now);
        Show();
    }

    public void SetAddress(string address, string? label)
    {
        Spec.Text = address;
        Spec.Label = Counters.Clean(label) is { Length: > 0 } name ? name : null;
        Spec.Date = null;
        Spec.Read = null;
        Save();
        Watch();
        Poke();
    }

    public void MarkRead()
    {
        Stamp(DateTimeOffset.Now);
        Show();
    }

    void Stamp(DateTimeOffset at)
    {
        Spec.Date = at.ToString("o", CultureInfo.InvariantCulture);
        if (Monitor is { Loaded: true } monitor)
            Spec.Read = monitor.Items.Where(item => item.Published > at).Select(Feeds.Key).ToList() is { Count: > 0 } ahead ? ahead : null;
        Save();
    }

    protected override void OnApply() => Watch();

    public override void Dispose()
    {
        if (watched is not null) watched.Updated -= Poke;
        watched = null;
    }

    FeedMonitor? Watch()
    {
        var monitor = Monitor;
        if (monitor == watched) return monitor;
        if (watched is not null) watched.Updated -= Poke;
        if (monitor is not null) monitor.Updated += Poke;
        return watched = monitor;
    }

    public void CheckNow()
    {
        if (Monitor is { } monitor && monitor.Refresh(DateTime.Now)) Poke();
    }

    public static string Reason(FeedFailure failure) => Loc.T(failure switch
    {
        FeedFailure.Timeout => "feedTimeout",
        FeedFailure.Status => "feedStatus",
        FeedFailure.TooLarge => "feedTooLarge",
        FeedFailure.Broken => "feedBroken",
        _ => "feedNoReply"
    });

    void Show()
    {
        var monitor = Monitor;
        var items = monitor?.Items ?? [];
        var fresh = Seen is { } seen ? Feeds.Fresh(items, seen, DateTimeOffset.Now, Spec.Read) : 0;
        Pair = monitor is null ? Loc.T("widget_feed") : Uptime.Name(Spec.Label, monitor.Address);
        Value = monitor is null ? "—" : fresh.ToString(CultureInfo.InvariantCulture);
        Change = monitor is null ? "" : Loc.T(fresh switch { 0 => "feedNoNew", 1 => "feedNewOne", _ => "feedNew" });
        Status = monitor is null ? Loc.T("feedNoAddress")
            : monitor.Failure is not FeedFailure.None ? Loc.F("feedFailed", Reason(monitor.Failure))
            : !monitor.Loaded ? Loc.T("feedWaiting")
            : items.Count == 0 ? Loc.T("feedNone") : "";
        Tip = items.Count > 0 ? items[0].Title : Status;
        Stale = items.Count == 0;
        RefreshFace();
        Changed?.Invoke();
    }
}

public sealed partial class GitHubWidget : WidgetTile
{
    const string Icon = "\uE943";

    public static readonly (GitHubKind Kind, string Key)[] Sections = [(GitHubKind.Review, "githubReview"), (GitHubKind.Others, "githubOthers"), (GitHubKind.Failing, "githubFailing")];

    readonly GitHubMonitor monitor;

    [ObservableProperty] string pair = "";
    [ObservableProperty] string value = "—";
    [ObservableProperty] string change = "";
    [ObservableProperty] string tip = "";
    [ObservableProperty] bool stale = true;

    public event Action? Changed;

    public GitHubWidget(string key, WidgetSpec spec, GitHubMonitor monitor) : base(key, spec)
    {
        this.monitor = monitor;
        monitor.Updated += Poke;
    }

    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => monitor.Due;
    public IReadOnlyList<GitHubItem> Items => monitor.Items;
    public int Total => monitor.Total;
    public string Status { get; private set; } = "";

    protected override CompactFace Compact() => new(Value, Pair, Glyph: Icon, Tip: Tip, Dim: Stale);

    public override void Dispose()
    {
        monitor.Updated -= Poke;
        base.Dispose();
    }

    public override void Tick(DateTime now)
    {
        monitor.Tick(now);
        Show();
    }

    public void CheckNow()
    {
        if (monitor.Refresh(DateTime.Now)) Poke();
    }

    public static string Reason(GitHubFailure failure) => Loc.T(failure switch
    {
        GitHubFailure.NoCli => "githubNoCli",
        GitHubFailure.SignedOut => "githubSignedOut",
        GitHubFailure.Timeout => "githubTimeout",
        GitHubFailure.Broken => "githubBroken",
        _ => "githubNoReply"
    });

    void Show()
    {
        Pair = Loc.T("widget_github");
        Value = monitor.Loaded ? monitor.Total.ToString(CultureInfo.InvariantCulture) : "—";
        Change = monitor.Loaded ? Loc.T(monitor.Total == 0 ? "githubNothing" : "githubWaiting") : "";
        Status = monitor.Failure is not GitHubFailure.None ? Reason(monitor.Failure)
            : monitor.Loaded ? "" : Loc.T("githubReading");
        Tip = monitor.Loaded
            ? string.Join(" · ", Sections.Select(s => $"{Loc.T(s.Key)}: {monitor.Counts.GetValueOrDefault(s.Kind)}"))
            : Status;
        Stale = !monitor.Loaded;
        RefreshFace();
        Changed?.Invoke();
    }
}

public sealed partial class CalendarWidget(string key, WidgetSpec spec, Func<string, AgendaMonitor> monitors) : WidgetTile(key, spec)
{
    DateOnly day;
    AgendaMonitor? watched;
    bool dirty;

    [ObservableProperty] string tip = "";

    public event Action? Changed;

    public override bool HasPanel => true;

    public bool Holidays => Option("holidays") > 0;

    public AgendaMonitor? Monitor => Agenda.Address(Spec.Text) is { } address ? monitors(address) : null;
    public bool Linked => Monitor is not null;
    public bool Ready => Monitor is { Loaded: true };
    public string Status { get; private set; } = "";

    public IReadOnlyList<(DateOnly Date, string Key)> HolidaysIn(int year) => Holidays ? CalendarMath.Holidays(year) : [];

    public string? HolidayOn(DateOnly date) => HolidaysIn(date.Year).Where(h => h.Date == date).Select(h => h.Key).FirstOrDefault();

    public (DateOnly Date, string Key)? NextHoliday(DateOnly today) =>
        HolidaysIn(today.Year).Concat(HolidaysIn(today.Year + 1)).Where(h => h.Date >= today).Cast<(DateOnly Date, string Key)?>().FirstOrDefault();

    public IReadOnlyList<AgendaEvent> EventsOn(DateOnly date)
    {
        var from = date.ToDateTime(TimeOnly.MinValue);
        var to = from.AddDays(1);
        return (Monitor?.Events ?? []).Where(e => e.Start < to && (e.End > from || e.Start >= from))
            .OrderByDescending(e => e.AllDay).ThenBy(e => e.Start).ToList();
    }

    public static string TimeLabel(AgendaEvent e) =>
        e.AllDay ? Loc.T("agendaAllDay") : WorldClockWidget.TimeText(e.Start, Loc.Instance.Language == Loc.Portuguese);

    public static string Label(AgendaEvent e) => e.Title.Length > 0 ? e.Title : Loc.T("agendaNoTitle");

    IEnumerable<AgendaEvent> Upcoming(DateTime now) => EventsOn(DateOnly.FromDateTime(now)).Where(e => !e.AllDay && e.End > now);

    protected override CompactFace Compact() =>
        new(day.Day.ToString(CultureInfo.InvariantCulture), day.ToString("MMM", Loc.Instance.Culture).Replace(".", ""), Tip: Tip);

    public override DateTime Due(DateTime now)
    {
        var due = now.Date.AddDays(1);
        if (Monitor is { } monitor && monitor.Due < due) due = monitor.Due;
        foreach (var e in Upcoming(now)) if (e.End < due) due = e.End;
        return due;
    }

    public override void Tick(DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var turned = today != day;
        day = today;
        Watch()?.Tick(now);
        Show(now);
        if (!turned && !dirty) return;
        dirty = false;
        Changed?.Invoke();
    }

    public void SetAddress(string? address)
    {
        Spec.Text = address;
        Save();
        Tick(DateTime.Now);
        Poke();
    }

    public void CheckNow()
    {
        if (Monitor is { } monitor && monitor.Refresh(DateTime.Now)) Poke();
    }

    public override void Dispose()
    {
        if (watched is not null) watched.Updated -= Heard;
        watched = null;
    }

    protected override void OnApply() => Watch();

    void Heard()
    {
        dirty = true;
        Poke();
    }

    AgendaMonitor? Watch()
    {
        var monitor = Monitor;
        if (monitor == watched) return monitor;
        if (watched is not null) watched.Updated -= Heard;
        if (monitor is not null) monitor.Updated += Heard;
        dirty = true;
        return watched = monitor;
    }

    void Show(DateTime now)
    {
        List<string> parts = [day.ToString("D", Loc.Instance.Culture)];
        if (HolidayOn(day) is { } key) parts.Add(Loc.T(key));
        if (Upcoming(now).FirstOrDefault() is { } next) parts.Add($"{TimeLabel(next)} {Label(next)}");
        Tip = string.Join(" · ", parts);
        Status = StatusText();
        RefreshFace();
    }

    string StatusText()
    {
        if (Monitor is not { } monitor) return "";
        if (monitor.Failure is FeedFailure.Broken) return Loc.T("agendaBroken");
        if (monitor.Failure is not FeedFailure.None)
            return Loc.F("agendaFailed", monitor.Failure is FeedFailure.TooLarge ? Loc.T("agendaTooLarge") : FeedWidget.Reason(monitor.Failure));
        if (!monitor.Loaded) return Loc.T("agendaReading");
        return monitor.Skipped switch
        {
            0 => "",
            1 => Loc.T("agendaSkippedOne"),
            var skipped => Loc.F("agendaSkipped", skipped)
        };
    }
}

public sealed partial class CurrencyWidget : WidgetTile
{
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<WidgetSpec, Currency> Services = new();
    Currency? heard;

    public CurrencyWidget(string key, WidgetSpec spec) : base(key, spec) => Listen();

    void Listen()
    {
        if (heard == Service) return;
        if (heard is not null) heard.Updated -= Poke;
        heard = Service;
        heard.Updated += Poke;
    }

    protected override void OnApply() => Listen();

    public override void Dispose()
    {
        if (heard is not null) heard.Updated -= Poke;
        heard = null;
    }

    protected override CompactFace Compact() => new(Value, Pair, Tip: Tip, Dim: Stale);

    public Currency Service => Services.GetValue(Spec, _ => new());

    [ObservableProperty] string value = "...";
    [ObservableProperty] string pair = "";
    [ObservableProperty] string change = "";
    [ObservableProperty] string tip = "";
    [ObservableProperty] bool stale = true;

    public string From => Currency.Codes[(int)Option("from")];

    public string To => Option("to") == 0
        ? Currency.AutoTarget(RegionInfo.CurrentRegion.ISOCurrencySymbol)
        : Currency.Codes[(int)Option("to") - 1];

    public override DateTime Due(DateTime now) => Service.Due;

    public override void Tick(DateTime now)
    {
        var (from, to) = (From, To);
        Service.Tick(now, from, to);
        Show(from, to);
    }

    public override void Click(DateTime now)
    {
        var (from, to) = (To, From);
        Spec.Set("from", Array.IndexOf(Currency.Codes, from));
        Spec.Set("to", Array.IndexOf(Currency.Codes, to) + 1);
        Save();
        Poke();
    }

    void Show(string from, string to)
    {
        Pair = $"{from}/{to}";
        Stale = Service.Last is null || Service.Failed;
        var culture = Loc.Instance.Culture;
        if (Service.Last is not { } quote)
        {
            Value = "...";
            Change = "";
            Tip = Loc.T(Service.Failed ? "currencyOffline" : "currencyWaiting");
            return;
        }
        Value = Amount(quote.Rate, culture);
        Change = quote.Previous is { } previous ? Variation(quote.Rate, previous, culture) : "";
        var date = quote.Date.ToString(Loc.Instance.Language == Loc.Portuguese ? "dd/MM" : "MM/dd", culture);
        Tip = Loc.F("currencyTip", from, Value, to, date);
    }

    public static string Amount(double rate, CultureInfo culture) => rate.ToString(rate >= 1 ? "N2" : "N4", culture);

    public static string Variation(double rate, double previous, CultureInfo culture)
    {
        var percent = Math.Round((rate / previous - 1) * 100, 2);
        var arrow = percent > 0 ? "▲" : percent < 0 ? "▼" : "•";
        var text = percent.ToString("+0.00;-0.00;0.00", culture);
        return $"{arrow} {text}%";
    }
}

public sealed partial class GamesWidget(string key, WidgetSpec spec, string platform) : WidgetTile(key, spec)
{
    protected override CompactFace Compact() => Logo is null ? new(Number, Glyph: "", Tip: Tip) : new("", Image: Logo, Logo: true, Tip: Tip);

    public string Platform { get; } = platform;
    public string Name => Platform;
    public bool IsSteam => Platform == Games.Steam;
    public System.Windows.Media.ImageSource? Logo { get; } = Games.Launcher(platform) is { } exe ? ShellIcons.ForPath(exe, 64) : null;
    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    public bool ShowAll
    {
        get => IsSteam && Spec.Text == "all";
        set
        {
            Spec.Text = value ? "all" : null;
            Save();
        }
    }

    [ObservableProperty] string tip = "";
    [ObservableProperty] string count = "";
    [ObservableProperty] string number = "";

    public override void Tick(DateTime now)
    {
        var n = Games.Installed(Platform).Count;
        Number = n.ToString();
        Count = Loc.F(n == 1 ? "gamesCountOne" : "gamesCount", n);
        Tip = $"{Name} · {Count}";
    }
}

public sealed record UninstallRequest(string? Path, string? AppId, string? Name, Action? Removed = null, bool CanTrash = false)
{
    public string Label => Name ?? System.IO.Path.GetFileName(Path?.TrimEnd('\\')) ?? "";
}

public enum UninstallStage { Waiting, Running, Cleaning, Done, Partial, Failed }

public sealed class UninstallJob
{
    UninstallJob(InstalledApp? app, string? trash, IReadOnlyList<string> leftovers, Action? removed)
    {
        App = app;
        Trash = trash;
        Leftovers = leftovers;
        Removed = removed;
        Silent = app is not null && Uninstaller.Silent(app);
    }

    public static UninstallJob Program(InstalledApp app, IReadOnlyList<string> leftovers, Action? removed, string? dropped = null) =>
        new(app, null, leftovers, removed) { Dropped = dropped };

    public string? Dropped { get; private init; }
    public static UninstallJob Recycle(string path, string? folder = null) =>
        folder is null ? new(null, path, [path], null) : new(null, folder, Uninstaller.Remnants(folder, path), null);

    public InstalledApp? App { get; }
    public string? Trash { get; }
    public IReadOnlyList<string> Leftovers { get; }
    public Action? Removed { get; }
    public bool Silent { get; }
    public bool IsTrash => App is null;
    public string Name => App?.Name ?? Path.GetFileName(Trash!.TrimEnd('\\'));
    public UninstallStage Stage { get; set; }
    public DateTime? Started { get; set; }
    public DateTime? Finished { get; set; }
    public int Stuck { get; set; }
    public string? Error { get; set; }

    public bool Same(UninstallJob other) => App is not null
        ? App == other.App
        : Trash is not null && Trash.Equals(other.Trash, StringComparison.OrdinalIgnoreCase);
}

public sealed partial class UninstallWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const string TrashGlyph = "";
    const int HistoryLimit = 20;

    protected override CompactFace Compact() => new(queue.Count > 0 ? queue.Count.ToString(CultureInfo.InvariantCulture) : "", Glyph: TrashGlyph, Alert: Busy, Tip: Tip);

    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    [ObservableProperty] bool busy;
    [ObservableProperty] int waiting;
    [ObservableProperty] string tip = "";

    readonly List<UninstallJob> queue = [];
    readonly List<UninstallJob> history = [];
    readonly List<UninstallJob> batch = [];
    int searching;
    bool draining;

    public event Action? Changed;

    public IReadOnlyList<UninstallJob> Queue => queue;
    public IReadOnlyList<UninstallJob> History => history;
    public UninstallJob? Current => draining ? queue.FirstOrDefault() : null;
    public bool Searching => searching > 0;
    public int BatchDone => batch.Count;
    public int BatchTotal => batch.Count + queue.Count;

    public double Progress
    {
        get
        {
            if (BatchTotal == 0) return 0;
            var partial = Current?.Stage switch { UninstallStage.Cleaning => 0.75, UninstallStage.Running => 0.35, _ => 0 };
            return (batch.Count + partial) / BatchTotal;
        }
    }

    public override void Tick(DateTime now)
    {
        Busy = draining || searching > 0;
        Waiting = Math.Max(0, queue.Count - (draining ? 1 : 0));
        var status = Current is { } job ? Loc.F("uninstalling", job.Name) : Loc.T(Busy ? "uninstallSearching" : "uninstallHint");
        Tip = Waiting > 0 ? $"{status} · {Loc.F("uninstallQueued", Waiting)}" : status;
    }

    public async Task Add(IReadOnlyList<UninstallRequest> requests, Func<IReadOnlyList<UninstallJob>, bool> confirm)
    {
        if (requests.Count == 0) return;
        searching++;
        Refresh();
        List<UninstallJob> found = [];
        List<string> missing = [];
        try
        {
            await Task.Run(() =>
            {
                var apps = Uninstaller.Installed();
                foreach (var request in requests)
                {
                    var trashable = request.CanTrash && Uninstaller.Trashable(request.Path);
                    var job = Uninstaller.Find(request.Path, request.AppId, request.Name, apps) is { } app
                        ? UninstallJob.Program(app, WithDropped(Uninstaller.Leftovers(app, apps), trashable ? request.Path : null), request.Removed, trashable ? request.Path : null)
                        : trashable ? UninstallJob.Recycle(request.Path!, Uninstaller.PortableFolder(request.Path!, apps)) : null;
                    if (job is null) missing.Add(request.Label);
                    else if (!found.Any(job.Same)) found.Add(job);
                }
            });
        }
        finally
        {
            searching--;
            Refresh();
        }
        if (missing.Count > 0) Confirm(Loc.F("uninstallNotFound", string.Join(", ", missing)));
        found.RemoveAll(j => queue.Any(j.Same));
        if (found.Count == 0 || !confirm(found)) return;
        found.RemoveAll(j => queue.Any(j.Same));
        queue.AddRange(found);
        Refresh();
        if (!draining) await Drain();
    }

    static IReadOnlyList<string> WithDropped(List<string> leftovers, string? dropped)
    {
        if (dropped is not null && !leftovers.Any(l => dropped.StartsWith(l.TrimEnd('\\') + '\\', StringComparison.OrdinalIgnoreCase) || dropped.Equals(l, StringComparison.OrdinalIgnoreCase)))
            leftovers.Add(dropped);
        return leftovers;
    }

    public void Cancel(UninstallJob job)
    {
        if (job == Current) return;
        queue.Remove(job);
        Refresh();
    }

    public void ClearHistory()
    {
        history.Clear();
        Refresh();
    }

    async Task Drain()
    {
        draining = true;
        batch.Clear();
        try
        {
            while (queue.Count > 0)
            {
                var job = queue[0];
                await Run(job);
                queue.Remove(job);
                batch.Add(job);
                history.Insert(0, job);
                if (history.Count > HistoryLimit) history.RemoveAt(history.Count - 1);
                Refresh();
            }
        }
        finally
        {
            draining = false;
            Refresh();
        }
        Raise(Summary(batch));
    }

    static string Summary(IReadOnlyList<UninstallJob> jobs)
    {
        if (jobs is [var job]) return Message(job);
        var failed = jobs.Count(j => j.Stage == UninstallStage.Failed);
        return failed == 0 ? Loc.F("uninstallBatch", jobs.Count) : Loc.F("uninstallBatchFailed", jobs.Count - failed, failed);
    }

    public static string Message(UninstallJob job) => (job.IsTrash, job.Stage) switch
    {
        (true, UninstallStage.Done) => Loc.F("uninstallTrashed", job.Name),
        (true, _) => Loc.F("uninstallTrashFailed", job.Name),
        (false, UninstallStage.Done) => Loc.F("uninstallDone", job.Name),
        (false, UninstallStage.Partial) => Loc.F("uninstallDoneLeft", job.Name, job.Stuck),
        _ => job.Error is { } error ? $"{Loc.F("uninstallFailed", job.Name)}: {error}" : Loc.F("uninstallFailed", job.Name)
    };

    async Task Run(UninstallJob job)
    {
        job.Started = DateTime.Now;
        job.Stage = job.IsTrash ? UninstallStage.Cleaning : UninstallStage.Running;
        using var skip = new CancellationTokenSource();
        skipping = skip;
        Refresh();
        try
        {
            if (job.App is { } app && !await Uninstaller.Remove(app, skip.Token))
            {
                job.Stage = UninstallStage.Failed;
                if (job.Dropped is { } dropped && await Task.Run(() => Uninstaller.Clean([dropped])) == 0)
                    job.Error = Loc.T("uninstallOnlyDropped");
                return;
            }
            skipping = null;
            job.Stage = UninstallStage.Cleaning;
            Refresh();
            job.Stuck = await Task.Run(() => Uninstaller.Clean(job.Leftovers, job.App));
            if (!job.IsTrash) job.Removed?.Invoke();
            job.Stage = job.Stuck == 0 ? UninstallStage.Done : job.IsTrash ? UninstallStage.Failed : UninstallStage.Partial;
        }
        catch (OperationCanceledException)
        {
            job.Error = Loc.T("uninstallSkipped");
            job.Stage = UninstallStage.Failed;
        }
        catch (Exception e)
        {
            App.Log(e);
            job.Error = e.Message;
            job.Stage = UninstallStage.Failed;
        }
        finally
        {
            skipping = null;
            job.Finished = DateTime.Now;
        }
    }

    CancellationTokenSource? skipping;

    public bool CanSkip => skipping is not null;

    public void Skip() => skipping?.Cancel();

    void Refresh()
    {
        Tick(DateTime.Now);
        RefreshFace();
        Changed?.Invoke();
    }
}

public enum ConvertStage { Waiting, Running, Done, Failed }

public sealed class ConvertJob(string source, ConvertTarget target, double duration)
{
    public string Source { get; } = source;
    public ConvertTarget Target { get; } = target;
    public double Duration { get; } = duration;
    public string? Output { get; set; }
    public string Name => Path.GetFileName(Source);
    public ConvertStage Stage { get; set; }
    public double Progress { get; set; }
    public DateTime? Started { get; set; }
    public DateTime? Finished { get; set; }
    public string? Error { get; set; }
}

public sealed partial class ConvertWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const string ConvertGlyph = "";
    const int HistoryLimit = 20;

    protected override CompactFace Compact() => new(Waiting > 0 ? Waiting.ToString(CultureInfo.InvariantCulture) : "", Glyph: ConvertGlyph, Ring: Busy ? Percent : -1, Tip: Tip);

    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    [ObservableProperty] bool busy;
    [ObservableProperty] int waiting;
    [ObservableProperty] double percent;
    [ObservableProperty] string tip = "";

    readonly List<ConvertJob> queue = [];
    readonly List<ConvertJob> history = [];
    int batchDone;
    bool draining;
    CancellationTokenSource? cancel;

    public event Action? Changed;

    public IReadOnlyList<ConvertJob> Queue => queue;
    public IReadOnlyList<ConvertJob> History => history;
    public ConvertJob? Current => draining ? queue.FirstOrDefault() : null;
    public int BatchDone => batchDone;
    public int BatchTotal => batchDone + queue.Count;

    public override void Tick(DateTime now)
    {
        Busy = draining;
        Waiting = Math.Max(0, queue.Count - (draining ? 1 : 0));
        Percent = Current?.Progress ?? 0;
        var status = Current is { } job ? Loc.F("converting", job.Name, (int)(job.Progress * 100)) : Loc.T("convertHint");
        Tip = Waiting > 0 ? $"{status} · {Loc.F("uninstallQueued", Waiting)}" : status;
    }

    public async Task Add(IEnumerable<ConvertJob> jobs)
    {
        var fresh = jobs.Where(j => !queue.Any(q => q.Source == j.Source && q.Target == j.Target)).ToList();
        if (fresh.Count == 0) return;
        queue.AddRange(fresh);
        Refresh();
        if (!draining) await Drain();
    }

    public void Cancel(ConvertJob job)
    {
        if (job == Current) cancel?.Cancel();
        else queue.Remove(job);
        Refresh();
    }

    public void ClearHistory()
    {
        history.Clear();
        Refresh();
    }

    async Task Drain()
    {
        draining = true;
        batchDone = 0;
        var done = new List<ConvertJob>();
        try
        {
            while (queue.Count > 0)
            {
                var job = queue[0];
                await Run(job);
                queue.Remove(job);
                batchDone++;
                done.Add(job);
                history.Insert(0, job);
                if (history.Count > HistoryLimit) history.RemoveAt(history.Count - 1);
                Refresh();
            }
        }
        finally
        {
            draining = false;
            Refresh();
        }
        var failed = done.Count(j => j.Stage == ConvertStage.Failed);
        Raise(done is [var only] ? Message(only) : failed == 0 ? Loc.F("convertBatch", done.Count) : Loc.F("uninstallBatchFailed", done.Count - failed, failed));
    }

    public static string Message(ConvertJob job) => job.Stage == ConvertStage.Done
        ? Loc.F("convertDone", Path.GetFileName(job.Output ?? job.Source))
        : $"{Loc.F("convertFailed", job.Name)}: {job.Error}";

    async Task Run(ConvertJob job)
    {
        job.Started = DateTime.Now;
        job.Stage = ConvertStage.Running;
        using var token = new CancellationTokenSource();
        cancel = token;
        Refresh();
        var progress = new Progress<double>(p =>
        {
            job.Progress = p;
            Refresh();
        });
        try
        {
            job.Output = Converter.OutputFor(job.Source, job.Target);
            job.Error = await Converter.Run(job.Source, job.Output, job.Target, job.Duration, progress, token.Token);
            job.Stage = job.Error is null ? ConvertStage.Done : ConvertStage.Failed;
        }
        catch (OperationCanceledException)
        {
            job.Error = Loc.T("convertCancelled");
            job.Stage = ConvertStage.Failed;
        }
        catch (Exception e)
        {
            App.Log(e);
            job.Error = e.Message;
            job.Stage = ConvertStage.Failed;
        }
        finally
        {
            cancel = null;
            job.Finished = DateTime.Now;
        }
    }

    void Refresh()
    {
        Tick(DateTime.Now);
        RefreshFace();
        Changed?.Invoke();
    }
}

public sealed partial class ShelfWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const string ShelfGlyph = "";

    protected override CompactFace Compact() => new(Count > 0 ? Count.ToString(CultureInfo.InvariantCulture) : "", Glyph: ShelfGlyph, Tip: Tip);

    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    [ObservableProperty] int count;
    [ObservableProperty] string tip = "";

    public event Action? Changed;

    public IReadOnlyList<string> Files => Parse(Spec.Text);

    public static List<string> Parse(string? text) =>
        (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    public int Add(IEnumerable<string> paths)
    {
        var files = Files.ToList();
        var fresh = paths.Where(p => Exists(p) && !files.Contains(p, StringComparer.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (fresh.Count > 0) Set(files.Concat(fresh));
        return fresh.Count;
    }

    public void Remove(IEnumerable<string> paths) => Set(Files.Except(paths, StringComparer.OrdinalIgnoreCase));

    public void Clear() => Set([]);

    public void Prune()
    {
        var files = Files;
        if (files.Any(f => !Exists(f) && Mounted(f))) Set(files.Where(f => Exists(f) || !Mounted(f)));
    }

    static bool Mounted(string path) => Directory.Exists(Path.GetPathRoot(path));

    void Set(IEnumerable<string> files)
    {
        var list = files.ToList();
        Spec.Text = list.Count == 0 ? null : string.Join('\n', list);
        Save();
        Tick(DateTime.Now);
        RefreshFace();
        Changed?.Invoke();
    }

    public override void Tick(DateTime now)
    {
        Count = Files.Count;
        Tip = Count == 0 ? Loc.T("shelfHint") : Loc.F(Count == 1 ? "shelfOne" : "shelfMany", Count);
    }
}

public sealed partial class CleanupWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    public const string BroomGlyph = "";
    static readonly TimeSpan Fresh = TimeSpan.FromMinutes(5);

    protected override CompactFace Compact() => new("", Glyph: BroomGlyph, Alert: Busy, Tip: Tip);

    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    [ObservableProperty] bool busy;
    [ObservableProperty] string tip = "";

    public event Action? Changed;

    public IReadOnlyList<CleanupCategory> Categories { get; private set; } = [];
    public HashSet<string> Selected { get; } = [];
    public bool Scanning { get; private set; }
    public bool Cleaning { get; private set; }
    public CleanupResult? Last { get; private set; }
    DateTime scannedAt;

    public long SelectedSize => Categories.Where(c => Selected.Contains(c.Id) && c.Method != CleanupMethod.Recycle).Sum(c => c.Size);

    public override void Tick(DateTime now)
    {
        Busy = Scanning || Cleaning;
        var total = Categories.Sum(c => c.Size);
        Tip = Busy ? Loc.T(Scanning ? "cleanupScanning" : "cleanupCleaning")
            : Categories.Count == 0 ? Loc.T("cleanupHint")
            : Loc.F("cleanupFound", Cleanup.Bytes(total));
    }

    public async Task Scan(bool force = false)
    {
        if (Busy || !force && Categories.Count > 0 && DateTime.Now - scannedAt < Fresh) return;
        Scanning = true;
        Refresh();
        try
        {
            Categories = await Task.Run(Cleanup.Scan);
            scannedAt = DateTime.Now;
            Selected.Clear();
            Selected.UnionWith(Categories.Where(c => c.Suggested && !c.IsEmpty).Select(c => c.Id));
        }
        catch (Exception e)
        {
            App.Log(e);
            Raise($"{Loc.T("cleanupFailed")}: {e.Message}");
        }
        finally
        {
            Scanning = false;
            Refresh();
        }
    }

    public void Toggle(string id)
    {
        if (!Selected.Remove(id)) Selected.Add(id);
        Refresh();
    }

    public async Task Clean()
    {
        if (Busy) return;
        var chosen = Categories.Where(c => Selected.Contains(c.Id) && !c.IsEmpty).ToList();
        if (chosen.Count == 0) return;
        Cleaning = true;
        Refresh();
        long freed = 0, left = 0;
        var recycled = 0;
        try
        {
            foreach (var category in chosen)
            {
                var result = await Task.Run(() => Cleanup.Clean(category));
                freed += result.Freed;
                left += result.Left;
                recycled += result.Recycled;
            }
            Last = new CleanupResult(freed, recycled, left);
            Raise(Summary(Last));
        }
        catch (Exception e)
        {
            App.Log(e);
            Raise($"{Loc.T("cleanupFailed")}: {e.Message}");
        }
        finally
        {
            Cleaning = false;
            Categories = [];
            Refresh();
        }
        await Scan(force: true);
    }

    public static string Summary(CleanupResult result)
    {
        var parts = new List<string> { Loc.F("cleanupFreed", Cleanup.Bytes(result.Freed)) };
        if (result.Recycled > 0) parts.Add(Loc.F("cleanupRecycled", result.Recycled));
        if (result.Left > 0) parts.Add(Loc.F("cleanupLeft", Cleanup.Bytes(result.Left)));
        return string.Join(" · ", parts);
    }

    void Refresh()
    {
        Tick(DateTime.Now);
        RefreshFace();
        Changed?.Invoke();
    }
}

public sealed partial class RigdeckWidget(string key, WidgetSpec spec) : WidgetTile(key, spec)
{
    protected override CompactFace Compact() => new("", Image: Logo, Tip: Tip);

    public override bool HasPanel => true;
    public override DateTime Due(DateTime now) => DateTime.MaxValue;

    public System.Windows.Media.ImageSource Logo => RigLogo.Image;

    [ObservableProperty] string tip = "RigDeck";
    [ObservableProperty] string count = "";

    string? parsedFrom;
    IReadOnlyList<RigAction> parsed = [];

    public IReadOnlyList<RigAction> Actions
    {
        get
        {
            if (parsedFrom != Spec.Text || parsed.Count == 0 && Spec.Text is not null)
            {
                parsed = RigStore.Parse(Spec.Text);
                parsedFrom = Spec.Text;
            }
            return parsed;
        }
    }

    public void Set(IEnumerable<RigAction> actions)
    {
        Spec.Text = RigStore.Format(actions);
        Save();
        Tick(DateTime.Now);
        RefreshFace();
    }

    static readonly Dictionary<string, System.Windows.Media.ImageSource> Icons = [];

    public static System.Windows.Media.ImageSource? IconOf(RigAction action)
    {
        if ((action.Icon ?? action.FirstOpen?.Icon ?? action.FirstOpen?.Target) is not { } source) return null;
        source = Environment.ExpandEnvironmentVariables(source);
        if (Icons.TryGetValue(source, out var known)) return known;
        var icon = ShellIcons.ForPath(source);
        if (icon is not null) Icons[source] = icon;
        return icon;
    }

    public override void Tick(DateTime now)
    {
        var n = Actions.Count;
        Count = n == 0 ? Loc.T("rigdeckFirst") : Loc.F(n == 1 ? "rigdeckOne" : "rigdeckMany", n);
        Tip = n == 0 ? "RigDeck" : $"RigDeck · {Count}";
    }
}

public sealed partial class Cs2Widget : WidgetTile
{
    public Cs2Widget(string key, WidgetSpec spec) : base(key, spec) => Cs2Gsi.Shared.Changed += Poke;

    public override void Dispose()
    {
        Cs2Gsi.Shared.Changed -= Poke;
        base.Dispose();
    }

    protected override CompactFace Compact() => new(Seconds, Label, Ring: Progress, Alert: Doomed, Tip: Tip);

    static readonly TimeSpan Watch = TimeSpan.FromSeconds(5);

    public override bool HasPanel => true;
    public bool Active => Cs2Gsi.Shared.Present;
    public override bool KeepsTime => Active;

    public override DateTime Due(DateTime now) =>
        Cs2Gsi.Shared.Bomb is { } bomb ? NextSecond(now, bomb.Left(now)) : Active ? now + Watch : DateTime.MaxValue;

    [ObservableProperty] string seconds = "";
    [ObservableProperty] string label = "";
    [ObservableProperty] string tip = "";
    [ObservableProperty] string tier = "";
    [ObservableProperty] string detail = "";
    [ObservableProperty] double progress;

    bool Doomed => Tier is nameof(Cs2Verdict.Late) or nameof(Cs2Verdict.Lost);

    public override void Tick(DateTime now)
    {
        Cs2Gsi.Shared.Start();
        Cs2Gsi.Shared.Expire(now);
        if (Cs2Gsi.Shared.Bomb is not { } bomb)
        {
            (Seconds, Label, Detail, Progress, Tier, Tip) = ("CS2", Loc.T("cs2Linked"), Loc.T("cs2Waiting"), 0, "", Loc.T("cs2LinkedTip"));
            return;
        }
        var left = bomb.Left(now).TotalSeconds;
        var verdict = bomb.Verdict(now);
        Seconds = Math.Ceiling(left).ToString(CultureInfo.InvariantCulture);
        Progress = left / Cs2Bomb.FuseSeconds;
        Tier = verdict.ToString();
        Label = Loc.T("cs2_" + verdict);
        Detail = Describe(bomb, verdict, now);
        Tip = Loc.F("cs2Tip", Math.Ceiling(left), Label, Detail);
    }

    static string Describe(Cs2Bomb bomb, Cs2Verdict verdict, DateTime now) => verdict switch
    {
        Cs2Verdict.Free => Loc.F("cs2Free", Math.Floor(bomb.Deadline(now))),
        Cs2Verdict.KitOnly when bomb.WithoutKit => Loc.T("cs2NoKitYou"),
        Cs2Verdict.KitOnly => Loc.F("cs2KitIn", Math.Floor(bomb.Deadline(now))),
        Cs2Verdict.Late => Loc.F("cs2Blast", Math.Ceiling(bomb.Deadline(now))),
        Cs2Verdict.Defusing => Loc.F("cs2Ahead", Math.Floor(bomb.Margin)),
        _ => Loc.F("cs2Behind", Math.Ceiling(-bomb.Margin))
    };
}
