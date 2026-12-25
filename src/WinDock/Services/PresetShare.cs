using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using WinDock.Models;

namespace WinDock.Services;

public static class PresetShare
{
    public const int Version = 1;
    public const long MaxBytes = 1024 * 1024;
    public const int MaxItems = 200;
    public const int MaxWidgets = 100;
    const string DefaultGlyph = "●";
    const string DefaultAccent = "#FFB547";
    static readonly string[] Roots = ["APPDATA", "LOCALAPPDATA", "USERPROFILE"];
    static readonly string[] Sizes = [WidgetSpec.SquareSize, WidgetSpec.WideSize, WidgetSpec.FullSize, WidgetSpec.BackdropSize];
    static readonly Regex AccentPattern = new("^#[0-9A-Fa-f]{6}$");
    static readonly Regex LocalPath = new(@"^[A-Za-z]:[\\/]");

    sealed class ShareFile
    {
        public int? Windock { get; set; }
        public string? Name { get; set; }
        public string? Glyph { get; set; }
        public string? Accent { get; set; }
        public List<PinItem?>? Items { get; set; }
        public List<WidgetSpec?>? Widgets { get; set; }
    }

    public static string FileName(string name)
    {
        var clean = string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
        return $"{clean}.windock.json";
    }

    public static string Export(Preset preset) => JsonSerializer.Serialize(new ShareFile
    {
        Windock = Version,
        Name = preset.Name,
        Glyph = preset.Glyph,
        Accent = preset.Accent,
        Items = preset.Items.Select(Portable).ToList<PinItem?>(),
        Widgets = preset.ShownWidgets.Select(Portable).ToList<WidgetSpec?>()
    }, Json.Options);

    public static Preset Load(string path)
    {
        if (new FileInfo(path).Length > MaxBytes) throw new InvalidDataException(Loc.T("importTooLarge"));
        return Parse(File.ReadAllText(path));
    }

    public static Preset Parse(string text)
    {
        ShareFile? file;
        try { file = JsonSerializer.Deserialize<ShareFile>(text, Json.Options); }
        catch (JsonException) { throw new InvalidDataException(Loc.T("importNotEnv")); }
        if (file?.Windock is not { } version || version < 1) throw new InvalidDataException(Loc.T("importNotEnv"));
        if (version > Version) throw new InvalidDataException(Loc.T("importNewer"));
        if ((file.Items?.Count ?? 0) > MaxItems || (file.Widgets?.Count ?? 0) > MaxWidgets) throw new InvalidDataException(Loc.T("importTooLarge"));

        var widgets = file.Widgets?.OfType<WidgetSpec>().Where(w => WidgetSpec.Kinds.Contains(w.Kind)).DistinctBy(w => w.Kind).Select(Restore).ToList();
        return new Preset
        {
            Name = string.IsNullOrWhiteSpace(file.Name) ? Loc.T("importedName") : file.Name.Trim(),
            Glyph = string.IsNullOrWhiteSpace(file.Glyph) ? DefaultGlyph : file.Glyph,
            Accent = file.Accent is not null && AccentPattern.IsMatch(file.Accent) ? file.Accent : DefaultAccent,
            Items = PinGroups.Clean((file.Items ?? []).OfType<PinItem>().Select(Restore)),
            Widgets = widgets
        };
    }

    static PinItem Portable(PinItem item)
    {
        if (item.Separator) return new PinItem { Separator = true };
        if (item.Group is { } members) return new PinItem { Name = item.Name, Group = members.Where(PinGroups.Plain).Select(Portable).ToList() };
        var source = item.IsRaw ? FromRaw(item) : item;
        return new PinItem
        {
            Name = source.Name,
            Target = Shorten(source.Target),
            Args = source.Args is null ? null : Shorten(source.Args),
            Icon = source.Icon is null ? null : Shorten(source.Icon),
            AppId = source.AppId is null ? null : Shorten(source.AppId)
        };
    }

    static PinItem FromRaw(PinItem item) => item.AppId is { } id && id.Contains('!')
        ? new PinItem { Name = item.Name, Target = @"%WINDIR%\explorer.exe", Args = @"shell:AppsFolder\" + id, AppId = id, Icon = item.Icon }
        : new PinItem { Name = item.Name, Target = TaskbarBlob.ExpandAppId(item.AppId ?? ""), AppId = item.AppId, Icon = item.Icon };

    static WidgetSpec Portable(WidgetSpec spec)
    {
        var numeric = WidgetOptions.For(spec.Kind).ToList();
        var source = spec.Options ?? [];
        var options = numeric.Where(o => o.Key != WidgetSpec.MinutesKey && source.ContainsKey(o.Key))
            .ToDictionary(o => o.Key, o => source[o.Key]);
        return new WidgetSpec
        {
            Kind = spec.Kind,
            Size = spec.Size,
            Minutes = numeric.Any(o => o.Key == WidgetSpec.MinutesKey) ? spec.Minutes : null,
            Options = options.Count == 0 ? null : options
        };
    }

    static PinItem Restore(PinItem item) => item.Separator ? new PinItem { Separator = true } : new()
    {
        Name = item.Name ?? "",
        Target = Expand(item.Target),
        Args = item.Args is null ? null : Expand(item.Args),
        Icon = item.Icon is not null && LocalPath.IsMatch(Expand(item.Icon)) ? Expand(item.Icon) : null,
        AppId = item.AppId is null ? null : Expand(item.AppId),
        Group = item.Group?.OfType<PinItem>().Select(Restore).ToList()
    };

    static WidgetSpec Restore(WidgetSpec spec)
    {
        var numeric = WidgetOptions.For(spec.Kind).ToList();
        var source = spec.Options ?? [];
        var options = numeric.Where(o => o.Key != WidgetSpec.MinutesKey && source.ContainsKey(o.Key))
            .ToDictionary(o => o.Key, o => Math.Clamp(source[o.Key], o.Min, o.Max));
        var minutes = numeric.FirstOrDefault(o => o.Key == WidgetSpec.MinutesKey);
        return new WidgetSpec
        {
            Kind = spec.Kind,
            Size = spec.Size is not null && Sizes.Contains(spec.Size) ? spec.Size : null,
            Minutes = minutes is not null && spec.Minutes is { } m ? (int)Math.Clamp(m, minutes.Min, minutes.Max) : null,
            Options = options.Count == 0 ? null : options
        };
    }

    static string Shorten(string text)
    {
        foreach (var root in Roots)
        {
            var folder = Environment.GetEnvironmentVariable(root)?.TrimEnd('\\');
            if (string.IsNullOrEmpty(folder)) continue;
            var pattern = string.Join(@"[\\/]", folder.Split('\\').Select(Regex.Escape)) + @"(?![\w.\-~$])";
            text = Regex.Replace(text, pattern, $"%{root}%", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
        return text;
    }

    static string Expand(string? text) => Environment.ExpandEnvironmentVariables(text ?? "");
}
