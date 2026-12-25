using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Windows.Threading;
using WinDock.Models;

namespace WinDock.Services;

public sealed class AppUsage
{
    public const int KeepDays = 7;
    static readonly TimeSpan Gap = TimeSpan.FromSeconds(30);
    static readonly TimeSpan IdleLimit = TimeSpan.FromMinutes(5);
    static readonly TimeSpan FullScreenIdleLimit = TimeSpan.FromHours(2);
    const string Stamp = "yyyy-MM-dd";

    readonly Dictionary<DateOnly, Dictionary<string, double>> days = [];
    string? lastApp;
    DateTime? lastAt;

    public void Add(DateTime now, string? app)
    {
        if (lastAt is { } since && lastApp is not null && now > since && now - since <= Gap) Credit(since, now, lastApp);
        lastAt = now;
        lastApp = app;
        Prune(DateOnly.FromDateTime(now));
    }

    public void Sample(DateTime now, TimeSpan idle, string? app, bool fullScreen = false)
    {
        var limit = fullScreen ? FullScreenIdleLimit : IdleLimit;
        var away = idle > limit;
        Add(away ? now - (idle - limit) : now, away ? null : app);
    }

    public void Pause() => (lastAt, lastApp) = (null, null);

    public double Total(DateOnly day) => days.TryGetValue(day, out var apps) ? apps.Values.Sum() : 0;

    public List<(string App, double Seconds)> Top(DateOnly day, int count) =>
        days.TryGetValue(day, out var apps)
            ? apps.OrderByDescending(p => p.Value).Take(count).Select(p => (p.Key, p.Value)).ToList()
            : [];

    public bool IsEmpty => days.Count == 0;

    public void Clear() => days.Clear();

    public string Serialize() =>
        JsonSerializer.Serialize(days.ToDictionary(p => p.Key.ToString(Stamp, CultureInfo.InvariantCulture), p => p.Value));

    public static AppUsage Parse(string? text, DateOnly today)
    {
        var usage = new AppUsage();
        if (string.IsNullOrWhiteSpace(text)) return usage;
        Dictionary<string, Dictionary<string, double>?>? saved;
        try { saved = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, double>?>>(text); }
        catch (JsonException) { return usage; }
        if (saved is null) return usage;
        foreach (var (stamp, apps) in saved)
        {
            if (apps is null || !DateOnly.TryParseExact(stamp, Stamp, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)) continue;
            if (day < today.AddDays(1 - KeepDays)) continue;
            foreach (var (app, seconds) in apps)
                if (!string.IsNullOrWhiteSpace(app) && double.IsFinite(seconds) && seconds > 0) usage.Bucket(day)[app] = seconds;
        }
        return usage;
    }

    public static string Long(double seconds)
    {
        var minutes = Minutes(seconds);
        return minutes >= 60 ? $"{minutes / 60} h {minutes % 60:00} min" : $"{minutes} min";
    }

    public static string Short(double seconds)
    {
        var minutes = Minutes(seconds);
        return minutes >= 60 ? $"{minutes / 60}h {minutes % 60:00}" : $"{minutes} min";
    }

    static long Minutes(double seconds) => (long)Math.Round(seconds / 60, MidpointRounding.AwayFromZero);

    void Credit(DateTime from, DateTime to, string app)
    {
        while (from < to)
        {
            var next = to < from.Date.AddDays(1) ? to : from.Date.AddDays(1);
            var bucket = Bucket(DateOnly.FromDateTime(from));
            bucket[app] = bucket.GetValueOrDefault(app) + (next - from).TotalSeconds;
            from = next;
        }
    }

    Dictionary<string, double> Bucket(DateOnly day) => days.TryGetValue(day, out var apps) ? apps : (days[day] = []);

    void Prune(DateOnly today)
    {
        var oldest = today.AddDays(1 - KeepDays);
        foreach (var day in days.Keys.Where(d => d < oldest).ToList()) days.Remove(day);
    }
}

public sealed class UsageMeter
{
    static readonly TimeSpan SaveEvery = TimeSpan.FromMinutes(5);

    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(5) };
    int holders;
    bool loaded;
    DateTime saved = DateTime.Now;

    public UsageMeter() => timer.Tick += (_, _) => Sample(DateTime.Now);

    public static UsageMeter Shared { get; } = new();

    public AppUsage Data { get; private set; } = new();

    public event Action? Sampled;

    static string FilePath => Path.Combine(Settings.Dir, "usage.json");

    public void Hold()
    {
        if (holders++ > 0) return;
        Load();
        timer.Start();
    }

    public void Release()
    {
        if (holders == 0 || --holders > 0) return;
        timer.Stop();
        Data.Pause();
        Flush();
    }

    public void Flush()
    {
        saved = DateTime.Now;
        if (!loaded) return;
        try { SafeFile.Write(FilePath, Data.Serialize()); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { App.Log(e); }
    }

    public static string Friendly(string exe)
    {
        try
        {
            foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
            {
                using (process)
                {
                    var description = process.MainModule?.FileVersionInfo.FileDescription;
                    if (!string.IsNullOrWhiteSpace(description)) return description;
                }
            }
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception) { }
        return Path.GetFileNameWithoutExtension(exe);
    }

    void Load()
    {
        if (loaded) return;
        try
        {
            var text = File.Exists(FilePath) ? File.ReadAllText(FilePath) : null;
            Data = AppUsage.Parse(text, DateOnly.FromDateTime(DateTime.Now));
            loaded = true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { App.Log(e); }
    }

    void Sample(DateTime now)
    {
        Data.Sample(now, UserIdle.Elapsed(), Focused(), Native.FullScreenApp());
        if (now - saved >= SaveEvery) Flush();
        Sampled?.Invoke();
    }

    static string? Focused()
    {
        var window = Native.GetForegroundWindow();
        if (window == 0 || Native.ClassOf(window) is "Progman" or "WorkerW" or "Shell_TrayWnd") return null;
        Native.GetWindowThreadProcessId(window, out var pid);
        if (pid == Environment.ProcessId) return null;
        return WindowTracker.ImageOf(window) is { } exe ? Path.GetFileName(exe) : null;
    }
}
