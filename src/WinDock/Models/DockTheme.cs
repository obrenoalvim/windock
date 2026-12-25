using System.Windows.Media;
using WinDock.Services;

namespace WinDock.Models;

public sealed record DockTheme(
    string Id,
    bool Dark,
    string BarTop,
    string BarBottom,
    string? Stroke,
    string Ink,
    double StrokeWidth = 1,
    double Corner = 0.34,
    string? Shadow = null,
    string? Indicator = null,
    string? Plate = null)
{
    public string Muted => "#D9" + Ink[^6..];
    public string Line => Dark ? "#38FFFFFF" : "#26000000";
    public string DotIdle => Dark ? "#66FFFFFF" : "#4D000000";
    public string TileFace => Plate ?? (Dark ? "#24FFFFFF" : "#14000000");

    public static IReadOnlyList<DockTheme> All { get; } =
    [
        new(DockSettings.ThemeDark, true, "#E0292C37", "#E0111318", "#47FFFFFF", "#F4EFE7", Shadow: "#1A000000", Indicator: "#E6FFFFFF"),
        new(DockSettings.ThemeLight, false, "#EBF8F8FB", "#EBE1E4EB", "#1F000000", "#1B1D24", Shadow: "#12000000", Indicator: "#B3000000"),
        new("midnight", true, "#EB0C1022", "#F2030409", "#66FFFFFF", "#EEF1FF", Shadow: "#26000000", Indicator: "#E6FFFFFF"),
        new("neon", true, "#F2120A1C", "#F205040A", "#FFFF2BD6", "#F2FBFF", StrokeWidth: 1.6, Corner: 0.5, Shadow: "#3322E5FF", Indicator: "#FF22E5FF"),
        new("canarinho", false, "#F5FFDB1F", "#F51FA34A", "#FF0B2F8A", "#0B1F4D", StrokeWidth: 2, Shadow: "#1A002776", Indicator: "#FF0B2F8A"),
        new("aqua", false, "#F2F2F9FF", "#F29CCBFF", "#FF2F7DE1", "#0F2A55", StrokeWidth: 1.4, Shadow: "#1F1E5BB8", Indicator: "#FF1E5BB8"),
        new("sunset", true, "#EBFF7A45", "#EB5B2A86", "#59FFFFFF", "#FFF6EE", Shadow: "#1F3A0F40", Indicator: "#F2FFFFFF", Plate: "#40000000"),
        new("paper", false, "#FAFCFBF7", "#FAF1EEE7", "#17000000", "#2A2622", Corner: 0.16, Shadow: "#0D000000", Indicator: "#99000000"),
        new("forest", true, "#E01F3A2A", "#F2112419", "#47FFFFFF", "#EEF5EA", Shadow: "#1A000000", Indicator: "#E6FFFFFF"),
        new("mocha", true, "#E04A3123", "#F22A1B12", "#47FFFFFF", "#F5EBDD", Shadow: "#1A000000", Indicator: "#E6FFFFFF"),
        new("cherry", true, "#E04A0E1E", "#F22A0610", "#FFF08CA8", "#FFF1F3", StrokeWidth: 1.2, Shadow: "#26000000", Indicator: "#E6FFFFFF"),
        new("mint", false, "#EBF2FBF6", "#EBDDF3E8", "#1F000000", "#17332A", Shadow: "#12000000", Indicator: "#B3000000"),
        new("floating", true, "#03000000", "#03000000", null, "#FFFFFF", Indicator: "#E6FFFFFF"),
        new("lavender", false, "#EBE6E0F8", "#EBD9D0F2", "#26000000", "#2B2250", Shadow: "#12000000", Indicator: "#B3000000"),
        new("highcontrast", true, "#FF000000", "#FF000000", "#FFFFFFFF", "#FFFFFF", StrokeWidth: 2, Shadow: null, Indicator: "#FFFFFFFF", Plate: "#FF1A1A1A"),
    ];

    public const string CustomId = "custom";

    public static IReadOnlyList<DockTheme> Choices(CustomTheme custom) => [.. All, FromCustom(custom)];

    public static DockTheme Find(string? id, CustomTheme? custom = null) =>
        id == CustomId ? FromCustom(custom ?? new()) : All.FirstOrDefault(t => t.Id == id) ?? All[0];

    public static DockTheme FromCustom(CustomTheme c)
    {
        var alpha = (byte)Math.Round(255 * (100 - c.Transparency) / 100.0);
        var backgrounds = new[] { Colors.White, Colors.Black };
        var stops = new[] { c.Top, c.Bottom }
            .SelectMany(hex => backgrounds.Select(back => WidgetLooks.Over(WidgetLooks.WithAlpha(WidgetLooks.Hex(hex), alpha), back)))
            .ToList();
        var ink = stops.Min(s => WidgetLooks.Contrast(Colors.White, s)) >= stops.Min(s => WidgetLooks.Contrast(Colors.Black, s)) ? Colors.White : Colors.Black;
        var (top, bottom) = WidgetLooks.Fit(WidgetLooks.Hex(c.Top), WidgetLooks.Hex(c.Bottom), ink);
        return new DockTheme(CustomId, ink == Colors.White, Argb(alpha, top), Argb(alpha, bottom), c.StrokeWidth > 0 ? c.Stroke : null,
            $"#{ink.R:X2}{ink.G:X2}{ink.B:X2}", c.StrokeWidth, c.Corner, Indicator: c.Indicator);
    }

    static string Argb(byte alpha, Color color) => $"#{alpha:X2}{color.R:X2}{color.G:X2}{color.B:X2}";
}
