using WinDock.Models;

namespace WinDock.Services;

public sealed record WidgetOption(string Kind, string Key, double Default, double Min, double Max, string Unit = "", string[]? Choices = null, string? Mode = null);

public static class WidgetOptions
{
    static readonly string[] OffOn = ["optOff", "optOn"];
    static readonly string[] AutoChoices = ["optAuto", "opt24h", "opt12h"];
    static readonly string[] UnitChoices = ["optAuto", "optCelsius", "optFahrenheit"];

    public static readonly IReadOnlyList<WidgetOption> All =
    [
        new(WidgetSpec.Pomodoro, WidgetSpec.MinutesKey, 25, 1, 180, "unitMin"),
        new(WidgetSpec.Pomodoro, "shortBreak", 5, 1, 60, "unitMin"),
        new(WidgetSpec.Pomodoro, "longBreak", 15, 1, 120, "unitMin"),
        new(WidgetSpec.Pomodoro, "rounds", 4, 2, 12, "unitRounds"),
        new(WidgetSpec.Pomodoro, "auto", 0, 0, 1, Choices: OffOn),
        new(WidgetSpec.Pomodoro, "idle", 8, 3, 120, "unitSec", Mode: WidgetSpec.PomodoroSmart),
        new(WidgetSpec.Pomodoro, "bonus", 25, 0, 100, "unitPercent", Mode: WidgetSpec.PomodoroSmart),
        new(WidgetSpec.Timer, WidgetSpec.MinutesKey, 10, 1, 180, "unitMin"),
        new(WidgetSpec.Clock, "hours", 0, 0, 2, Choices: AutoChoices),
        new(WidgetSpec.Clock, "seconds", 0, 0, 1, Choices: OffOn),
        new(WidgetSpec.Weather, "unit", 0, 0, 2, Choices: UnitChoices),
        new(WidgetSpec.Claude, "warn1", 80, 1, 100, "unitPercent"),
        new(WidgetSpec.Claude, "warn2", 95, 1, 100, "unitPercent"),
        new(WidgetSpec.Claude, "hot", 90, 1, 100, "unitPercent"),
        new(WidgetSpec.Peripherals, "low", 15, 1, 100, "unitPercent")
    ];

    public static IEnumerable<WidgetOption> For(string kind) => All.Where(o => o.Kind == kind);

    public static double Read(WidgetSpec spec, string key)
    {
        var option = All.First(o => o.Kind == spec.Kind && o.Key == key);
        return Math.Clamp(spec.Get(key, option.Default), option.Min, option.Max);
    }
}
