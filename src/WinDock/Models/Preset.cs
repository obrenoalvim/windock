using System.Text.Json.Serialization;

namespace WinDock.Models;

public sealed class Preset
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Glyph { get; set; } = "●";
    public string Accent { get; set; } = "#FFB547";
    public List<Slot> Schedule { get; set; } = [];
    public List<PinItem> Items { get; set; } = [];
    public List<WidgetSpec>? Widgets { get; set; }

    [JsonIgnore]
    public string FilePath { get; set; } = "";

    [JsonIgnore]
    public IReadOnlyList<WidgetSpec> ShownWidgets => Widgets ?? [new WidgetSpec { Kind = WidgetSpec.Clock }];
}

public sealed class WidgetSpec
{
    public const string Clock = "clock";
    public const string Pomodoro = "pomodoro";
    public const string Stopwatch = "stopwatch";
    public const string Timer = "timer";
    public const string Countdown = "countdown";
    public const string Progress = "progress";
    public const string Activity = "activity";
    public const string Battery = "battery";
    public const string Peripherals = "peripherals";
    public const string Claude = "claude";
    public const string Music = "music";
    public const string Network = "network";
    public const string Note = "note";
    public const string Weather = "weather";
    public const string Mic = "mic";
    public const string Todo = "todo";
    public const string Rigdeck = "rigdeck";
    public const string Steam = "steam";
    public const string Epic = "epic";
    public const string Gog = "gog";
    public const string Ea = "ea";
    public const string Ubisoft = "ubisoft";
    public const string BattleNet = "battlenet";
    public const string Uninstall = "uninstall";
    public const string Convert = "convert";
    public const string Shelf = "shelf";
    public const string Cleanup = "cleanup";
    public const string Cs2 = "cs2";
    public const string PomodoroSmart = "smart";
    public const string SquareSize = "square";
    public const string WideSize = "wide";
    public const string FullSize = "full";
    public const string BackdropSize = "backdrop";

    public static readonly string[] SingleSize = [Battery, Mic, Uninstall, Convert, Shelf, Cleanup];

    public static readonly string[] Kinds = [Clock, Weather, Music, Claude, Pomodoro, Stopwatch, Timer, Countdown, Progress, Activity, Network, Battery, Peripherals, Mic, Note, Todo, Rigdeck, Steam, Epic, Gog, Ea, Ubisoft, BattleNet, Uninstall, Convert, Shelf, Cleanup, Cs2];

    public static readonly (string Key, string[] Kinds)[] Groups =
    [
        ("time", [Clock, Pomodoro, Stopwatch, Timer, Countdown, Progress]),
        ("daily", [Weather, Music, Mic, Note, Todo]),
        ("system", [Activity, Network, Battery, Peripherals]),
        ("tools", [Claude, Rigdeck, Convert, Shelf, Cleanup, Uninstall]),
        ("games", [Steam, Epic, Gog, Ea, Ubisoft, BattleNet, Cs2])
    ];

    public string Kind { get; set; } = Clock;
    public string? Label { get; set; }
    public string? Date { get; set; }
    public int? Minutes { get; set; }
    public string? Text { get; set; }
    public string? Size { get; set; }
    public string? Mode { get; set; }
    public Dictionary<string, double>? Options { get; set; }

    public const string MinutesKey = "minutes";

    public double Get(string key, double fallback) =>
        key == MinutesKey ? Minutes ?? fallback : Options?.GetValueOrDefault(key, fallback) ?? fallback;

    public void Set(string key, double? value)
    {
        if (key == MinutesKey)
        {
            Minutes = value is { } minutes ? (int)minutes : null;
            return;
        }
        if (value is { } number) (Options ??= [])[key] = number;
        else if (Options is not null && Options.Remove(key) && Options.Count == 0) Options = null;
    }
}
