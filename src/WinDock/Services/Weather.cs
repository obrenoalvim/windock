using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using Windows.Devices.Geolocation;

namespace WinDock.Services;

public enum WeatherStatus { Loading, Ok, NoPlace, NotFound, Offline, Limited }

public sealed record WeatherHour(DateTime Time, double Temp, int Code, bool Day, int? Rain);

public sealed record WeatherDay(double? High, double? Low, int? Code);

public sealed record WeatherReport(string Place, double Temp, double? Feels, int Code, bool Day, double? High, double? Low,
    int? Humidity, double? Wind, IReadOnlyList<WeatherHour> Hours, WeatherDay Tomorrow, DateTime FetchedAt, DateTime CityNow)
{
    public WeatherHour? RainHour => Hours.FirstOrDefault(h => h.Rain >= Weather.RainAlert);

    public WeatherReport Ahead(DateTime local)
    {
        var at = CityNow + (local - FetchedAt);
        return this with { Hours = Hours.Where(h => h.Time > at).ToList() };
    }
}

public sealed class Weather
{
    public const int RainShown = 10;
    public const int RainAlert = 50;
    public static readonly TimeSpan Fresh = TimeSpan.FromMinutes(10);
    static readonly TimeSpan Gap = TimeSpan.FromSeconds(9);
    static readonly TimeSpan Retry = TimeSpan.FromMinutes(2);
    static readonly TimeSpan Limited = TimeSpan.FromHours(1);
    static DateTime nextCall = DateTime.MinValue;
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    Task? running;
    DateTime lastTry = DateTime.MinValue;
    string? place;
    (double Lat, double Lon, string Name)? spot;

    WeatherReport? last;
    public WeatherReport? Last => last?.Ahead(DateTime.Now);
    public WeatherStatus Status { get; private set; } = WeatherStatus.Loading;
    public string? Place => place;

    public event Action? Updated;

    public DateTime Due => running is not null ? DateTime.MaxValue
        : new[] { nextCall, lastTry + (Status == WeatherStatus.Ok ? Fresh : Retry) }.Max();

    public static bool RegionUsesFahrenheit => !RegionInfo.CurrentRegion.IsMetric;

    public bool Fahrenheit { get; set; }

    public string Show(double celsius) => Degrees(Fahrenheit ? celsius * 9 / 5 + 32 : celsius);

    public string Speed(double kmh) => Fahrenheit ? $"{(int)Math.Round(kmh * 0.621371)} mph" : $"{(int)Math.Round(kmh)} km/h";

    public void Tick(DateTime now, string? city)
    {
        city = string.IsNullOrWhiteSpace(city) ? null : city.Trim();
        if (city != place)
        {
            place = city;
            spot = null;
            last = null;
            Status = WeatherStatus.Loading;
            lastTry = DateTime.MinValue;
        }
        if (running is not null || now < nextCall || now - lastTry < (Status == WeatherStatus.Ok ? Fresh : Retry)) return;
        running = Fetch(now);
    }

    public bool Refresh(DateTime now)
    {
        if (running is not null || now < nextCall) return false;
        running = Fetch(now);
        return true;
    }

    async Task Fetch(DateTime now)
    {
        lastTry = now;
        nextCall = now + Gap;
        var asked = place;
        try
        {
            var found = spot ?? (asked is null ? await Here() : await Find(asked));
            if (asked != place) return;
            if (found is not { } at)
            {
                Status = asked is null ? WeatherStatus.NoPlace : WeatherStatus.NotFound;
                return;
            }
            spot = at;
            var url = FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={at.Lat:0.####}&longitude={at.Lon:0.####}") +
                "&current=temperature_2m,apparent_temperature,weather_code,is_day,relative_humidity_2m,wind_speed_10m" +
                "&hourly=temperature_2m,weather_code,is_day,precipitation_probability" +
                "&daily=temperature_2m_max,temperature_2m_min,weather_code&forecast_days=2&timezone=auto";
            var report = Parse(await Http.GetStringAsync(url), at.Name, DateTime.Now);
            if (asked != place) return;
            last = report ?? last;
            Status = report is null ? WeatherStatus.Offline : WeatherStatus.Ok;
        }
        catch (HttpRequestException e) when (e.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
        {
            nextCall = DateTime.Now + Limited;
            Status = WeatherStatus.Limited;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or JsonException)
        {
            Status = WeatherStatus.Offline;
        }
        finally
        {
            running = null;
            Updated?.Invoke();
        }
    }

    static async Task<(double, double, string)?> Find(string city)
    {
        var url = $"https://geocoding-api.open-meteo.com/v1/search?count=1&format=json&language={Loc.Instance.Language}&name={Uri.EscapeDataString(city)}";
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(url));
        if (!doc.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0) return null;
        var first = results[0];
        return (first.GetProperty("latitude").GetDouble(), first.GetProperty("longitude").GetDouble(),
            first.TryGetProperty("name", out var name) ? name.GetString() ?? city : city);
    }

    static async Task<(double, double, string)?> Here()
    {
        try
        {
            if (await Geolocator.RequestAccessAsync() != GeolocationAccessStatus.Allowed) return null;
            var position = await new Geolocator { DesiredAccuracy = PositionAccuracy.Default }
                .GetGeopositionAsync(TimeSpan.FromMinutes(30), TimeSpan.FromSeconds(10));
            var point = position.Coordinate.Point.Position;
            return (point.Latitude, point.Longitude, Loc.T("weatherHere"));
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or InvalidOperationException or TaskCanceledException)
        {
            return null;
        }
    }

    public static WeatherReport? Parse(string json, string place, DateTime fetchedAt)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!root.TryGetProperty("current", out var current)) return null;
        try
        {
            var now = Time(current.GetProperty("time"));
            var hourly = root.GetProperty("hourly");
            var times = hourly.GetProperty("time");
            var temps = hourly.GetProperty("temperature_2m");
            var codes = hourly.GetProperty("weather_code");
            var days = Field(hourly, "is_day");
            var rains = Field(hourly, "precipitation_probability");
            var hours = new List<WeatherHour>();
            for (var i = 0; i < times.GetArrayLength() && hours.Count < 12; i++)
            {
                var t = Time(times[i]);
                if (t <= now || temps[i].ValueKind != JsonValueKind.Number || codes[i].ValueKind != JsonValueKind.Number) continue;
                hours.Add(new WeatherHour(t, temps[i].GetDouble(), codes[i].GetInt32(), Num(At(days, i)) != 0, (int?)Num(At(rains, i))));
            }
            var daily = root.GetProperty("daily");
            var max = Field(daily, "temperature_2m_max");
            var min = Field(daily, "temperature_2m_min");
            var dailyCodes = Field(daily, "weather_code");
            return new WeatherReport(place,
                current.GetProperty("temperature_2m").GetDouble(),
                Num(Field(current, "apparent_temperature")),
                current.GetProperty("weather_code").GetInt32(),
                current.GetProperty("is_day").GetInt32() == 1,
                Num(At(max, 0)), Num(At(min, 0)),
                (int?)Num(Field(current, "relative_humidity_2m")),
                Num(Field(current, "wind_speed_10m")),
                hours,
                new WeatherDay(Num(At(max, 1)), Num(At(min, 1)), (int?)Num(At(dailyCodes, 1))),
                fetchedAt, now);
        }
        catch (Exception e) when (e is KeyNotFoundException or InvalidOperationException or FormatException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    static DateTime Time(JsonElement e) => DateTime.Parse(e.GetString()!, CultureInfo.InvariantCulture);

    static JsonElement Field(JsonElement obj, string name) => obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var v) ? v : default;

    static JsonElement At(JsonElement array, int i) => array.ValueKind == JsonValueKind.Array && i < array.GetArrayLength() ? array[i] : default;

    static double? Num(JsonElement e) => e.ValueKind == JsonValueKind.Number ? e.GetDouble() : null;

    public static string Hour(DateTime time) =>
        Loc.Instance.Language == Loc.Portuguese ? $"{time:HH}h" : time.ToString("h tt", CultureInfo.InvariantCulture);

    public static string? RainNote(WeatherReport report) =>
        report.RainHour is { Rain: { } chance } hour ? Loc.F("weatherRainAt", Hour(hour.Time), chance) : null;

    public static (string Glyph, string Key) Describe(int code, bool day) => code switch
    {
        0 => (day ? "☀" : "\U0001F319", "weatherClear"),
        1 or 2 => (day ? "⛅" : "\U0001F319", "weatherPartly"),
        3 => ("☁", "weatherCloudy"),
        45 or 48 => ("\U0001F32B", "weatherFog"),
        >= 51 and <= 57 => ("\U0001F327", "weatherDrizzle"),
        >= 61 and <= 67 => ("\U0001F327", "weatherRain"),
        (>= 71 and <= 77) or 85 or 86 => ("❄", "weatherSnow"),
        >= 80 and <= 82 => ("\U0001F326", "weatherShowers"),
        >= 95 => ("⛈", "weatherStorm"),
        _ => ("☁", "weatherCloudy")
    };

    public static string Degrees(double t) => $"{(int)Math.Round(t)}°";
}
