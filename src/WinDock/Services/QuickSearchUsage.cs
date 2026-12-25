using System.Text.Json;
using WinDock.Models;

namespace WinDock.Services;

public static class QuickSearchUsage
{
    static string FilePath => Path.Combine(Settings.Dir, "quick-search.json");

    public static Dictionary<string, int> Load(string? path = null)
    {
        path ??= FilePath;
        if (!File.Exists(path)) return [];
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(path)) ?? [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            App.Log(e);
            return [];
        }
    }

    public static void Count(string key)
    {
        if (key.StartsWith(QuickSearch.TextKind + "|", StringComparison.Ordinal)) return;
        var counts = Load();
        counts[key] = counts.GetValueOrDefault(key) + 1;
        try
        {
            SafeFile.Write(FilePath, JsonSerializer.Serialize(counts));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            App.Log(e);
        }
    }
}
