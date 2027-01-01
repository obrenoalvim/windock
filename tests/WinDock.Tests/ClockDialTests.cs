using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Data;
using System.Xml.Linq;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;
using WinDock.Views;

namespace WinDock.Tests;

[Collection("Language")]
public class ClockDialTests
{
    [Fact]
    public void Hands_point_where_the_time_says()
    {
        Assert.Equal(90, ClockDial.HourAngle(new DateTime(2026, 10, 12, 3, 0, 0)));
        Assert.Equal(0, ClockDial.MinuteAngle(new DateTime(2026, 10, 12, 3, 0, 0)));
        Assert.Equal(90, ClockDial.HourAngle(new DateTime(2026, 10, 12, 15, 0, 0)));
        Assert.Equal(195, ClockDial.HourAngle(new DateTime(2026, 10, 12, 6, 30, 0)));
        Assert.Equal(180, ClockDial.MinuteAngle(new DateTime(2026, 10, 12, 6, 30, 0)));
        Assert.Equal(0, ClockDial.HourAngle(new DateTime(2026, 10, 12, 12, 0, 0)));
        Assert.Equal(292.5, ClockDial.HourAngle(new DateTime(2026, 10, 12, 21, 45, 0)));
        Assert.Equal(270, ClockDial.MinuteAngle(new DateTime(2026, 10, 12, 21, 45, 0)));
        Assert.Equal(90, ClockDial.SecondAngle(new DateTime(2026, 10, 12, 15, 0, 15)));
    }

    [Fact]
    public void Both_clocks_offer_a_digital_or_analog_face_and_start_digital()
    {
        foreach (var kind in new[] { WidgetSpec.Clock, WidgetSpec.WorldClock })
        {
            var option = WidgetOptions.All.Single(o => o.Kind == kind && o.Key == "face");
            Assert.Equal(0, option.Default);
            Assert.Equal(new[] { "optDigital", "optAnalog" }, option.Choices);
            Assert.Equal(0, WidgetOptions.Read(new WidgetSpec { Kind = kind }, "face"));
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("pt")]
    public void Analog_clock_puts_the_digits_in_its_tip_and_keeps_the_compact_face_digital(string language)
    {
        Loc.Instance.Set(language);
        try
        {
            var spec = new WidgetSpec { Kind = WidgetSpec.Clock };
            spec.Set("hours", 1);
            spec.Set("seconds", 1);
            spec.Set("face", 1);
            var clock = new ClockWidget("c", spec);
            var now = new DateTime(2026, 10, 12, 15, 4, 9, 250);
            clock.Tick(now);
            clock.RefreshFace();
            Assert.True(clock.Analog);
            Assert.True(clock.ShowSeconds);
            Assert.Equal(now, clock.Moment);
            Assert.Equal("15:04:09", clock.Face!.Value);
            Assert.Equal($"15:04:09 · {clock.Date}", clock.Face.Tip);

            spec.Set("face", null);
            clock.Tick(now);
            clock.RefreshFace();
            Assert.False(clock.Analog);
            Assert.Equal(clock.Date, clock.Face!.Tip);
        }
        finally { Loc.Instance.Set(Loc.English); }
    }

    [Fact]
    public void Wide_clock_face_shows_a_tip_with_the_digits_only_when_analog()
    {
        var xaml = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "WinDock", "Views", "DockWindow.xaml"));
        var template = xaml.Descendants().Single(e => e.Name.LocalName == "DataTemplate" && (string?)e.Attribute("DataType") == "{x:Type vm:ClockWidget}");
        var link = Regex.Match((string?)template.Elements().First().Attribute("ToolTip") ?? "", @"^\{Binding (\w+)\}$");
        Assert.True(link.Success);

        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var spec = new WidgetSpec { Kind = WidgetSpec.Clock };
                spec.Set("hours", 1);
                spec.Set("face", 1);
                var clock = new ClockWidget("c", spec);
                var face = new FrameworkElement { DataContext = clock };
                face.SetBinding(FrameworkElement.ToolTipProperty, new Binding(link.Groups[1].Value));
                var now = new DateTime(2026, 10, 12, 15, 4, 0);

                clock.Tick(now);
                Assert.Equal($"15:04 · {clock.Date}", face.ToolTip);

                spec.Set("face", null);
                clock.Tick(now);
                Assert.Null(face.ToolTip);
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("pt")]
    public void Analog_world_clock_uses_the_hour_of_its_city_and_the_digits_in_its_tip_and_marker(string language)
    {
        Loc.Instance.Set(language);
        try
        {
            var spec = new WidgetSpec { Kind = WidgetSpec.WorldClock };
            spec.Set("city", 10);
            spec.Set("face", 1);
            var utc = new DateTime(2026, 10, 12, 3, 4, 0, DateTimeKind.Utc);

            spec.Set("hours", 2);
            var twelve = new WorldClockWidget("w", spec);
            twelve.Tick(utc);
            Assert.True(twelve.Analog);
            Assert.Equal(new DateTime(2026, 10, 12, 12, 4, 0), twelve.Moment);
            Assert.Equal("PM", twelve.Marker);
            Assert.StartsWith(twelve.City + " · 12:04 PM · ", twelve.Tip);

            spec.Set("hours", 1);
            var twentyFour = new WorldClockWidget("w", spec);
            twentyFour.Tick(utc);
            Assert.Equal(new DateTime(2026, 10, 12, 12, 4, 0), twentyFour.Moment);
            Assert.Equal("12:04", twentyFour.Marker);
            Assert.Contains(" · 12:04 · ", twentyFour.Tip);
            twentyFour.RefreshFace();
            Assert.Equal(twentyFour.Hour, twentyFour.Face!.Value);

            spec.Set("face", null);
            var digital = new WorldClockWidget("w", spec);
            digital.Tick(utc);
            Assert.False(digital.Analog);
            Assert.DoesNotContain("12:04", digital.Tip);
        }
        finally { Loc.Instance.Set(Loc.English); }
    }
}
