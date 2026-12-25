using WinDock.Models;
using WinDock.ViewModels;

namespace WinDock.Tests;

public class WaterTests
{
    static readonly DateTime Today = new(2026, 12, 22, 9, 0, 0);

    [Fact]
    public void Parse_reads_only_todays_count()
    {
        Assert.Equal(3, WaterWidget.Parse("2026-12-22|3", Today));
        Assert.Equal(0, WaterWidget.Parse("2026-12-21|3", Today));
        Assert.Equal(0, WaterWidget.Parse(null, Today));
        Assert.Equal(0, WaterWidget.Parse("lixo", Today));
        Assert.Equal(0, WaterWidget.Parse("2026-12-22|-3", Today));
        Assert.Equal(0, WaterWidget.Parse("2026-12-22|x", Today));
    }

    [Fact]
    public void Format_and_Parse_come_back_the_same()
    {
        Assert.Equal("2026-12-22|5", WaterWidget.Format(5, Today));
        Assert.Equal(5, WaterWidget.Parse(WaterWidget.Format(5, Today), Today));
    }

    [Fact]
    public void A_count_above_the_limit_is_shown_capped_at_99()
    {
        var water = new WaterWidget("w", new WidgetSpec { Kind = WidgetSpec.Water, Text = WaterWidget.Format(500, Today) });
        water.Tick(Today);
        Assert.Equal("99", water.Text);
    }

    [Fact]
    public void Click_adds_a_cup_and_saves_it()
    {
        var saved = 0;
        var water = new WaterWidget("w", new WidgetSpec { Kind = WidgetSpec.Water });
        water.Edited += _ => saved++;

        water.Click(Today);
        water.Click(Today);

        Assert.Equal(2, WaterWidget.Parse(water.Spec.Text, Today));
        Assert.Equal(2, saved);
        Assert.Equal("2", water.Text);
    }

    [Fact]
    public void Wheel_down_never_goes_below_zero()
    {
        var water = new WaterWidget("w", new WidgetSpec { Kind = WidgetSpec.Water, Text = WaterWidget.Format(1, DateTime.Now) });

        water.Wheel(-1);
        water.Wheel(-1);

        Assert.Equal(0, WaterWidget.Parse(water.Spec.Text, DateTime.Now));
    }

    [Fact]
    public void Goal_alert_is_raised_once()
    {
        var alerts = new List<string>();
        var water = new WaterWidget("w", new WidgetSpec { Kind = WidgetSpec.Water, Options = new() { ["goal"] = 2 } });
        water.Alert += alerts.Add;

        water.Click(DateTime.Now);
        water.Click(DateTime.Now);
        water.Click(DateTime.Now);

        Assert.Single(alerts);
        Assert.Equal(3, WaterWidget.Parse(water.Spec.Text, DateTime.Now));
    }
}
