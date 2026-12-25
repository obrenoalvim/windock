using System.Globalization;

namespace WinDock.Services;

public sealed record Unit(string Id, double Factor = 1);

public sealed record Quantity(string Id, Unit[] Units);

public static class Units
{
    public const string Empty = "...";
    public const string Temperature = "temperature";

    const double AbsoluteZero = 273.15;
    const double Tolerance = 1e-9;

    public static readonly Quantity[] All =
    [
        new("length", [new("mm", 0.001), new("cm", 0.01), new("m"), new("km", 1000), new("in", 0.0254), new("ft", 0.3048), new("yd", 0.9144), new("mi", 1609.344)]),
        new("mass", [new("g"), new("kg", 1000), new("t", 1_000_000), new("oz", 28.349523125), new("lb", 453.59237)]),
        new(Temperature, [new("C"), new("F"), new("K")]),
        new("volume", [new("ml"), new("L", 1000), new("cup", 240), new("usgal", 3785.411784), new("usfloz", 29.5735295625)]),
        new("area", [new("cm2", 0.0001), new("m2"), new("ha", 10_000), new("km2", 1_000_000), new("ft2", 0.09290304), new("acre", 4046.8564224)]),
        new("speed", [new("ms"), new("kmh", 1000.0 / 3600), new("mph", 0.44704), new("kn", 1852.0 / 3600)]),
        new("data", [new("B"), new("KB", 1e3), new("MB", 1e6), new("GB", 1e9), new("TB", 1e12), new("KiB", 1024), new("MiB", Math.Pow(1024, 2)), new("GiB", Math.Pow(1024, 3)), new("TiB", Math.Pow(1024, 4))]),
    ];

    public static Quantity Find(string id) => All.First(q => q.Id == id);

    public static (Quantity Kind, string From, string To) Read(string? text)
    {
        var parts = (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var kind = All.FirstOrDefault(q => q.Id == parts.ElementAtOrDefault(0)) ?? All[0];
        var from = kind.Units.Any(u => u.Id == parts.ElementAtOrDefault(1)) ? parts[1] : kind.Units[0].Id;
        var to = kind.Units.Any(u => u.Id == parts.ElementAtOrDefault(2)) ? parts[2] : kind.Units[1].Id;
        return (kind, from, to);
    }

    public static double? Parse(string? text)
    {
        return Calc.Evaluate(text).Value is { } value ? (double)value : null;
    }

    public static double? Convert(string quantity, string from, string to, double value)
    {
        if (quantity != Temperature) return value * Factor(quantity, from) / Factor(quantity, to);
        var kelvin = ToKelvin(from, value);
        return kelvin < -Tolerance ? null : FromKelvin(to, Math.Max(kelvin, 0));
    }

    public static string Show(string quantity, string from, string to, string? text, CultureInfo culture) =>
        Parse(text) is { } value && Convert(quantity, from, to, value) is { } converted ? Format(converted, culture) : Empty;

    public static string Format(double value, CultureInfo culture)
    {
        var abs = Math.Abs(value);
        if (abs == 0) return "0";
        if (abs < 1e-6 || abs >= 1e12) return value.ToString("G6", culture);
        var decimals = Math.Max(0, 5 - (int)Math.Floor(Math.Log10(abs)));
        return Math.Round(value, decimals, MidpointRounding.AwayFromZero).ToString("0.###########", culture);
    }

    static double Factor(string quantity, string unit) => Find(quantity).Units.First(u => u.Id == unit).Factor;

    static double ToKelvin(string unit, double value) => unit switch
    {
        "C" => value + AbsoluteZero,
        "F" => (value - 32) * 5 / 9 + AbsoluteZero,
        _ => value
    };

    static double FromKelvin(string unit, double kelvin) => unit switch
    {
        "C" => kelvin - AbsoluteZero,
        "F" => (kelvin - AbsoluteZero) * 9 / 5 + 32,
        _ => kelvin
    };
}
