namespace WinDock.Services;

public static class CalendarMath
{
    public static DateOnly Easter(int year)
    {
        var a = year % 19;
        var b = year / 100;
        var c = year % 100;
        var d = b / 4;
        var e = b % 4;
        var f = (b + 8) / 25;
        var g = (b - f + 1) / 3;
        var h = (19 * a + b - d - g + 15) % 30;
        var i = c / 4;
        var k = c % 4;
        var l = (32 + 2 * e + 2 * i - h - k) % 7;
        var m = (a + 11 * h + 22 * l) / 451;
        var n = h + l - 7 * m + 114;
        return new DateOnly(year, n / 31, n % 31 + 1);
    }

    public static IReadOnlyList<(DateOnly Date, string Key)> Holidays(int year)
    {
        List<(DateOnly Date, string Key)> days =
        [
            (new DateOnly(year, 1, 1), "holidayNewYear"),
            (Easter(year).AddDays(-2), "holidayGoodFriday"),
            (new DateOnly(year, 4, 21), "holidayTiradentes"),
            (new DateOnly(year, 5, 1), "holidayLabor"),
            (new DateOnly(year, 9, 7), "holidayIndependence"),
            (new DateOnly(year, 10, 12), "holidayAparecida"),
            (new DateOnly(year, 11, 2), "holidayAllSouls"),
            (new DateOnly(year, 11, 15), "holidayRepublic"),
            (new DateOnly(year, 12, 25), "holidayChristmas"),
        ];
        if (year >= 2024) days.Add((new DateOnly(year, 11, 20), "holidayAwareness"));
        return [.. days.OrderBy(d => d.Date)];
    }

    public static DateOnly[] Grid(int year, int month, DayOfWeek first)
    {
        var start = new DateOnly(year, month, 1);
        var lead = ((int)start.DayOfWeek - (int)first + 7) % 7;
        var origin = start.AddDays(-lead);
        return [.. Enumerable.Range(0, 42).Select(i => origin.AddDays(i))];
    }
}
