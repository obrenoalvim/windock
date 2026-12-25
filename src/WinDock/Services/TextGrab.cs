using System.Runtime.InteropServices;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Drawing = System.Drawing;
using Drawing2D = System.Drawing.Drawing2D;

namespace WinDock.Services;

public sealed record ScreenRead(string Text, bool HasLanguage = true);

public static class TextGrab
{
    public const int MinSide = 8, MaxEnlarge = 2, PreviewLength = 40, CopyTries = 3;

    public static Drawing.Rectangle Area(Drawing.Rectangle monitor, Drawing.Point from, Drawing.Point to)
    {
        var a = new Drawing.Point(from.X - monitor.X, from.Y - monitor.Y);
        var b = new Drawing.Point(to.X - monitor.X, to.Y - monitor.Y);
        var left = Math.Clamp(Math.Min(a.X, b.X), 0, monitor.Width);
        var right = Math.Clamp(Math.Max(a.X, b.X), 0, monitor.Width);
        var top = Math.Clamp(Math.Min(a.Y, b.Y), 0, monitor.Height);
        var bottom = Math.Clamp(Math.Max(a.Y, b.Y), 0, monitor.Height);
        return new Drawing.Rectangle(left, top, right - left, bottom - top);
    }

    public static bool Large(Drawing.Rectangle area) => area.Width >= MinSide && area.Height >= MinSide;

    public static Drawing.Size Resized(Drawing.Size area, int max)
    {
        var factor = Math.Min(MaxEnlarge, max / (double)Math.Max(area.Width, area.Height));
        return new(Math.Max(1, (int)Math.Round(area.Width * factor)), Math.Max(1, (int)Math.Round(area.Height * factor)));
    }

    public static string Join(IEnumerable<IEnumerable<string>> lines, bool spaced) =>
        string.Join('\n', lines.Select(words => string.Join(spaced ? " " : "", words)).Where(line => line.Length > 0));

    public static bool Spaced(string languageTag) =>
        !languageTag.StartsWith("ja", StringComparison.OrdinalIgnoreCase) && !languageTag.StartsWith("zh", StringComparison.OrdinalIgnoreCase);

    public static string Preview(string text, int length = PreviewLength)
    {
        var line = text.Split('\n')[0].Trim();
        if (line.Length <= length) return line;
        return line[..(char.IsHighSurrogate(line[length - 1]) ? length - 1 : length)] + "…";
    }

    public static bool Copy(string text)
    {
        for (var attempt = 0; attempt < CopyTries; attempt++)
        {
            try
            {
                System.Windows.Clipboard.SetDataObject(text.ReplaceLineEndings(), true);
                return true;
            }
            catch (COMException)
            {
                Thread.Sleep(50);
            }
        }
        return false;
    }

    public static string? Preferred(IEnumerable<string> installed, string app) =>
        installed.FirstOrDefault(tag => tag.StartsWith(app, StringComparison.OrdinalIgnoreCase));

    static OcrEngine? Engine()
    {
        var tags = OcrEngine.AvailableRecognizerLanguages.Select(l => l.LanguageTag).ToList();
        var profile = OcrEngine.TryCreateFromUserProfileLanguages();
        if (profile is not null && !Spaced(profile.RecognizerLanguage.LanguageTag)) return profile;
        return (Preferred(tags, Loc.Instance.Language) ?? (profile is null ? tags.FirstOrDefault() : null)) is { } tag
            ? OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language(tag)) ?? profile
            : profile;
    }

    public static async Task<ScreenRead> ReadAsync(Drawing.Bitmap area)
    {
        var engine = Engine();
        if (engine is null) return new ScreenRead("", false);

        var size = Resized(area.Size, (int)OcrEngine.MaxImageDimension);
        using var scaled = new Drawing.Bitmap(size.Width, size.Height);
        using (var graphics = Drawing.Graphics.FromImage(scaled))
        {
            graphics.InterpolationMode = Drawing2D.InterpolationMode.HighQualityBicubic;
            graphics.DrawImage(area, 0, 0, size.Width, size.Height);
        }

        using var png = new MemoryStream();
        scaled.Save(png, Drawing.Imaging.ImageFormat.Png);
        png.Position = 0;
        var decoder = await BitmapDecoder.CreateAsync(png.AsRandomAccessStream());
        using var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
        var result = await engine.RecognizeAsync(bitmap);

        var lines = result.Lines
            .Where(line => line.Words.Count > 0)
            .OrderBy(line => line.Words.Min(word => word.BoundingRect.Top))
            .Select(line => line.Words.Select(word => word.Text));
        return new ScreenRead(Join(lines, Spaced(engine.RecognizerLanguage.LanguageTag)));
    }
}

public sealed class TextGrabHistory
{
    public const int Capacity = 5;

    readonly List<string> items = [];

    public static TextGrabHistory Shared { get; } = new();

    public IReadOnlyList<string> Items => items;

    public void Add(string text)
    {
        items.Remove(text);
        items.Insert(0, text);
        if (items.Count > Capacity) items.RemoveRange(Capacity, items.Count - Capacity);
    }

    public void Clear() => items.Clear();
}
