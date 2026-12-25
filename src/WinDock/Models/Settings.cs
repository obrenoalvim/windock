using System.Text.Json;
using System.Text.Json.Serialization;
using WinDock.Services;

namespace WinDock.Models;

public sealed class Settings
{
    public bool AutoSwitch { get; set; } = true;
    public bool Notify { get; set; } = true;
    public string Language { get; set; } = "en";
    public string? ActiveId { get; set; }
    public List<PinItem> AlwaysPinned { get; set; } = [];
    public DockSettings Dock { get; set; } = new();
    public bool SyncTaskbar { get; set; }
    public Dictionary<string, DateTime> FolderSeen { get; set; } = [];
    public bool CheckUpdates { get; set; } = true;
    public string? UpdateSeen { get; set; }
    public bool TourSeen { get; set; }
    public List<string> FavoriteOutputs { get; set; } = [];

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, string>? OriginalWallpaper { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? AppliedWallpaper { get; set; }

    [JsonIgnore]
    public bool Frozen { get; set; }

    public static string Dir { get; } = ResolveDir(Environment.GetEnvironmentVariable("WINDOCK_HOME"));

    public static string ResolveDir(string? home) =>
        string.IsNullOrWhiteSpace(home)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WinDock")
            : Path.GetFullPath(home);

    static string FilePath => Path.Combine(Dir, "settings.json");

    public static bool Exists => File.Exists(FilePath);

    public static Settings Load()
    {
        string text;
        try { text = File.ReadAllText(FilePath); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new(); }
        if (!SafeFile.IsValid(text)) text = SafeFile.Repair(FilePath) ?? text;
        return Parse(text);
    }

    public static Settings Parse(string json)
    {
        try
        {
            var settings = JsonSerializer.Deserialize<Settings>(json, Json.Options) ?? new();
            settings.Dock ??= new();
            settings.AlwaysPinned ??= [];
            settings.FolderSeen ??= [];
            settings.FavoriteOutputs ??= [];
            settings.Dock.ScreenEnvironments ??= [];
            settings.Dock.Custom ??= new();
            settings.Dock.Clamp();
            return settings;
        }
        catch (JsonException) { return new(); }
    }

    public void Save()
    {
        if (Frozen) return;
        SafeFile.Backup(FilePath, DateTime.Today);
        SafeFile.Write(FilePath, JsonSerializer.Serialize(this, Json.Options));
    }
}

public sealed class DockSettings
{
    public const string LensNone = "none";
    public const string LensScale = "scale";
    public const string LensMagnify = "magnify";
    public const string ThemeDark = "dark";
    public const string ThemeLight = "light";
    public const string EdgeBottom = "bottom";
    public const string EdgeTop = "top";
    public const string EdgeLeft = "left";
    public const string EdgeRight = "right";

    public bool Enabled { get; set; } = true;
    public string Edge { get; set; } = EdgeBottom;
    public bool ReplaceTaskbar { get; set; }
    public bool AutoHide { get; set; }
    public bool Reserve { get; set; } = true;
    public bool FollowWindows { get; set; }
    public string Lens { get; set; } = LensMagnify;
    public double Magnification { get; set; } = 1.75;
    public double LensWidth { get; set; } = 2.5;
    public double IconSize { get; set; } = 46;
    public string Theme { get; set; } = ThemeDark;
    public string IconStyle { get; set; } = WinDock.Services.IconStyles.Original;
    public string WidgetLook { get; set; } = WinDock.Services.WidgetLooks.Colorful;
    public bool AllScreens { get; set; } = true;
    public bool CompactWidgets { get; set; } = true;
    public bool PerScreen { get; set; }
    public bool Sound { get; set; } = true;
    public Dictionary<string, string> ScreenEnvironments { get; set; } = [];
    public string? Screen { get; set; }
    public CustomTheme Custom { get; set; } = new();

    public void Clamp()
    {
        Magnification = Math.Clamp(Magnification, 1.1, 2.4);
        LensWidth = Math.Clamp(LensWidth, 1, 4.5);
        IconSize = Math.Clamp(IconSize, 32, 72);
        if (Lens is not (LensNone or LensScale or LensMagnify)) Lens = LensMagnify;
        if (Edge is not (EdgeBottom or EdgeTop or EdgeLeft or EdgeRight)) Edge = EdgeBottom;
        Custom.Clamp();
        if (Theme != DockTheme.CustomId && DockTheme.All.All(t => t.Id != Theme)) Theme = ThemeDark;
        if (!WinDock.Services.IconStyles.All.Contains(IconStyle)) IconStyle = WinDock.Services.IconStyles.Original;
        if (!WinDock.Services.WidgetLooks.All.Contains(WidgetLook)) WidgetLook = WinDock.Services.WidgetLooks.Colorful;
    }
}

public static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };
}
