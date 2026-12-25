using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;

namespace WinDock.Services;

public enum Cs2Verdict { Free, KitOnly, Late, Defusing, Lost }

public sealed record Cs2Bomb(DateTime BlowAt, DateTime? DefuseAt, bool? Kit, bool? Counter)
{
    public const double FuseSeconds = 40;
    public const double KitSeconds = 5;
    public const double BareSeconds = 10;

    public TimeSpan Left(DateTime now) => BlowAt > now ? BlowAt - now : TimeSpan.Zero;

    public double Slack(DateTime now, double needed) => Left(now).TotalSeconds - needed;

    public double Margin => DefuseAt is { } done ? (BlowAt - done).TotalSeconds : 0;

    public static string Signed(double seconds) =>
        seconds >= 0 ? $"+{Math.Floor(seconds):0}s" : $"−{Math.Ceiling(-seconds):0}s";

    public bool WithoutKit => Counter == true && Kit == false;

    public Cs2Verdict Verdict(DateTime now)
    {
        if (DefuseAt is { } done) return done < BlowAt ? Cs2Verdict.Defusing : Cs2Verdict.Lost;
        var left = Left(now).TotalSeconds;
        return left > BareSeconds ? Cs2Verdict.Free : left > KitSeconds ? Cs2Verdict.KitOnly : Cs2Verdict.Late;
    }

    public double Deadline(DateTime now) => Verdict(now) switch
    {
        Cs2Verdict.Free => Slack(now, BareSeconds),
        Cs2Verdict.KitOnly => Slack(now, KitSeconds),
        _ => Left(now).TotalSeconds
    };
}

public sealed record Cs2Match(string Map, int Round, int Ct, int T);

public sealed class Cs2Gsi
{
    public const int Port = 38541;
    public const string Token = "windock-cs2";
    public const string AppId = "730";
    const string CfgName = "gamestate_integration_windock.cfg";
    const int MaxBody = 1 << 20;
    static readonly TimeSpan Grace = TimeSpan.FromSeconds(3);
    static readonly TimeSpan Silence = TimeSpan.FromSeconds(30);

    public static Cs2Gsi Shared { get; } = new();

    HttpListener? listener;
    DateTime? seen;

    public Cs2Bomb? Bomb { get; private set; }

    public Cs2Match? Match { get; private set; }

    public bool Linked { get; private set; }

    public bool Present => Linked || Bomb is not null;

    public event Action? Changed;

    public static string Config => $$"""
        "WinDock"
        {
            "uri" "http://127.0.0.1:{{Port}}"
            "timeout" "1.0"
            "buffer" "0.1"
            "throttle" "0.1"
            "heartbeat" "10.0"
            "auth" { "token" "{{Token}}" }
            "data"
            {
                "provider" "1"
                "map" "1"
                "round" "1"
                "player_id" "1"
                "player_state" "1"
                "phase_countdowns" "1"
            }
        }
        """;

    public static string? CfgPath() =>
        GameLibraries.SteamInstallPath(AppId) is { } root ? Path.Combine(root, "game", "csgo", "cfg", CfgName) : null;

    public static Cs2Bomb? Read(string json, DateTime now, Cs2Bomb? before, out bool authentic)
    {
        authentic = false;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (Text(root, "auth", "token") != Token) return before;
            authentic = true;
            if (Text(root, "round", "bomb") != "planted") return null;

            var phase = Text(root, "phase_countdowns", "phase");
            var ends = Seconds(root);
            var blow = phase == "bomb" && ends is { } fuse ? now.AddSeconds(fuse)
                : before?.BlowAt ?? now.AddSeconds(Cs2Bomb.FuseSeconds);
            var defuse = phase == "defuse" && ends is { } left ? now.AddSeconds(left) : (DateTime?)null;
            var team = Text(root, "player", "team");
            return new Cs2Bomb(blow, defuse, Flag(root, "player", "state", "defusekit"), team is null ? null : team == "CT");
        }
        catch (JsonException) { return before; }
    }

    public static Cs2Match? ReadMatch(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            return Text(root, "map", "name") is { } map
                ? new Cs2Match(map, Number(root, "map", "round") ?? 0, Number(root, "map", "team_ct", "score") ?? 0, Number(root, "map", "team_t", "score") ?? 0)
                : null;
        }
        catch (JsonException) { return null; }
    }

    static int? Number(JsonElement root, params string[] path) =>
        Dig(root, path) is { ValueKind: JsonValueKind.Number } value && value.TryGetInt32(out var number) ? number : null;

    static JsonElement? Dig(JsonElement at, params string[] path)
    {
        foreach (var name in path)
        {
            if (at.ValueKind != JsonValueKind.Object || !at.TryGetProperty(name, out at)) return null;
        }
        return at;
    }

    static string? Text(JsonElement root, params string[] path) =>
        Dig(root, path) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

    static bool? Flag(JsonElement root, params string[] path) =>
        Dig(root, path) is { ValueKind: JsonValueKind.True or JsonValueKind.False } value ? value.GetBoolean() : null;

    static double? Seconds(JsonElement root) => Dig(root, "phase_countdowns", "phase_ends_in") switch
    {
        { ValueKind: JsonValueKind.String } text when double.TryParse(text.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var s) => s,
        { ValueKind: JsonValueKind.Number } number => number.GetDouble(),
        _ => null
    };

    public bool Install()
    {
        if (CfgPath() is not { } path) return false;
        try
        {
            if (File.Exists(path) && File.ReadAllText(path) == Config) return true;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, Config);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    public void Start()
    {
        if (listener is not null) return;
        Install();
        var next = new HttpListener();
        next.Prefixes.Add($"http://127.0.0.1:{Port}/");
        try { next.Start(); }
        catch (HttpListenerException) { return; }
        listener = next;
        _ = Listen(next);
    }

    async Task Listen(HttpListener on)
    {
        while (on.IsListening)
        {
            HttpListenerContext context;
            try { context = await on.GetContextAsync(); }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException) { return; }
            var body = await Body(context.Request);
            context.Response.StatusCode = body is null ? 400 : 200;
            context.Response.Close();
            if (body is not null) System.Windows.Application.Current?.Dispatcher.BeginInvoke(() => Apply(body));
        }
    }

    static async Task<string?> Body(HttpListenerRequest request)
    {
        if (request.HttpMethod != "POST" || request.ContentLength64 is < 0 or > MaxBody) return null;
        try
        {
            using var reader = new StreamReader(request.InputStream, Encoding.UTF8);
            return await reader.ReadToEndAsync();
        }
        catch (Exception e) when (e is IOException or HttpListenerException) { return null; }
    }

    public void Apply(string json, DateTime? at = null)
    {
        var now = at ?? DateTime.Now;
        var next = Read(json, now, Bomb, out var authentic);
        if (authentic)
        {
            seen = now;
            Match = ReadMatch(json);
        }
        Publish(now, next);
    }

    public void Expire(DateTime now) =>
        Publish(now, Bomb is { } bomb && now <= bomb.BlowAt + Grace && seen is { } at && now - at < Silence ? Bomb : null);

    void Publish(DateTime now, Cs2Bomb? next)
    {
        var linked = seen is { } at && now - at < Silence;
        if (next == Bomb && linked == Linked) return;
        (Bomb, Linked) = (next, linked);
        Changed?.Invoke();
    }
}
