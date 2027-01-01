using System.Globalization;
using WinDock.Models;

namespace WinDock.Services;

public sealed record WidgetOption(string Kind, string Key, double Default, double Min, double Max, string Unit = "", string[]? Choices = null, string? Mode = null);

public static class WidgetOptions
{
    static readonly string[] OffOn = ["optOff", "optOn"];
    static readonly double BrazilHolidays = RegionInfo.CurrentRegion.TwoLetterISORegionName == "BR" ? 1 : 0;
    static readonly string[] AutoChoices = ["optAuto", "opt24h", "opt12h"];
    static readonly string[] UnitChoices = ["optAuto", "optCelsius", "optFahrenheit"];
    static readonly string[] FaceChoices = ["optDigital", "optAnalog"];
    static readonly string[] PhotoPeriods = ["photosEvery1", "photosEvery5", "photosEvery15", "photosEvery30", "photosEvery60"];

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
        new(WidgetSpec.Interval, "prepare", 10, Intervals.MinPrepare, Intervals.MaxPrepare, "unitSec"),
        new(WidgetSpec.Interval, "work", 40, Intervals.MinWork, Intervals.MaxWork, "unitSec"),
        new(WidgetSpec.Interval, "rest", 20, Intervals.MinRest, Intervals.MaxRest, "unitSec"),
        new(WidgetSpec.Interval, "sets", 8, Intervals.MinSets, Intervals.MaxSets, "unitSets"),
        new(WidgetSpec.Clock, "hours", 0, 0, 2, Choices: AutoChoices),
        new(WidgetSpec.Clock, "face", 0, 0, 1, Choices: FaceChoices),
        new(WidgetSpec.Clock, "seconds", 0, 0, 1, Choices: OffOn),
        new(WidgetSpec.WorldClock, "city", 0, 0, WorldCities.Keys.Length - 1, Choices: WorldCities.Keys),
        new(WidgetSpec.WorldClock, "hours", 0, 0, 2, Choices: AutoChoices),
        new(WidgetSpec.WorldClock, "face", 0, 0, 1, Choices: FaceChoices),
        new(WidgetSpec.Weather, "unit", 0, 0, 2, Choices: UnitChoices),
        new(WidgetSpec.Photos, Photos.PeriodKey, 2, 0, PhotoPeriods.Length - 1, Choices: PhotoPeriods),
        new(WidgetSpec.Claude, "warn1", 80, 1, 100, "unitPercent"),
        new(WidgetSpec.Claude, "warn2", 95, 1, 100, "unitPercent"),
        new(WidgetSpec.Claude, "hot", 90, 1, 100, "unitPercent"),
        new(WidgetSpec.Peripherals, "low", 15, 1, 100, "unitPercent"),
        new(WidgetSpec.Water, "goal", 8, 1, 20, "unitCups"),
        new(WidgetSpec.Calendar, "holidays", BrazilHolidays, 0, 1, Choices: OffOn),
        new(WidgetSpec.Currency, "from", 0, 0, Currency.Codes.Length - 1, Choices: Currency.Codes),
        new(WidgetSpec.Currency, "to", 0, 0, Currency.Codes.Length, Choices: ["optAuto", .. Currency.Codes]),
        new(WidgetSpec.Uptime, "alert", 0, 0, 1, Choices: OffOn)
    ];

    public static IEnumerable<WidgetOption> For(string kind) => All.Where(o => o.Kind == kind);

    public static double Read(WidgetSpec spec, string key)
    {
        var option = All.First(o => o.Kind == spec.Kind && o.Key == key);
        return Math.Clamp(spec.Get(key, option.Default), option.Min, option.Max);
    }
}
