using System.Diagnostics;
using System.Net.Http;

namespace WinDock.Services;

public enum UptimeState { Up, Error, Down, Offline }

public enum UptimeFailure { None, Timeout, NoName, Certificate, NoReply }

public sealed record UptimeProbe(int? Status, int Ms, UptimeFailure Failure, bool Offline);

public sealed record UptimeCheck(DateTime At, UptimeState State, int Ms, int? Status, UptimeFailure Failure);

public sealed record UptimeEvent(int Id, bool Fell);

public sealed class UptimeMonitor(string address, Func<string, Task<UptimeProbe>> probe)
{
    readonly List<UptimeCheck> history = [];
    bool busy;
    bool retrying;
    DateTime due = DateTime.MinValue;
    DateTime manual = DateTime.MinValue;
    int events;
    int told;

    public event Action? Updated;

    public string Address { get; } = address;
    public UptimeState? State { get; private set; }
    public UptimeCheck? Last { get; private set; }
    public DateTime Since { get; private set; }
    public UptimeEvent? Latest { get; private set; }
    public IReadOnlyList<UptimeCheck> History => history;
    public DateTime Due => busy ? DateTime.MaxValue : due;

    public void Tick(DateTime now)
    {
        if (busy || now < due) return;
        busy = true;
        _ = Check(now);
    }

    public bool Refresh(DateTime now)
    {
        if (now < manual + Uptime.Cooldown) return false;
        manual = due = now;
        return true;
    }

    public bool Claim(UptimeEvent e)
    {
        if (e.Id <= told) return false;
        told = e.Id;
        return true;
    }

    async Task Check(DateTime now)
    {
        try
        {
            Apply(now, await probe(Address));
        }
        finally
        {
            busy = false;
            Updated?.Invoke();
        }
    }

    void Apply(DateTime now, UptimeProbe result)
    {
        if (result.Offline)
        {
            if (State != UptimeState.Offline) Since = now;
            State = UptimeState.Offline;
            retrying = false;
            due = now + Uptime.Every;
            return;
        }
        if (result.Status is null && !retrying)
        {
            retrying = true;
            due = now + Uptime.Retry;
            return;
        }
        retrying = false;
        due = now + Uptime.Every;
        Record(now, result.Status is { } code
            ? new UptimeCheck(now, Uptime.Classify(code), result.Ms, code, UptimeFailure.None)
            : new UptimeCheck(now, UptimeState.Down, result.Ms, null, result.Failure));
    }

    void Record(DateTime now, UptimeCheck check)
    {
        var previous = Last?.State;
        if (State != check.State) Since = now;
        Last = check;
        State = check.State;
        history.Add(check);
        if (history.Count > Uptime.Kept) history.RemoveAt(0);
        if (Uptime.Crossing(previous, check.State) is { } fell) Latest = new UptimeEvent(++events, fell);
    }
}

public static class Uptime
{
    public const int MaxAddress = 2000;
    public const int Kept = 20;
    public const int MaxRedirects = 5;
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan Retry = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(5);
    static readonly TimeSpan Limit = TimeSpan.FromSeconds(8);

    static readonly Dictionary<string, UptimeMonitor> Monitors = [];
    static readonly HttpClient Http = new(new SocketsHttpHandler { MaxAutomaticRedirections = MaxRedirects }) { Timeout = Limit };

    public static UptimeMonitor For(string address)
    {
        if (!Monitors.TryGetValue(address, out var monitor)) Monitors[address] = monitor = new UptimeMonitor(address, Send);
        return monitor;
    }

    public static string? Address(string? text)
    {
        var address = (text ?? "").Trim();
        if (address.Length is 0 or > MaxAddress || address.Any(c => char.IsWhiteSpace(c) || char.IsControl(c))) return null;
        return Uri.TryCreate(address, UriKind.Absolute, out var uri)
            && uri.Scheme is ("http" or "https") && uri.Host.Length > 0 && uri.UserInfo.Length == 0
            ? address
            : null;
    }

    public static string Name(string? label, string address)
    {
        var clean = Counters.Clean(label);
        return clean.Length > 0 ? clean : new Uri(address).Host;
    }

    public static UptimeState Classify(int status) => status is >= 200 and < 400 ? UptimeState.Up : UptimeState.Error;

    public static bool? Crossing(UptimeState? previous, UptimeState current) => (previous, current) switch
    {
        (UptimeState.Up or UptimeState.Error, UptimeState.Down) => true,
        (UptimeState.Down, UptimeState.Up or UptimeState.Error) => false,
        _ => null
    };

    public static UptimeFailure Failure(Exception e) => e switch
    {
        TaskCanceledException => UptimeFailure.Timeout,
        HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError } => UptimeFailure.NoName,
        HttpRequestException { HttpRequestError: HttpRequestError.SecureConnectionError } => UptimeFailure.Certificate,
        _ => UptimeFailure.NoReply
    };

    static async Task<UptimeProbe> Send(string address)
    {
        var watch = Stopwatch.StartNew();
        try
        {
            using var response = await Http.SendAsync(new HttpRequestMessage(HttpMethod.Get, address), HttpCompletionOption.ResponseHeadersRead);
            return new UptimeProbe((int)response.StatusCode, (int)watch.ElapsedMilliseconds, UptimeFailure.None, false);
        }
        catch (Exception e)
        {
            var online = await Task.Run(() => NetworkStatus.Read().Internet);
            return new UptimeProbe(null, (int)watch.ElapsedMilliseconds, Failure(e), !online);
        }
    }
}
