using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using WinDock.Models;

namespace WinDock.Services;

public static class CustomThemeShare
{
    const string Prefix = "windock-theme:1";

    public static string Format(CustomTheme t) => string.Join(';',
        Prefix,
        t.Top,
        t.Bottom,
        t.Transparency.ToString(CultureInfo.InvariantCulture),
        t.Stroke,
        t.StrokeWidth.ToString(CultureInfo.InvariantCulture),
        t.Corner.ToString(CultureInfo.InvariantCulture),
        t.Indicator);

    public static CustomTheme? Parse(string? text)
    {
        var parts = text?.Trim().Split(';');
        if (parts is not { Length: 8 } || parts[0] != Prefix) return null;
        if (!int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var transparency)) return null;
        if (!double.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out var width) || !double.IsFinite(width)) return null;
        if (!double.TryParse(parts[6], NumberStyles.Float, CultureInfo.InvariantCulture, out var corner) || !double.IsFinite(corner)) return null;
        if (CustomTheme.Normalize(parts[1]) is not { } top || CustomTheme.Normalize(parts[2]) is not { } bottom
            || CustomTheme.Normalize(parts[4]) is not { } stroke || CustomTheme.Normalize(parts[7]) is not { } indicator) return null;
        var theme = new CustomTheme
        {
            Top = top,
            Bottom = bottom,
            Transparency = transparency,
            Stroke = stroke,
            StrokeWidth = width,
            Corner = corner,
            Indicator = indicator
        };
        theme.Clamp();
        return theme;
    }

    public static bool Copy(CustomTheme theme)
    {
        try
        {
            Clipboard.SetText(Format(theme));
            return true;
        }
        catch (COMException) { return false; }
    }

    public static CustomTheme? PasteFromClipboard()
    {
        try
        {
            return Parse(Clipboard.ContainsText() ? Clipboard.GetText() : null);
        }
        catch (COMException) { return null; }
    }
}
