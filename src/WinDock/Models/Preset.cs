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

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Triggers { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<WindowPlace>? Places { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool PlaceOnEnter { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Wallpaper { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SoundOutput? Output { get; set; }

    [JsonIgnore]
    public string FilePath { get; set; } = "";

    [JsonIgnore]
    public IReadOnlyList<WidgetSpec> ShownWidgets => Widgets ?? [new WidgetSpec { Kind = WidgetSpec.Clock }];
}

public sealed class SoundOutput
{
    public string? Id { get; set; }
    public string? Name { get; set; }
}

public sealed class WidgetSpec
{
    public const string Clock = "clock";
    public const string WorldClock = "worldclock";
    public const string Pomodoro = "pomodoro";
    public const string Stopwatch = "stopwatch";
    public const string Timer = "timer";
    public const string Interval = "interval";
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
    public const string Snippets = "snippets";
    public const string Clipboard = "clipboard";
    public const string Water = "water";
    public const string Currency = "currency";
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
    public const string ColorPicker = "colorpicker";
    public const string TextGrab = "textgrab";
    public const string Units = "units";
    public const string Calc = "calc";
    public const string Awake = "awake";
    public const string Power = "power";
    public const string Password = "password";
    public const string QrCode = "qrcode";
    public const string Reminders = "reminders";
    public const string Disk = "disk";
    public const string Habits = "habits";
    public const string Calendar = "calendar";
    public const string Shots = "shots";
    public const string Photos = "photos";
    public const string Usage = "usage";
    public const string Draw = "draw";
    public const string Counter = "counter";
    public const string Score = "score";
    public const string Uptime = "uptime";
    public const string Feed = "feed";
    public const string Search = "search";
    public const string Servers = "servers";
    public const string GitHub = "github";
    public const string PomodoroSmart = "smart";
    public const string SquareSize = "square";
    public const string WideSize = "wide";
    public const string FullSize = "full";
    public const string BackdropSize = "backdrop";

    public static readonly string[] SingleSize = [Battery, Mic, Uninstall, Convert, Shelf, Cleanup, ColorPicker, Snippets, Clipboard, Units, Calc, Awake, Power, Password, QrCode, Reminders, Disk, Servers, Habits, Calendar, Shots, Usage, Draw, Counter, Score, Search, TextGrab];

    public static readonly string[] Kinds = [Clock, WorldClock, Weather, Music, Claude, Pomodoro, Stopwatch, Timer, Interval, Countdown, Progress, Activity, Network, Battery, Peripherals, Mic, Note, Todo, Snippets, Clipboard, Water, Currency, Rigdeck, Steam, Epic, Gog, Ea, Ubisoft, BattleNet, Uninstall, Convert, Shelf, Cleanup, Cs2, ColorPicker, TextGrab, Units, Calc, Awake, Power, Password, QrCode, Reminders, Disk, Habits, Calendar, Shots, Photos, Usage, Draw, Counter, Score, Uptime, Feed, Search, Servers, GitHub];

    public static readonly (string Key, string[] Kinds)[] Groups =
    [
        ("time", [Clock, WorldClock, Pomodoro, Stopwatch, Timer, Interval, Countdown, Progress, Calendar]),
        ("daily", [Weather, Music, Mic, Note, Todo, Snippets, Clipboard, Water, Currency, Reminders, Habits, Usage, Counter, Score, Feed]),
        ("system", [Activity, Network, Battery, Peripherals, Disk, Servers, Uptime, Power]),
        ("tools", [Search, Claude, Rigdeck, Convert, Shelf, Cleanup, Uninstall, ColorPicker, TextGrab, Units, Calc, Draw, Awake, Password, QrCode, Shots, Photos, GitHub]),
        ("games", [Steam, Epic, Gog, Ea, Ubisoft, BattleNet, Cs2])
    ];

    public string Kind { get; set; } = Clock;
    public string? Label { get; set; }
    public string? Date { get; set; }
    public List<string>? Read { get; set; }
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
