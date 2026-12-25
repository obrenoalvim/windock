using WinDock.Models;

namespace WinDock.Services;

public sealed record DesktopHooks(Func<IReadOnlyDictionary<string, string>> ReadWallpaper, Func<string, bool> SetWallpaper, Func<IReadOnlyDictionary<string, string>, bool> RestoreWallpaper, Func<IReadOnlyList<AudioDevice>> Outputs, Func<string, bool> SetOutput);

public static class EnvironmentLook
{
    static readonly string[] Images = [".jpg", ".jpeg", ".png", ".bmp"];

    public static readonly DesktopHooks Windows = new(Wallpaper.Current, Wallpaper.Set, Wallpaper.Restore, Audio.Outputs, Audio.SetOutput);

    public static bool UsableImage(string? path) =>
        path is { Length: > 0 } && Path.IsPathFullyQualified(path) && !path.StartsWith(@"\\", StringComparison.Ordinal)
        && Images.Contains(Path.GetExtension(path).ToLowerInvariant()) && File.Exists(path);

    static bool Same(string a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    public static Task<IReadOnlyList<string>> RunAsync(Func<IReadOnlyList<string>> work)
    {
        var done = new TaskCompletionSource<IReadOnlyList<string>>();
        var thread = new Thread(() =>
        {
            try { done.SetResult(work()); }
            catch (Exception e) { done.SetException(e); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        return done.Task;
    }

    public static IReadOnlyList<string> Apply(Preset preset, Settings settings, DesktopHooks hooks)
    {
        var notes = new List<string>();
        if (preset.Wallpaper is { } path)
        {
            if (!UsableImage(path)) notes.Add(Loc.T("lookBadImage"));
            else
            {
                var now = hooks.ReadWallpaper();
                if (now.Count == 0 || now.Values.Any(w => !Same(w, path)))
                {
                    if (!hooks.SetWallpaper(path)) notes.Add(Loc.T("lookWallpaperFailed"));
                    else
                    {
                        foreach (var (monitor, own) in now.Where(w => !Same(w.Value, settings.AppliedWallpaper))) (settings.OriginalWallpaper ??= [])[monitor] = own;
                        settings.AppliedWallpaper = path;
                    }
                }
            }
        }
        if (preset.Output is { Id: { Length: > 0 } id } output)
        {
            var device = hooks.Outputs().FirstOrDefault(d => d.Id == id);
            if (device is null) notes.Add(Loc.F("lookOutputOff", output.Name ?? id));
            else if (!device.IsDefault && !hooks.SetOutput(id)) notes.Add(Loc.T("lookOutputFailed"));
        }
        return notes;
    }

    public static IReadOnlyList<string> RestoreWallpaper(Settings settings, DesktopHooks hooks)
    {
        if (settings.OriginalWallpaper is not { } original) return [Loc.T("lookNothingToRestore")];
        if (!hooks.RestoreWallpaper(original)) return [Loc.T("lookWallpaperFailed")];
        settings.OriginalWallpaper = null;
        settings.AppliedWallpaper = null;
        return [Loc.T("lookRestored")];
    }
}
