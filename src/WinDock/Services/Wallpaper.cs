using System.Runtime.InteropServices;

namespace WinDock.Services;

public static class Wallpaper
{
    const uint SetDesktopWallpaper = 0x14, UpdateIni = 0x1, SendChange = 0x2;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SystemParametersInfo(uint action, uint param, string value, uint flags);

    [ComImport, Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")]
    class DesktopWallpaperClass;

    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWallpaper
    {
        [PreserveSig] int SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorId, [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);
        [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorId, [MarshalAs(UnmanagedType.LPWStr)] out string? wallpaper);
        [PreserveSig] int GetMonitorDevicePathAt(uint index, [MarshalAs(UnmanagedType.LPWStr)] out string? monitorId);
        [PreserveSig] int GetMonitorDevicePathCount(out uint count);
    }

    public static IReadOnlyDictionary<string, string> Current() => Use(desktop =>
    {
        var found = new Dictionary<string, string>();
        if (desktop.GetMonitorDevicePathCount(out var count) != 0) return found;
        for (uint i = 0; i < count; i++)
        {
            if (desktop.GetMonitorDevicePathAt(i, out var id) == 0 && id is { Length: > 0 } && desktop.GetWallpaper(id, out var path) >= 0) found[id] = path ?? "";
        }
        return found;
    }) ?? [];

    public static bool Set(string path) => Use(desktop => desktop.SetWallpaper(null, path) == 0);

    public static bool Restore(IReadOnlyDictionary<string, string> original)
    {
        if (original.Values.All(p => p.Length == 0)) return SystemParametersInfo(SetDesktopWallpaper, 0, "", UpdateIni | SendChange);
        return Use(desktop =>
        {
            var done = false;
            foreach (var (monitor, path) in original.Where(w => File.Exists(w.Value))) done |= desktop.SetWallpaper(monitor, path) == 0;
            return done;
        });
    }

    static T? Use<T>(Func<IDesktopWallpaper, T> work)
    {
        try
        {
            var desktop = (IDesktopWallpaper)new DesktopWallpaperClass();
            try { return work(desktop); }
            finally { Marshal.ReleaseComObject(desktop); }
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { return default; }
    }
}
