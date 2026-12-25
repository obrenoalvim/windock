using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WinDock.Services;

public static class Photos
{
    public const string PeriodKey = "period";
    public const int MaxFiles = 2000;
    public const int MaxDepth = 3;
    public const int Size = 400;
    public static readonly int[] Periods = [1, 5, 15, 30, 60];

    const FileAttributes Unavailable = FileAttributes.Hidden | FileAttributes.Offline | (FileAttributes)0x40000 | (FileAttributes)0x400000;
    const string OrientationQuery = "/app1/ifd/{ushort=274}";
    static readonly string[] Extensions = [".jpg", ".jpeg", ".png", ".bmp", ".webp", ".gif"];

    public static string DefaultFolder() => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);

    public static DateTime NextTurn(DateTime shownAt, int choice) => shownAt.AddMinutes(Periods[Math.Clamp(choice, 0, Periods.Length - 1)]);

    public static bool Due(DateTime now, DateTime shownAt, int choice) => now >= NextTurn(shownAt, choice);

    public static bool Wanted(string name) => Extensions.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase);

    public static bool Skipped(FileAttributes attributes) =>
        (attributes & Unavailable) != 0;

    public static List<string> Files(string folder)
    {
        var files = new List<string>();
        var pending = new Queue<(string Dir, int Depth)>();
        pending.Enqueue((folder, 0));
        while (pending.Count > 0 && files.Count < MaxFiles)
        {
            var (dir, depth) = pending.Dequeue();
            FileSystemInfo[] entries;
            try { entries = new DirectoryInfo(dir).GetFileSystemInfos(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { continue; }
            foreach (var entry in entries)
            {
                if (files.Count >= MaxFiles) break;
                if (Skipped(entry.Attributes)) continue;
                if (entry is DirectoryInfo)
                {
                    if (depth < MaxDepth && entry.LinkTarget is null) pending.Enqueue((entry.FullName, depth + 1));
                }
                else if (Wanted(entry.Name)) files.Add(entry.FullName);
            }
        }
        return files;
    }

    public static BitmapSource? Load(string path)
    {
        try
        {
            var (orientation, width, height) = Header(path);
            using var stream = File.OpenRead(path);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            if (Math.Max(width, height) > Size)
            {
                if (width >= height) image.DecodePixelWidth = Size;
                else image.DecodePixelHeight = Size;
            }
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return Upright(image, orientation);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or FileFormatException or COMException or InvalidOperationException or OverflowException) { return null; }
    }

    public static (bool Flip, int Angle) Turn(int orientation) => orientation switch
    {
        2 => (true, 0),
        3 => (false, 180),
        4 => (true, 180),
        5 => (true, 270),
        6 => (false, 90),
        7 => (true, 90),
        8 => (false, 270),
        _ => (false, 0)
    };

    static (int Orientation, int Width, int Height) Header(string path)
    {
        using var stream = File.OpenRead(path);
        var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0];
        return (Orientation(frame), frame.PixelWidth, frame.PixelHeight);
    }

    static int Orientation(BitmapFrame frame)
    {
        try { return frame.Metadata is BitmapMetadata meta && meta.GetQuery(OrientationQuery) is ushort value ? value : 1; }
        catch (Exception e) when (e is IOException or NotSupportedException or ArgumentException or InvalidOperationException or COMException) { return 1; }
    }

    static BitmapSource Upright(BitmapSource image, int orientation)
    {
        var (flip, angle) = Turn(orientation);
        if (!flip && angle == 0) return image;
        var group = new TransformGroup();
        if (flip) group.Children.Add(new ScaleTransform(-1, 1));
        if (angle != 0) group.Children.Add(new RotateTransform(angle));
        var turned = new TransformedBitmap(image, group);
        turned.Freeze();
        return turned;
    }
}

public sealed class PhotoDeck
{
    readonly Random random;
    string[] order = [];
    int index = -1;

    public PhotoDeck(IEnumerable<string> files, Random random)
    {
        this.random = random;
        Refill(files);
    }

    public int Count => order.Length;

    public bool PassDone => index + 1 >= order.Length;

    public void Refill(IEnumerable<string> files)
    {
        var last = index >= 0 ? order[index] : null;
        order = [.. files];
        random.Shuffle(order);
        if (order.Length > 1 && order[0] == last) (order[0], order[^1]) = (order[^1], order[0]);
        index = -1;
    }

    public string? Next()
    {
        if (order.Length == 0) return null;
        if (PassDone) Refill(order);
        return order[++index];
    }

    public string? Previous()
    {
        if (order.Length == 0) return null;
        index = index <= 0 ? order.Length - 1 : index - 1;
        return order[index];
    }
}
