using System.Windows.Media;
using WinDock.Models;
using WinDock.Services;

namespace WinDock.Tests;

public class CustomThemeTests
{
    static CustomTheme Bar(string top, string bottom, int transparency = 0) => new() { Top = top, Bottom = bottom, Transparency = transparency };

    static Color Hex(string hex) => WidgetLooks.Hex(hex);

    [Theory]
    [InlineData("#FFFFFF", "#FFFFFF")]
    [InlineData("#000000", "#000000")]
    [InlineData("#777777", "#777777")]
    [InlineData("#808080", "#808080")]
    [InlineData("#292C37", "#111318")]
    [InlineData("#FFB547", "#E8890C")]
    [InlineData("#FFFFFF", "#000000")]
    [InlineData("#000000", "#FFFFFF")]
    public void Text_on_an_opaque_bar_keeps_contrast_of_at_least_4_5(string top, string bottom)
    {
        var theme = DockTheme.FromCustom(Bar(top, bottom));
        foreach (var stop in new[] { theme.BarTop, theme.BarBottom })
            Assert.True(WidgetLooks.Contrast(Hex(theme.Ink), Hex(stop)) >= 4.5, $"{theme.Ink} sobre {stop}");
    }

    [Fact]
    public void Translucent_bar_gets_the_ink_that_stays_readable_over_white_and_black()
    {
        var theme = DockTheme.FromCustom(Bar("#808080", "#808080", transparency: 70));
        var backgrounds = new[] { Colors.White, Colors.Black };
        var composite = backgrounds.Select(b => WidgetLooks.Over(WidgetLooks.WithAlpha(Hex("#808080"), 0x4D), b)).ToList();
        var worst = (Color c) => composite.Min(s => WidgetLooks.Contrast(c, s));
        var other = theme.Ink == "#FFFFFF" ? Colors.Black : Colors.White;
        Assert.True(worst(Hex(theme.Ink)) >= worst(other));
    }

    [Fact]
    public void Dark_flag_follows_the_chosen_text_color()
    {
        Assert.True(DockTheme.FromCustom(Bar("#111318", "#000000")).Dark);
        Assert.False(DockTheme.FromCustom(Bar("#FFFFFF", "#F0F0F0")).Dark);
    }

    [Fact]
    public void Copied_theme_comes_back_the_same_after_paste()
    {
        var theme = new CustomTheme { Top = "#AB12CD", Bottom = "#010203", Transparency = 33, Stroke = "#FEDCBA", StrokeWidth = 2.5, Corner = 0.2, Indicator = "#00FF7F" };
        var back = CustomThemeShare.Parse(CustomThemeShare.Format(theme));
        Assert.NotNull(back);
        Assert.Equal(theme.Top, back.Top);
        Assert.Equal(theme.Bottom, back.Bottom);
        Assert.Equal(theme.Transparency, back.Transparency);
        Assert.Equal(theme.Stroke, back.Stroke);
        Assert.Equal(theme.StrokeWidth, back.StrokeWidth);
        Assert.Equal(theme.Corner, back.Corner);
        Assert.Equal(theme.Indicator, back.Indicator);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("lixo qualquer")]
    [InlineData("windock-theme:2;#000000;#FFFFFF;12;#FFFFFF;1;0.34;#FFFFFF")]
    [InlineData("windock-theme:1;#000000;#FFFFFF;12;#FFFFFF;1;0.34")]
    [InlineData("windock-theme:1;#12;#FFFFFF;12;#FFFFFF;1;0.34;#FFFFFF")]
    [InlineData("windock-theme:1;#000000;#FFFFFG;12;#FFFFFF;1;0.34;#FFFFFF")]
    [InlineData("windock-theme:1;#000000;#FFFFFF;doze;#FFFFFF;1;0.34;#FFFFFF")]
    [InlineData("windock-theme:1;#000000;#FFFFFF;12;#FFFFFF;NaN;0.34;#FFFFFF")]
    public void Text_that_is_not_a_theme_is_refused(string? text) =>
        Assert.Null(CustomThemeShare.Parse(text));

    [Fact]
    public void Out_of_range_values_from_outside_are_clamped()
    {
        var back = CustomThemeShare.Parse("windock-theme:1;#000000;#FFFFFF;200;#FFFFFF;9;-1;#FFFFFF");
        Assert.NotNull(back);
        Assert.Equal(CustomTheme.MaxTransparency, back.Transparency);
        Assert.Equal(CustomTheme.MaxStrokeWidth, back.StrokeWidth);
        Assert.Equal(0, back.Corner);
    }

    [Fact]
    public void Partial_or_wrong_hex_is_not_accepted()
    {
        Assert.Null(CustomTheme.Normalize("#12"));
        Assert.Null(CustomTheme.Normalize("#GGGGGG"));
        Assert.Null(CustomTheme.Normalize("ABCDEF"));
        Assert.Equal("#ABCDEF", CustomTheme.Normalize("#ABCDEF"));
    }

    [Fact]
    public void Theme_copied_from_a_built_in_starts_with_its_colors()
    {
        var custom = new CustomTheme();
        custom.CopyFrom(DockTheme.Find(DockSettings.ThemeDark));
        Assert.Equal("#292C37", custom.Top);
        Assert.Equal("#111318", custom.Bottom);
        Assert.Equal(12, custom.Transparency);
    }

    [Fact]
    public void Built_in_border_alpha_is_flattened_over_the_bar()
    {
        var custom = new CustomTheme();
        custom.CopyFrom(DockTheme.Find(DockSettings.ThemeDark));
        var bar = WidgetLooks.Mix(Hex(custom.Top), Hex(custom.Bottom), 0.5);
        Assert.Equal(WidgetLooks.Over(Hex("#47FFFFFF"), bar), Hex(custom.Stroke));
    }

    [Fact]
    public void Theme_without_border_stays_without_border()
    {
        var custom = new CustomTheme();
        custom.CopyFrom(DockTheme.Find("floating"));
        Assert.Equal(0, custom.StrokeWidth);
        Assert.Equal(CustomTheme.MaxTransparency, custom.Transparency);
        Assert.Null(DockTheme.FromCustom(custom).Stroke);
    }

    [Fact]
    public void Partial_color_stays_in_the_field_without_changing_the_saved_one()
    {
        var options = new ViewModels.DockOptions(new Settings { Frozen = true });
        var saved = options.Custom.Top;
        foreach (var typed in new[] { "", "#", "#AB12C" })
        {
            options.CustomTop = typed;
            Assert.Equal(typed, options.CustomTop);
            Assert.Equal(saved, options.Custom.Top);
        }
        options.CustomTop = "#AB12CD";
        Assert.Equal("#AB12CD", options.Custom.Top);
        options.CustomTop = "#AB";
        options.ResetCustom();
        Assert.Equal(options.Custom.Top, options.CustomTop);
    }

    [Fact]
    public void Settings_file_without_custom_theme_loads_with_defaults()
    {
        var settings = Settings.Parse("{\"dock\":{\"theme\":\"light\"}}");
        Assert.Equal("light", settings.Dock.Theme);
        Assert.Equal(new CustomTheme().Top, settings.Dock.Custom.Top);
    }

    [Fact]
    public void Null_custom_theme_in_file_does_not_break_loading()
    {
        var settings = Settings.Parse("{\"dock\":{\"theme\":\"custom\",\"custom\":null}}");
        Assert.Equal(DockTheme.CustomId, settings.Dock.Theme);
        Assert.Equal(new CustomTheme().Top, settings.Dock.Custom.Top);
    }

    [Fact]
    public void Find_returns_the_custom_theme_only_when_asked_for_it()
    {
        var custom = Bar("#102030", "#405060");
        var found = DockTheme.Find(DockTheme.CustomId, custom);
        Assert.Equal(DockTheme.CustomId, found.Id);
        Assert.Equal("#102030", "#" + found.BarTop[^6..]);
        Assert.Equal(DockSettings.ThemeDark, DockTheme.Find("nope").Id);
        Assert.Equal(DockTheme.CustomId, DockTheme.Choices(custom)[^1].Id);
    }
}
