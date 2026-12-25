namespace WinDock.Services;

public sealed record WorldCity(string Key, string Zone);

public static class WorldCities
{
    public static readonly IReadOnlyList<WorldCity> All =
    [
        new("city_newyork", "America/New_York"),
        new("city_losangeles", "America/Los_Angeles"),
        new("city_saopaulo", "America/Sao_Paulo"),
        new("city_london", "Europe/London"),
        new("city_lisbon", "Europe/Lisbon"),
        new("city_paris", "Europe/Paris"),
        new("city_berlin", "Europe/Berlin"),
        new("city_dubai", "Asia/Dubai"),
        new("city_newdelhi", "Asia/Kolkata"),
        new("city_singapore", "Asia/Singapore"),
        new("city_tokyo", "Asia/Tokyo"),
        new("city_sydney", "Australia/Sydney"),
        new("city_utc", "Etc/UTC")
    ];

    public static readonly string[] Keys = [.. All.Select(c => c.Key)];
}
