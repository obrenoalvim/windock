using WinDock.Services;

namespace WinDock.Tests;

[Collection("Language")]
public class WeatherTests
{
    const string Full = """
        {
          "current": { "time": "2026-12-23T10:00", "temperature_2m": 25.1, "apparent_temperature": 26.0, "weather_code": 3, "is_day": 1, "relative_humidity_2m": 62, "wind_speed_10m": 14.4 },
          "hourly": {
            "time": ["2026-12-23T11:00", "2026-12-23T12:00", "2026-12-23T17:00"],
            "temperature_2m": [25.5, 26.2, 22.0],
            "weather_code": [1, 61, 63],
            "is_day": [1, 1, 0],
            "precipitation_probability": [5, 20, 70]
          },
          "daily": { "temperature_2m_max": [30.0, 28.4], "temperature_2m_min": [20.0, 19.2], "weather_code": [3, 61] }
        }
        """;

    [Fact]
    public void An_hour_without_a_weather_code_is_left_out_without_failing_the_report()
    {
        const string json = """
            {
              "current": { "time": "2026-12-23T10:00", "temperature_2m": 25.1, "apparent_temperature": 26.0, "weather_code": 3, "is_day": 1 },
              "hourly": {
                "time": ["2026-12-23T11:00", "2026-12-23T12:00"],
                "temperature_2m": [25.5, 26.2],
                "weather_code": [null, 1],
                "is_day": [1, 1]
              },
              "daily": { "temperature_2m_max": [30.0], "temperature_2m_min": [20.0] }
            }
            """;

        var report = Weather.Parse(json, "Lisboa", DateTime.Now);

        Assert.NotNull(report);
        var hour = Assert.Single(report.Hours);
        Assert.Equal(26.2, hour.Temp);
    }

    [Fact]
    public void Humidity_wind_rain_chances_and_tomorrow_are_read()
    {
        var report = Weather.Parse(Full, "Lisboa", DateTime.Now)!;

        Assert.Equal(62, report.Humidity);
        Assert.Equal(14.4, report.Wind);
        Assert.Equal(26.0, report.Feels);
        Assert.Equal(new int?[] { 5, 20, 70 }, report.Hours.Select(h => h.Rain));
        Assert.Equal(new WeatherDay(28.4, 19.2, 61), report.Tomorrow);
    }

    [Fact]
    public void The_first_hour_at_50_percent_or_more_is_the_rain_alert()
    {
        var report = Weather.Parse(Full, "Lisboa", DateTime.Now)!;

        Assert.Equal(17, report.RainHour!.Time.Hour);
        Assert.Null(Weather.Parse(Full.Replace("70]", "49]"), "Lisboa", DateTime.Now)!.RainHour);
    }

    [Fact]
    public void An_hour_that_already_passed_leaves_the_strip_and_the_rain_alert_of_an_old_report()
    {
        var fetched = new DateTime(2026, 12, 23, 10, 0, 0);
        var report = Weather.Parse(Full, "Lisboa", fetched)!;

        Assert.Equal(17, report.Ahead(fetched.AddHours(6)).RainHour!.Time.Hour);
        Assert.Null(report.Ahead(fetched.AddHours(7)).RainHour);
        Assert.Equal(new[] { 17 }, report.Ahead(fetched.AddHours(6)).Hours.Select(h => h.Time.Hour));
    }

    [Fact]
    public void The_rain_alert_reads_in_both_languages()
    {
        var report = Weather.Parse(Full, "Lisboa", DateTime.Now)!;
        try
        {
            Loc.Instance.Set(Loc.Portuguese);
            Assert.Equal("Chuva por volta das 17h (70%)", Weather.RainNote(report));
            Assert.Equal("Umidade 62%", Loc.F("weatherHumidity", "62%"));
            Assert.Equal("Vento 9 mph", Loc.F("weatherWind", "9 mph"));
            Assert.Equal("Amanhã", Loc.T("weatherTomorrow"));
            Loc.Instance.Set(Loc.English);
            Assert.Equal("Rain around 5 PM (70%)", Weather.RainNote(report));
            Assert.Equal("Humidity 62%", Loc.F("weatherHumidity", "62%"));
        }
        finally
        {
            Loc.Instance.Set(Loc.English);
        }
    }

    [Fact]
    public void Null_or_missing_fields_are_left_out_and_the_forecast_still_loads()
    {
        const string json = """
            {
              "current": { "time": "2026-12-23T10:00", "temperature_2m": 25.1, "apparent_temperature": null, "weather_code": 3, "is_day": 1, "relative_humidity_2m": null, "wind_speed_10m": null },
              "hourly": { "time": ["2026-12-23T11:00"], "temperature_2m": [25.5], "weather_code": [1], "is_day": [null] },
              "daily": { "temperature_2m_max": [null, 28.4], "weather_code": [null, 61] }
            }
            """;

        var report = Weather.Parse(json, "Lisboa", DateTime.Now);

        Assert.NotNull(report);
        Assert.Null(report.Feels);
        Assert.Null(report.High);
        Assert.Null(report.Low);
        Assert.Null(report.Humidity);
        Assert.Null(report.Wind);
        Assert.True(Assert.Single(report.Hours).Day);
        Assert.Null(report.Hours[0].Rain);
        Assert.Equal(new WeatherDay(28.4, null, 61), report.Tomorrow);
    }

    [Fact]
    public void Wind_is_shown_in_mph_when_fahrenheit_is_on()
    {
        Assert.Equal("14 km/h", new Weather().Speed(14.4));
        Assert.Equal("9 mph", new Weather { Fahrenheit = true }.Speed(14.4));
    }

    [Theory]
    [InlineData("""{"current":{"time":"2026-12-23T10:00","temperature_2m":25.1,"apparent_temperature":26.0,"weather_code":3,"is_day":1},"hourly":{"time":[],"temperature_2m":[],"weather_code":[]}}""")]
    [InlineData("""{"current":{"time":"2026-12-23T10:00","temperature_2m":null,"apparent_temperature":26.0,"weather_code":3,"is_day":1},"hourly":{"time":[],"temperature_2m":[],"weather_code":[]},"daily":{"temperature_2m_max":[30.0],"temperature_2m_min":[20.0]}}""")]
    [InlineData("""{"current":{"time":"2026-12-23T10:00","temperature_2m":25.1,"apparent_temperature":26.0,"weather_code":3,"is_day":1},"hourly":{"time":["2026-12-23T11:00","2026-12-23T12:00"],"temperature_2m":[25.5],"weather_code":[1,1]},"daily":{"temperature_2m_max":[30.0],"temperature_2m_min":[20.0]}}""")]
    public void A_cut_or_incomplete_answer_is_refused_instead_of_throwing(string json) =>
        Assert.Null(Weather.Parse(json, "Lisboa", DateTime.Now));
}
