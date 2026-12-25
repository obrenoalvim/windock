using System.Windows.Media;
using WinDock.Services;

namespace WinDock.Models;

public sealed class CustomTheme
{
    const string DefaultTop = "#292C37", DefaultBottom = "#111318", DefaultStroke = "#FFFFFF", DefaultIndicator = "#FFFFFF";
    const double DefaultStrokeWidth = 1, DefaultCorner = 0.34;
    public const int MaxTransparency = 70;
    public const double MaxStrokeWidth = 3, MaxCorner = 0.5;

    public string? From { get; set; }
    public string Top { get; set; } = DefaultTop;
    public string Bottom { get; set; } = DefaultBottom;
    public int Transparency { get; set; } = 12;
    public string Stroke { get; set; } = DefaultStroke;
    public double StrokeWidth { get; set; } = DefaultStrokeWidth;
    public double Corner { get; set; } = DefaultCorner;
    public string Indicator { get; set; } = DefaultIndicator;

    public static string? Normalize(string? text) =>
        text is { Length: 7 } && text[0] == '#' && text.Skip(1).All(Uri.IsHexDigit) ? text : null;

    public void Clamp()
    {
        Top = Normalize(Top) ?? DefaultTop;
        Bottom = Normalize(Bottom) ?? DefaultBottom;
        Stroke = Normalize(Stroke) ?? DefaultStroke;
        Indicator = Normalize(Indicator) ?? DefaultIndicator;
        Transparency = Math.Clamp(Transparency, 0, MaxTransparency);
        StrokeWidth = double.IsFinite(StrokeWidth) ? Math.Clamp(StrokeWidth, 0, MaxStrokeWidth) : DefaultStrokeWidth;
        Corner = double.IsFinite(Corner) ? Math.Clamp(Corner, 0, MaxCorner) : DefaultCorner;
    }

    public void CopyFrom(CustomTheme other)
    {
        Top = other.Top;
        Bottom = other.Bottom;
        Transparency = other.Transparency;
        Stroke = other.Stroke;
        StrokeWidth = other.StrokeWidth;
        Corner = other.Corner;
        Indicator = other.Indicator;
    }

    public void CopyFrom(DockTheme theme)
    {
        var alpha = Convert.ToInt32(theme.BarTop[1..3], 16);
        Top = Rgb(theme.BarTop);
        Bottom = Rgb(theme.BarBottom);
        Transparency = 100 - (int)Math.Round(alpha * 100 / 255.0);
        var bar = WidgetLooks.Mix(WidgetLooks.Hex(Top), WidgetLooks.Hex(Bottom), 0.5);
        Stroke = theme.Stroke is { } stroke ? Flatten(stroke, bar) : DefaultStroke;
        StrokeWidth = theme.Stroke is null ? 0 : theme.StrokeWidth;
        Corner = theme.Corner;
        Indicator = Flatten(theme.Indicator ?? (theme.Dark ? "#E6FFFFFF" : "#B3000000"), bar);
        Clamp();
    }

    static string Flatten(string argb, Color bar)
    {
        var color = WidgetLooks.Over(WidgetLooks.Hex(argb), bar);
        return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    }

    static string Rgb(string argb) => "#" + argb[^6..];
}
