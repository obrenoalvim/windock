using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;

namespace WinDock.Services;

public sealed record MediaInfo(string Title, string Artist, string? AppId, bool Playing, ImageSource? Cover, bool CanPrevious, bool CanNext, Session Session);

public sealed class CoverCache
{
    readonly Dictionary<string, Task<ImageSource?>> covers = [];

    public async Task<ImageSource?> Get(string track, Func<Task<ImageSource?>> load)
    {
        if (!covers.TryGetValue(track, out var task))
        {
            if (covers.Count > 8) covers.Clear();
            covers[track] = task = load();
        }
        try { return await task; }
        finally
        {
            if ((!task.IsCompletedSuccessfully || task.Result is null) && covers.GetValueOrDefault(track) == task) covers.Remove(track);
        }
    }

    public void Clear() => covers.Clear();
}

public sealed class MediaSessions
{
    readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
    Manager? manager;
    List<Session> sessions = [];
    Task? starting;
    int version;

    public static MediaSessions Shared { get; } = new();

    public MediaInfo? Current { get; private set; }

    public IReadOnlyList<MediaInfo> All { get; private set; } = [];

    public event Action? Changed;

    public void Start() => starting ??= Connect();

    async Task Connect()
    {
        try
        {
            manager = await Manager.RequestAsync();
            manager.CurrentSessionChanged += (_, _) => Later(Follow);
            manager.SessionsChanged += (_, _) => Later(Follow);
            Follow();
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or InvalidOperationException) { }
    }

    void Later(Action action) => dispatcher.BeginInvoke(action);

    void Follow()
    {
        if (manager is null) return;
        List<Session> next;
        try { next = [.. manager.GetSessions()]; }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or InvalidOperationException) { return; }
        foreach (var gone in sessions.Where(s => !next.Contains(s)))
        {
            gone.MediaPropertiesChanged -= OnPropertiesChanged;
            gone.PlaybackInfoChanged -= OnSessionChanged;
        }
        foreach (var added in next.Where(s => !sessions.Contains(s)))
        {
            added.MediaPropertiesChanged += OnPropertiesChanged;
            added.PlaybackInfoChanged += OnSessionChanged;
        }
        sessions = next;
        _ = Refresh();
    }

    void OnSessionChanged(Session sender, object args) => Later(() => _ = Refresh());

    void OnPropertiesChanged(Session sender, object args) => Later(() =>
    {
        Covers.Clear();
        _ = Refresh();
    });

    static readonly CoverCache Covers = new();

    async Task Refresh()
    {
        var mine = ++version;
        var all = new List<MediaInfo>();
        foreach (var s in sessions)
            if (await Read(s) is { } info) all.Add(info);
        Session? current = null;
        try { current = manager?.GetCurrentSession(); }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or InvalidOperationException) { }
        if (mine != version) return;
        All = all;
        Current = all.FirstOrDefault(i => ReferenceEquals(i.Session, current)) ?? all.FirstOrDefault(i => i.Playing) ?? all.FirstOrDefault();
        Changed?.Invoke();
    }

    static async Task<MediaInfo?> Read(Session s)
    {
        try
        {
            var props = await s.TryGetMediaPropertiesAsync();
            var playback = s.GetPlaybackInfo();
            var title = props.Title?.Trim() ?? "";
            if (title.Length == 0) return null;
            var key = $"{s.SourceAppUserModelId}|{title}|{props.Artist}|{props.AlbumTitle}";
            var cover = await Covers.Get(key, () => props.Thumbnail is { } thumb ? Cover(thumb) : Task.FromResult<ImageSource?>(null));
            return new MediaInfo(title, (props.Artist ?? props.AlbumArtist ?? "").Trim(), s.SourceAppUserModelId,
                playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing, cover,
                playback.Controls.IsPreviousEnabled, playback.Controls.IsNextEnabled, s);
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or InvalidOperationException or UnauthorizedAccessException) { return null; }
    }

    static async Task<ImageSource?> Cover(Windows.Storage.Streams.IRandomAccessStreamReference reference)
    {
        try
        {
            using var stream = await reference.OpenReadAsync();
            using var source = stream.AsStreamForRead();
            var memory = new MemoryStream();
            await source.CopyToAsync(memory);
            memory.Position = 0;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 160;
            image.StreamSource = memory;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or IOException or NotSupportedException or InvalidOperationException) { return null; }
    }

    public static double Progress(MediaInfo? media)
    {
        if (media?.Session is not { } s) return -1;
        try
        {
            var t = s.GetTimelineProperties();
            return Fraction(t.StartTime, t.EndTime, t.Position, t.LastUpdatedTime, media.Playing, DateTimeOffset.Now);
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or InvalidOperationException) { return -1; }
    }

    public static double Fraction(TimeSpan start, TimeSpan end, TimeSpan position, DateTimeOffset updated, bool playing, DateTimeOffset now)
    {
        var length = (end - start).TotalSeconds;
        if (length <= 0) return -1;
        var at = (position - start).TotalSeconds;
        if (playing && updated.Year > 2000 && now > updated) at += (now - updated).TotalSeconds;
        return Math.Clamp(at / length, 0, 1);
    }

    public static TimeSpan? Position(MediaInfo? media)
    {
        if (media?.Session is not { } s) return null;
        try
        {
            var t = s.GetTimelineProperties();
            var at = t.Position - t.StartTime;
            var now = DateTimeOffset.Now;
            if (media.Playing && t.LastUpdatedTime.Year > 2000 && now > t.LastUpdatedTime) at += now - t.LastUpdatedTime;
            return at;
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or InvalidOperationException) { return null; }
    }

    public static double Length(MediaInfo? media)
    {
        if (media?.Session is not { } s) return 0;
        try
        {
            var t = s.GetTimelineProperties();
            return Math.Max(0, (t.EndTime - t.StartTime).TotalSeconds);
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or InvalidOperationException) { return 0; }
    }

    public async Task Seek(MediaInfo? target, TimeSpan at)
    {
        if ((target ?? Current)?.Session is { } s) await Safe(s.TryChangePlaybackPositionAsync(at.Ticks).AsTask());
    }

    public async Task Toggle(MediaInfo? target = null)
    {
        if ((target ?? Current)?.Session is { } s) await Safe(s.TryTogglePlayPauseAsync().AsTask());
    }

    public async Task Next(MediaInfo? target = null)
    {
        if ((target ?? Current)?.Session is { } s) await Safe(s.TrySkipNextAsync().AsTask());
    }

    public async Task Previous(MediaInfo? target = null)
    {
        if ((target ?? Current)?.Session is { } s) await Safe(s.TrySkipPreviousAsync().AsTask());
    }

    static async Task Safe(Task<bool> action)
    {
        try { await action; }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or InvalidOperationException) { }
    }
}
