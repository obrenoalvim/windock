using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class WeatherPanel : Flyout
{
    static readonly FontFamily Symbols = new("Segoe UI Symbol");

    readonly Weather weather;
    readonly StackPanel body = new() { Width = 340 };

    public WeatherPanel(Weather weather, bool dark) : base(dark)
    {
        this.weather = weather;
        SetBody(body);
        Render();
        weather.Updated += Render;
        Closed += (_, _) => weather.Updated -= Render;
    }

    void Render()
    {
        body.Children.Clear();
        var report = weather.Last;
        body.Children.Add(Text(report?.Place ?? weather.Place ?? Loc.T("widget_weather"), 14, font: Display));

        if (report is not null)
        {
            var (glyph, key) = Weather.Describe(report.Code, report.Day);
            var icon = Symbol(glyph, 40);
            icon.Margin = new Thickness(0, 0, 14, 0);
            var temp = Text(weather.Show(report.Temp), 30);
            temp.FontWeight = FontWeights.Bold;
            temp.Margin = new Thickness(0, 0, 16, 0);
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(Text(Loc.T(key), 12));
            if (report.Feels is { } feels) info.Children.Add(Spaced(Text(Loc.F("weatherFeels", weather.Show(feels)), 10, muted: true), 4));
            var range = Line(report.High is { } high ? $"↑ {weather.Show(high)}" : null, report.Low is { } low ? $"↓ {weather.Show(low)}" : null);
            if (range.Length > 0) info.Children.Add(Spaced(Text(range, 10, muted: true), 3));
            var air = Line(report.Humidity is { } humidity ? Loc.F("weatherHumidity", $"{humidity}%") : null,
                report.Wind is { } wind ? Loc.F("weatherWind", weather.Speed(wind)) : null);
            if (air.Length > 0) info.Children.Add(Spaced(Text(air, 10, muted: true), 3));
            body.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 14, 0, 16),
                Children = { icon, temp, info }
            });

            var hours = new UniformGrid { Rows = 1, Margin = new Thickness(0, 0, 0, 14) };
            foreach (var hour in report.Hours.Take(6))
            {
                var column = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                column.Children.Add(Centered(Text(Weather.Hour(hour.Time), 10, muted: true)));
                var symbol = Symbol(Weather.Describe(hour.Code, hour.Day).Glyph, 18);
                symbol.Margin = new Thickness(0, 6, 0, 6);
                column.Children.Add(Centered(symbol));
                column.Children.Add(Centered(Text(weather.Show(hour.Temp), 11)));
                var rain = hour.Rain is { } chance && chance >= Weather.RainShown ? $"{chance}%" : "\u00A0";
                column.Children.Add(Centered(Text(rain, 10, muted: true)));
                hours.Children.Add(column);
            }
            body.Children.Add(hours);

            if (Weather.RainNote(report) is { } rainNote)
            {
                var alert = Text(rainNote, 11);
                alert.TextWrapping = TextWrapping.Wrap;
                alert.Margin = new Thickness(0, 0, 0, 14);
                body.Children.Add(alert);
            }

            var tomorrow = report.Tomorrow;
            var next = Line(tomorrow.High is { } tHigh ? $"↑ {weather.Show(tHigh)}" : null, tomorrow.Low is { } tLow ? $"↓ {weather.Show(tLow)}" : null);
            if (tomorrow.Code is not null || next.Length > 0)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
                row.Children.Add(Text(Loc.T("weatherTomorrow"), 11, muted: true));
                if (tomorrow.Code is { } code)
                {
                    var symbol = Symbol(Weather.Describe(code, true).Glyph, 14);
                    symbol.Margin = new Thickness(10, 0, 0, 0);
                    row.Children.Add(symbol);
                }
                if (next.Length > 0)
                {
                    var range2 = Text(next, 11);
                    range2.Margin = new Thickness(10, 0, 0, 0);
                    row.Children.Add(range2);
                }
                body.Children.Add(row);
            }
        }

        if (weather.Status != WeatherStatus.Ok)
        {
            var key = weather.Status switch
            {
                WeatherStatus.NoPlace => "weatherNoPlaceLong",
                WeatherStatus.NotFound => "weatherNotFoundLong",
                _ => WeatherWidget.StatusKey(weather.Status)
            };
            var note = Text(Loc.F(key, weather.Place ?? ""), 11, muted: true);
            note.TextWrapping = TextWrapping.Wrap;
            note.Margin = new Thickness(0, 10, 0, 12);
            body.Children.Add(note);
        }

        var footer = new DockPanel();
        var refresh = Action(Loc.T("refresh"), () =>
        {
            if (!weather.Refresh(DateTime.Now)) Render();
        }, "");
        DockPanel.SetDock(refresh, Dock.Right);
        footer.Children.Add(refresh);
        footer.Children.Add(Text("Open-Meteo", 10, muted: true));
        body.Children.Add(footer);
    }

    TextBlock Symbol(string glyph, double size)
    {
        var symbol = Text(glyph, size);
        symbol.FontFamily = Symbols;
        return symbol;
    }

    static string Line(params string?[] parts) => string.Join("   ", parts.Where(p => p is not null));

    static TextBlock Centered(TextBlock text)
    {
        text.HorizontalAlignment = HorizontalAlignment.Center;
        return text;
    }

    static TextBlock Spaced(TextBlock text, double top)
    {
        text.Margin = new Thickness(0, top, 0, 0);
        return text;
    }
}
