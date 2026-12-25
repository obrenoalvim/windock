using System.Globalization;
using System.Net.Http;
using System.Text.Json;

namespace WinDock.Services;

public sealed record CurrencyQuote(double Rate, double? Previous, DateOnly Date);

public sealed class Currency
{
    public static readonly string[] Codes = ["USD", "EUR", "BRL", "GBP", "JPY", "CAD", "AUD", "CHF", "CNY", "MXN"];

    static readonly TimeSpan Every = TimeSpan.FromHours(3);
    static readonly TimeSpan Retry = TimeSpan.FromMinutes(5);
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    Task? running;
    DateTime lastTry = DateTime.MinValue;
    string? current;

    public CurrencyQuote? Last { get; private set; }
    public bool Failed { get; private set; }

    public event Action? Updated;

    public DateTime Due => running is not null ? DateTime.MaxValue : lastTry + (Failed ? Retry : Every);

    public static string AutoTarget(string regionCurrency) => Array.IndexOf(Codes, regionCurrency) >= 0 ? regionCurrency : "EUR";

    public void Tick(DateTime now, string from, string to)
    {
        var key = $"{from}/{to}";
        if (key != current)
        {
            current = key;
            Last = null;
            Failed = false;
            lastTry = DateTime.MinValue;
        }
        if (from == to)
        {
            Last = new CurrencyQuote(1, 1, DateOnly.FromDateTime(now));
            lastTry = now;
            return;
        }
        if (now < Due) return;
        running = Fetch(now, from, to, key);
    }

    async Task Fetch(DateTime now, string from, string to, string key)
    {
        lastTry = now;
        try
        {
            var url = FormattableString.Invariant($"https://api.frankfurter.dev/v1/{now.AddDays(-10):yyyy-MM-dd}..?base={from}&symbols={to}");
            var quote = Parse(await Http.GetStringAsync(url), to);
            if (key != current) return;
            Last = quote ?? Last;
            Failed = quote is null;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException)
        {
            if (key == current) Failed = true;
        }
        finally
        {
            running = null;
            Updated?.Invoke();
        }
    }

    public static CurrencyQuote? Parse(string json, string to)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("rates", out var rates)) return null;
            var days = rates.EnumerateObject()
                .Where(day => day.Value.TryGetProperty(to, out var rate) && rate.ValueKind == JsonValueKind.Number)
                .OrderByDescending(day => day.Name, StringComparer.Ordinal)
                .ToList();
            if (days.Count == 0) return null;
            return new CurrencyQuote(days[0].Value.GetProperty(to).GetDouble(),
                days.Count > 1 ? days[1].Value.GetProperty(to).GetDouble() : (double?)null,
                DateOnly.Parse(days[0].Name, CultureInfo.InvariantCulture));
        }
        catch (Exception e) when (e is JsonException or FormatException or InvalidOperationException)
        {
            return null;
        }
    }
}
