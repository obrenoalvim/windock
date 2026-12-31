using WinDock.Models;
using WinDock.ViewModels;
using WinDock.Views;

namespace WinDock.Tests;

public class ColorPickTests
{
    [Fact]
    public void Recent_lists_the_newest_color_first()
    {
        var widget = new ColorPickWidget("pick", new WidgetSpec { Kind = WidgetSpec.ColorPicker, Text = "#00FF00 #FF0000" });
        Assert.Equal(new[] { "#00FF00", "#FF0000" }, widget.Recent);
    }

    [Fact]
    public void Recent_ignores_invalid_text_and_is_empty_without_colors()
    {
        var widget = new ColorPickWidget("pick", new WidgetSpec { Kind = WidgetSpec.ColorPicker, Text = "lixo #ff0000 #12345 #00ff00" });
        Assert.Equal(new[] { "#FF0000", "#00FF00" }, widget.Recent);
        Assert.Empty(new ColorPickWidget("pick", new WidgetSpec { Kind = WidgetSpec.ColorPicker }).Recent);
    }

    [Fact]
    public void Hex_writes_each_channel_with_two_digits()
    {
        Assert.Equal("#FF4700", ColorPickWidget.Hex(255, 71, 0));
        Assert.Equal("#000000", ColorPickWidget.Hex(0, 0, 0));
    }

    [Fact]
    public void The_newest_color_goes_first_and_a_repeat_moves_up_without_duplicates()
    {
        var text = ColorPickWidget.Add(null, "#ff4700");
        text = ColorPickWidget.Add(text, "#00AAFF");
        text = ColorPickWidget.Add(text, "#FF4700");
        Assert.Equal("#FF4700 #00AAFF", text);
    }

    [Fact]
    public void The_list_keeps_only_the_last_eight_colors()
    {
        var text = "";
        for (var i = 0; i < 10; i++) text = ColorPickWidget.Add(text, ColorPickWidget.Hex(i, 0, 0));
        var colors = ColorPickWidget.Parse(text);
        Assert.Equal(8, colors.Count);
        Assert.Equal("#090000", colors[0]);
        Assert.Equal("#020000", colors[7]);
    }

    [Fact]
    public void Invalid_text_is_ignored()
    {
        Assert.Equal("#123456", ColorPickWidget.Add("lixo #123456 #12345", "nada"));
        Assert.Empty(ColorPickWidget.Parse(null));
        Assert.Equal(new[] { "#ABCDEF" }, ColorPickWidget.Parse("#abcdef x #GGGGGG"));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(3, 0)]
    [InlineData(50, 45)]
    [InlineData(99, 89)]
    public void The_lens_stays_inside_the_capture_near_the_edges(int at, int start) =>
        Assert.Equal(start, ColorPickWindow.LensStart(at, 100));

    [Fact]
    public void Screen_points_map_into_the_capture_even_with_a_negative_origin()
    {
        var screen = new System.Drawing.Rectangle(-1920, -300, 3840, 1740);
        Assert.Equal(new System.Drawing.Point(0, 0), ColorPickWindow.ToCapture(screen, new System.Drawing.Point(-1920, -300)));
        Assert.Equal(new System.Drawing.Point(1920, 300), ColorPickWindow.ToCapture(screen, new System.Drawing.Point(0, 0)));
        Assert.Equal(new System.Drawing.Point(3839, 1739), ColorPickWindow.ToCapture(screen, new System.Drawing.Point(1919, 1439)));
    }
}
