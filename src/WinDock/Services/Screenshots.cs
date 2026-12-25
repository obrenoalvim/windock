using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;

namespace WinDock.Services;

public static class Screenshots
{
    public const int Count = 12;
    public const int ThumbWidth = 160;
    const uint DontVerify = 0x4000;

    static readonly Guid ScreenshotsId = new("B7BEDE81-DF94-4682-A7D8-57A52620B86F");
    static readonly string[] Extensions = [".png", ".jpg", ".jpeg"];

    [DllImport("shell32.dll", PreserveSig = false)]
    static extern nint SHGetKnownFolderPath(ref Guid id, uint flags, nint token);

    public static string Folder()
    {
        try
        {
            var id = ScreenshotsId;
            var ptr = SHGetKnownFolderPath(ref id, DontVerify, 0);
            var path = Marshal.PtrToStringUni(ptr);
            Marshal.FreeCoTaskMem(ptr);
            if (path is { Length: > 0 }) return path;
        }
        catch (COMException) { }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
    }

    public static List<string> Recent(string folder)
    {
        try
        {
            return new DirectoryInfo(folder).EnumerateFiles()
                .Where(f => Extensions.Contains(f.Extension, StringComparer.OrdinalIgnoreCase))
                .OrderByDescending(f => f.LastWriteTime)
                .Take(Count)
                .Select(f => f.FullName)
                .ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    public static List<(string Path, DateTime Written, BitmapImage Image)> Thumbnails(string folder)
    {
        var shots = new List<(string, DateTime, BitmapImage)>();
        foreach (var path in Recent(folder))
            if (Load(path, ThumbWidth) is { } image) shots.Add((path, File.GetLastWriteTime(path), image));
        return shots;
    }

    public static BitmapImage? Load(string path, int width = 0)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            if (width > 0) image.DecodePixelWidth = width;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or FileFormatException or COMException) { return null; }
    }
}
