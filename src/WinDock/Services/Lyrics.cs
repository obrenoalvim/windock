using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WinDock.Services;

public sealed record LyricLine(double? Seconds, string Text);

public enum LyricsState { Ok, NotFound, Offline }

public sealed record LyricsResult(LyricsState State, IReadOnlyList<LyricLine> Lines)
{
    public bool Synced => Lines.Any(l => l.Seconds is not null);
}

public sealed class Lyrics
{
    const string Api = "https://lrclib.net/api";
    const int MaxBytes = 500 * 1024;
    const int MaxCached = 100;
    const double Tolerance = 5;
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(8);
    public static readonly TimeSpan Retry = TimeSpan.FromSeconds(15);
    static readonly Regex Tag = new(@"\[(\d{1,3}):(\d{1,2})(?:[.:](\d{1,3}))?\]");
    static readonly Regex Offset = new(@"^\[offset:\s*([+-]?\d+)\]", RegexOptions.Multiline);
    static readonly Regex Meta = new(@"^\[[a-zA-Z]+:.*\]$");
    static readonly Regex Noise = new(@"\s*[\(\[][^\)\]]*(?<![a-z])(official|lyrics?|letra|video|audio|clipe|hd|4k|remaster|visualizer|feat|ft|featuring)(?![a-z])[^\)\]]*[\)\]]", RegexOptions.IgnoreCase);
    static readonly Regex Feat = new(@"\s+(feat|ft|featuring)\.?\s.*$", RegexOptions.IgnoreCase);
    public static Lyrics Shared { get; } = new(new SocketsHttpHandler());

    readonly HttpClient http;
    readonly TimeSpan limit;
    readonly Dictionary<string, LyricsResult> done = [];
    readonly Dictionary<string, Task<LyricsResult>> running = [];

    public Lyrics(HttpMessageHandler handler, TimeSpan? limit = null)
    {
        this.limit = limit ?? Limit;
        http = new HttpClient(handler);
        http.DefaultRequestHeaders.UserAgent.ParseAdd("WinDock");
    }

    public async Task<LyricsResult> Get(string title, string artist, double seconds)
    {
        if (title.Length == 0) return new LyricsResult(LyricsState.NotFound, []);
        var key = $"{artist}|{title}|{Math.Round(seconds)}";
        if (done.TryGetValue(key, out var known)) return known;
        if (running.TryGetValue(key, out var pending)) return await pending;
        var task = Fetch(title, artist, seconds);
        running[key] = task;
        try
        {
            var result = await task;
            if (result.State != LyricsState.Offline)
            {
                if (done.Count >= MaxCached) done.Clear();
                done[key] = result;
            }
            return result;
        }
        finally
        {
            running.Remove(key);
        }
    }

    async Task<LyricsResult> Fetch(string title, string artist, double seconds)
    {
        try
        {
            if (artist.Length > 0 && seconds > 0)
            {
                var exact = await Read($"{Api}/get?track_name={Uri.EscapeDataString(title)}&artist_name={Uri.EscapeDataString(artist)}&duration={Math.Round(seconds)}");
                if (Pick(exact, seconds, false) is { } got) return got;
            }
            var by = $"track_name={Uri.EscapeDataString(Clean(title))}" + (artist.Length > 0 ? $"&artist_name={Uri.EscapeDataString(artist)}" : "");
            if (Pick(await Read($"{Api}/search?{by}"), seconds, artist.Length == 0) is { } hit) return hit;
            if (title.Contains(" - ") && Pick(await Read($"{Api}/search?q={Uri.EscapeDataString(Clean(title).Replace(" - ", " "))}"), seconds, true) is { } loose) return loose;
            return new LyricsResult(LyricsState.NotFound, []);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException or JsonException or InvalidDataException or InvalidOperationException)
        {
            return new LyricsResult(LyricsState.Offline, []);
        }
    }

    async Task<List<Candidate>> Read(string url)
    {
        using var timeout = new CancellationTokenSource(limit);
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        if (response.StatusCode == HttpStatusCode.NotFound) return [];
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
        using var body = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, timeout.Token)) > 0)
        {
            body.Write(chunk, 0, read);
            if (body.Length > MaxBytes) throw new InvalidDataException();
        }
        using var doc = JsonDocument.Parse(body.GetBuffer().AsMemory(0, (int)body.Length));
        var root = doc.RootElement;
        if (root.ValueKind == JsonValueKind.Object) return [Candidate.From(root)];
        if (root.ValueKind == JsonValueKind.Array) return [.. root.EnumerateArray().Select(Candidate.From)];
        return [];
    }

    static LyricsResult? Pick(IReadOnlyList<Candidate> list, double seconds, bool strict)
    {
        var usable = list.Where(c => c.Synced is not null || c.Plain is not null).ToList();
        bool Near(Candidate c) => seconds <= 0 || c.Duration <= 0 ? !strict : Math.Abs(c.Duration - seconds) <= Tolerance;
        var near = usable.Where(Near).ToList();
        if (near.FirstOrDefault(c => c.Synced is not null) is { Synced: { } timed } && Parse(timed) is { Count: > 0 } synced)
            return new LyricsResult(LyricsState.Ok, synced);
        foreach (var c in strict ? near : near.Concat(usable.Except(near)))
        {
            var lines = Parse(c.Synced ?? c.Plain!);
            if (!Near(c)) lines = Plain(lines);
            if (lines.Count > 0) return new LyricsResult(LyricsState.Ok, lines);
        }
        return null;
    }

    static IReadOnlyList<LyricLine> Plain(IReadOnlyList<LyricLine> lines) => lines.Select(l => l with { Seconds = null }).ToList();

    static string Clean(string title)
    {
        var clean = Feat.Replace(Noise.Replace(title, ""), "").Trim();
        return clean.Length > 0 ? clean : title;
    }

    public static IReadOnlyList<LyricLine> Parse(string text)
    {
        var offset = Offset.Match(text) is { Success: true } o && int.TryParse(o.Groups[1].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var ms) ? ms / 1000.0 : 0;
        var synced = Tag.IsMatch(text);
        var lines = new List<LyricLine>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (Meta.IsMatch(line)) continue;
            var stamps = Tag.Matches(line);
            var words = Tag.Replace(line, "").Trim();
            if (stamps.Count == 0)
            {
                if (!synced && words.Length > 0) lines.Add(new LyricLine(null, words));
                continue;
            }
            if (words.Length == 0) words = "♪";
            foreach (Match stamp in stamps) lines.Add(new LyricLine(Math.Max(0, Seconds(stamp) - offset), words));
        }
        return synced ? lines.OrderBy(l => l.Seconds).ToList() : lines;
    }

    static double Seconds(Match m)
    {
        var fraction = m.Groups[3].Success ? int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) / Math.Pow(10, m.Groups[3].Length) : 0;
        return int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 60 + int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) + fraction;
    }

    public static bool LengthArrived(double asked, double now) => now > 0 && Math.Abs(now - asked) > Tolerance;

    public static int LineAt(IReadOnlyList<LyricLine> lines, double seconds)
    {
        var index = -1;
        for (var i = 0; i < lines.Count && lines[i].Seconds is { } at && at <= seconds; i++) index = i;
        return index;
    }

    sealed record Candidate(double Duration, string? Synced, string? Plain)
    {
        public static Candidate From(JsonElement e) => new(
            e.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number ? d.GetDouble() : 0,
            Text(e, "syncedLyrics"), Text(e, "plainLyrics"));

        static string? Text(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString()) ? v.GetString() : null;
    }
}
