using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using WinDock.Models;
using WinDock.Views;
using Point = System.Windows.Point;
using Rectangle = System.Drawing.Rectangle;
using Size = System.Windows.Size;

namespace WinDock.Tests;

public class DockEdgeTests
{
    static readonly Rectangle Screen = new(0, 0, 1920, 1080);
    static readonly Rectangle Negative = new(-1920, -1080, 1920, 1080);

    [Fact]
    public void Edge_defaults_to_bottom_and_old_files_keep_it()
    {
        Assert.Equal(DockSettings.EdgeBottom, Settings.Parse("{}").Dock.Edge);
        Assert.Equal(DockSettings.EdgeBottom, Settings.Parse("""{ "dock": { "lens": "scale" } }""").Dock.Edge);
    }

    [Theory]
    [InlineData("top", "top", DockEdge.Top)]
    [InlineData("bottom", "bottom", DockEdge.Bottom)]
    [InlineData("left", "left", DockEdge.Left)]
    [InlineData("right", "right", DockEdge.Right)]
    [InlineData("middle", "bottom", DockEdge.Bottom)]
    [InlineData("", "bottom", DockEdge.Bottom)]
    public void Edge_keeps_only_the_known_values(string value, string expected, DockEdge edge)
    {
        var stored = Settings.Parse($$"""{ "dock": { "edge": "{{value}}" } }""").Dock.Edge;
        Assert.Equal(expected, stored);
        Assert.Equal(edge, DockGeometry.EdgeOf(stored));
    }

    [Fact]
    public void Null_edge_becomes_bottom()
    {
        Assert.Equal(DockSettings.EdgeBottom, Settings.Parse("""{ "dock": { "edge": null } }""").Dock.Edge);
    }

    [Theory]
    [InlineData(DockEdge.Bottom, 1, -1360, -100, 800, 100)]
    [InlineData(DockEdge.Bottom, 1.5, -1560, -150, 1200, 150)]
    [InlineData(DockEdge.Top, 1, -1360, -1080, 800, 100)]
    [InlineData(DockEdge.Top, 1.5, -1560, -1080, 1200, 150)]
    [InlineData(DockEdge.Left, 1, -1920, -840, 100, 600)]
    [InlineData(DockEdge.Left, 1.5, -1920, -990, 150, 900)]
    [InlineData(DockEdge.Right, 1, -100, -840, 100, 600)]
    [InlineData(DockEdge.Right, 1.5, -150, -990, 150, 900)]
    public void Window_sits_on_its_edge_of_a_monitor_at_negative_coordinates(DockEdge edge, double scale, int x, int y, int w, int h)
    {
        var (width, height) = DockGeometry.Vertical(edge) ? (100, 600) : (800, 100);
        var side = DockGeometry.ScreenSide(edge, Negative);
        Assert.Equal(new Rectangle(x, y, w, h), DockGeometry.Window(edge, Negative, side, width, height, scale));
    }

    [Theory]
    [InlineData(DockEdge.Left)]
    [InlineData(DockEdge.Right)]
    public void A_side_window_never_leaves_its_monitor(DockEdge edge)
    {
        var at = DockGeometry.Window(edge, Negative, DockGeometry.ScreenSide(edge, Negative), 500, 900, 1.5);
        Assert.True(Negative.Contains(at));
    }

    [Theory]
    [InlineData(DockEdge.Bottom, 1, -1920, -66, 1920, 66)]
    [InlineData(DockEdge.Bottom, 1.5, -1920, -99, 1920, 99)]
    [InlineData(DockEdge.Top, 1, -1920, -1080, 1920, 66)]
    [InlineData(DockEdge.Top, 1.5, -1920, -1080, 1920, 99)]
    [InlineData(DockEdge.Left, 1, -1920, -1080, 66, 1080)]
    [InlineData(DockEdge.Left, 1.5, -1920, -1080, 99, 1080)]
    [InlineData(DockEdge.Right, 1, -66, -1080, 66, 1080)]
    [InlineData(DockEdge.Right, 1.5, -99, -1080, 99, 1080)]
    public void Appbar_reserves_a_strip_on_its_edge(DockEdge edge, double scale, int x, int y, int w, int h)
    {
        var thickness = DockGeometry.AppBarHeight(60, 6, scale);
        var proposed = DockGeometry.ProposedAppBar(edge, Negative, thickness);
        Assert.Equal(new Rectangle(x, y, w, h), proposed);
        Assert.Equal(proposed, DockGeometry.SettledAppBar(edge, proposed, thickness));
        Assert.True(DockGeometry.AppBarFits(edge, proposed, Negative, thickness));
        Assert.False(DockGeometry.AppBarFits(edge, proposed, Negative, thickness + 1));
    }

    [Fact]
    public void Appbar_strip_rounds_up()
    {
        Assert.Equal(100, DockGeometry.AppBarHeight(60.5, 6, 1.5));
    }

    [Fact]
    public void Settled_appbar_keeps_the_strip_at_its_edge_after_the_shell_moves_it()
    {
        Assert.Equal(new Rectangle(0, 920, 1920, 80), DockGeometry.SettledAppBar(DockEdge.Bottom, new Rectangle(0, 0, 1920, 1000), 80));
        Assert.Equal(new Rectangle(0, 20, 1920, 80), DockGeometry.SettledAppBar(DockEdge.Top, new Rectangle(0, 20, 1920, 1060), 80));
        Assert.Equal(new Rectangle(40, 0, 80, 1040), DockGeometry.SettledAppBar(DockEdge.Left, new Rectangle(40, 0, 1880, 1040), 80));
        Assert.Equal(new Rectangle(1800, 0, 80, 1040), DockGeometry.SettledAppBar(DockEdge.Right, new Rectangle(0, 0, 1880, 1040), 80));
    }

    [Theory]
    [InlineData(DockEdge.Bottom, 10, 1078, true)]
    [InlineData(DockEdge.Bottom, 10, 1077, false)]
    [InlineData(DockEdge.Bottom, 1920, 1079, false)]
    [InlineData(DockEdge.Bottom, 10, 1200, false)]
    [InlineData(DockEdge.Top, 10, 0, true)]
    [InlineData(DockEdge.Top, 10, 1, true)]
    [InlineData(DockEdge.Top, 10, 2, false)]
    [InlineData(DockEdge.Top, 10, -1, false)]
    [InlineData(DockEdge.Left, 1, 500, true)]
    [InlineData(DockEdge.Left, 2, 500, false)]
    [InlineData(DockEdge.Left, -1, 500, false)]
    [InlineData(DockEdge.Left, 0, 1080, false)]
    [InlineData(DockEdge.Right, 1918, 500, true)]
    [InlineData(DockEdge.Right, 1917, 500, false)]
    [InlineData(DockEdge.Right, 1920, 500, false)]
    public void Edge_zone_is_the_pixel_strip_on_the_chosen_side_of_the_screen(DockEdge edge, int x, int y, bool expected)
    {
        Assert.Equal(expected, DockGeometry.AtEdge(edge, Screen, x, y));
    }

    [Theory]
    [InlineData(DockEdge.Left, -1909, -1921)]
    [InlineData(DockEdge.Right, -12, 0)]
    public void Edge_shared_with_a_neighbor_gets_a_wider_zone_that_stays_on_this_monitor(DockEdge edge, int inside, int outside)
    {
        var neighbor = new Rectangle(edge == DockEdge.Left ? -3840 : 0, -1080, 1920, 1080);
        Assert.True(DockGeometry.Shared(edge, Negative, [Negative, neighbor]));
        Assert.True(DockGeometry.AtEdge(edge, Negative, inside, -500, shared: true));
        Assert.False(DockGeometry.AtEdge(edge, Negative, outside, -500, shared: true));
    }

    [Theory]
    [InlineData(DockEdge.Top)]
    [InlineData(DockEdge.Left)]
    [InlineData(DockEdge.Right)]
    public void Padding_on_the_screen_side_is_the_same_for_every_edge(DockEdge edge)
    {
        var bottom = DockGeometry.Inset(DockEdge.Bottom, 40).Bottom;
        var inset = DockGeometry.Inset(edge, 40);
        var screenSide = edge switch { DockEdge.Top => inset.Top, DockEdge.Left => inset.Left, _ => inset.Right };
        Assert.Equal(bottom, screenSide);
    }

    [Fact]
    public void Edge_is_shared_only_with_a_side_neighbor()
    {
        var right = new Rectangle(1920, 0, 1920, 1080);
        Assert.False(DockGeometry.Shared(DockEdge.Left, Screen, [Screen, right]));
        Assert.False(DockGeometry.Shared(DockEdge.Right, Screen, [Screen, new Rectangle(1920, 1080, 1920, 1080)]));
        Assert.False(DockGeometry.Shared(DockEdge.Bottom, Screen, [Screen, right]));
    }

    [Theory]
    [InlineData(DockEdge.Bottom, 0, 82)]
    [InlineData(DockEdge.Top, 0, -82)]
    [InlineData(DockEdge.Left, -82, 0)]
    [InlineData(DockEdge.Right, 82, 0)]
    public void Hiding_and_shadow_point_out_of_the_screen(DockEdge edge, double x, double y)
    {
        Assert.Equal(new Vector(x, y), DockGeometry.Hidden(edge, 60, 6));
        Assert.Equal(new Vector(x / 41, y / 41), DockGeometry.ShadowOffset(edge, 2));
    }

    [Theory]
    [InlineData(DockEdge.Bottom, 40, 88, 94, 40)]
    [InlineData(DockEdge.Top, 0, 10, 5, 60)]
    [InlineData(DockEdge.Left, 0, 12, 6, 60)]
    [InlineData(DockEdge.Right, 40, 88, 94, 40)]
    public void Bar_icons_and_dot_hug_the_screen_side(DockEdge edge, double start, double anchor, double dot, double inner)
    {
        var inset = new Thickness(12, 10, 12, 12);
        Assert.Equal(start, DockGeometry.BarStart(edge, 100, 60));
        Assert.Equal(anchor, DockGeometry.Anchor(edge, 100, inset));
        Assert.Equal(dot, DockGeometry.Dot(edge, start, 60, inset));
        Assert.Equal(inner, DockGeometry.InnerSide(edge, DockGeometry.Oriented(edge, 0, start, 200, 60)));
    }

    [Theory]
    [InlineData(DockEdge.Bottom, 10, 40, 200, 60, 10, 0, 200, 40)]
    [InlineData(DockEdge.Top, 10, 0, 200, 60, 10, 60, 200, 240)]
    [InlineData(DockEdge.Left, 0, 10, 60, 200, 60, 10, 240, 200)]
    [InlineData(DockEdge.Right, 240, 10, 60, 200, 0, 10, 240, 200)]
    public void Hover_catcher_covers_the_side_the_lens_grows_to(DockEdge edge, double x, double y, double w, double h,
        double cx, double cy, double cw, double ch)
    {
        Assert.Equal(new Rect(cx, cy, cw, ch), DockGeometry.Catcher(edge, new Rect(x, y, w, h), new Size(300, 300), 300));
    }

    [Fact]
    public void Side_catcher_stops_where_the_lens_ends()
    {
        Assert.Equal(new Rect(60, 10, 90, 200), DockGeometry.Catcher(DockEdge.Left, new Rect(0, 10, 60, 200), new Size(500, 300), 90));
        Assert.Equal(new Rect(350, 10, 90, 200), DockGeometry.Catcher(DockEdge.Right, new Rect(440, 10, 60, 200), new Size(500, 300), 90));
    }

    [Theory]
    [InlineData(DockEdge.Bottom, 0.5, 1, 0.5, 1.25)]
    [InlineData(DockEdge.Top, 0.5, 0, 0.5, -0.25)]
    [InlineData(DockEdge.Left, 0, 0.5, -0.25, 0.5)]
    [InlineData(DockEdge.Right, 1, 0.5, 1.25, 0.5)]
    public void Origin_and_glow_sit_on_the_screen_side(DockEdge edge, double ox, double oy, double gx, double gy)
    {
        Assert.Equal(new Point(ox, oy), DockGeometry.Origin(edge));
        Assert.Equal(new Point(gx, gy), DockGeometry.Glow(edge));
    }

    [Theory]
    [InlineData(DockEdge.Bottom, -20, -8, 5, -5)]
    [InlineData(DockEdge.Top, -20, 68, 5, 0)]
    [InlineData(DockEdge.Left, 58, 30, 5, -5)]
    [InlineData(DockEdge.Right, -98, 30, 0, -5)]
    public void Labels_open_into_the_screen_and_drag_follows_the_pointer_inward(DockEdge edge, double x, double y,
        double movedX, double movedY)
    {
        Assert.Equal(new Point(x, y), DockGeometry.Beside(edge, new Rect(10, 20, 40, 40), new Size(100, 20), 8));
        Assert.Equal(new Vector(movedX, movedY), DockGeometry.Drag(edge, new Vector(5, -5)));
    }

    [Theory]
    [InlineData(DockEdge.Bottom, 1, -960, -68, -1060, -206)]
    [InlineData(DockEdge.Bottom, 1.5, -960, -68, -1060, -211)]
    [InlineData(DockEdge.Top, 1, -960, -1014, -1060, -1004)]
    [InlineData(DockEdge.Top, 1.5, -960, -1014, -1060, -999)]
    [InlineData(DockEdge.Left, 1, -540, -1854, -1844, -604)]
    [InlineData(DockEdge.Left, 1.5, -540, -1854, -1839, -604)]
    [InlineData(DockEdge.Right, 1, -540, -66, -276, -604)]
    [InlineData(DockEdge.Right, 1.5, -540, -66, -281, -604)]
    public void Preview_opens_beside_the_bar(DockEdge edge, double scale, double along, double bar, int x, int y)
    {
        Assert.Equal((x, y), DockGeometry.Popup(edge, along, bar, 200, 128, 10 * scale, Negative));
    }

    [Fact]
    public void Preview_stays_inside_the_screen()
    {
        Assert.Equal(944, DockGeometry.Popup(DockEdge.Top, 500, 1050, 200, 128, 15, Screen).Y);
        Assert.Equal(944, DockGeometry.Popup(DockEdge.Left, 5000, 60, 200, 128, 15, Screen).Y);
    }

    [Theory]
    [InlineData(DockEdge.Bottom, 960)]
    [InlineData(DockEdge.Right, 960)]
    [InlineData(DockEdge.Top, 1060)]
    [InlineData(DockEdge.Left, 1060)]
    public void Preview_clears_both_the_bar_and_the_magnified_icon(DockEdge edge, double expected)
    {
        Assert.Equal(expected, DockGeometry.PreviewEdge(edge, 1000, 960, 1060));
    }

    [Theory]
    [InlineData(DockEdge.Bottom, 1000, 409, 1009 / 1.5)]
    [InlineData(DockEdge.Top, 150, 141, 626)]
    public void Flyout_follows_the_screen_scale_above_and_below(DockEdge edge, double barEdge, int expectedY, double expectedMax)
    {
        var (x, y, max) = Flyout.Fit(500, barEdge, 300, 400, 1.5, Screen, edge);
        Assert.Equal(275, x);
        Assert.Equal(expectedY, y);
        Assert.Equal(expectedMax, max, 6);
    }

    [Theory]
    [InlineData(DockEdge.Left, 1, -1854, -1860, -740)]
    [InlineData(DockEdge.Left, 1.5, -1854, -1863, -840)]
    [InlineData(DockEdge.Right, 1, -66, -360, -740)]
    [InlineData(DockEdge.Right, 1.5, -66, -507, -840)]
    public void Flyout_opens_beside_a_side_bar(DockEdge edge, double scale, double barEdge, int expectedX, int expectedY)
    {
        var (x, y, max) = Flyout.Fit(-540, barEdge, 300, 400, scale, Negative, edge);
        Assert.Equal(expectedX, x);
        Assert.Equal(expectedY, y);
        Assert.Equal(1080 / scale, max, 6);
    }

    [Fact]
    public void Flyout_below_the_top_bar_starts_at_the_bar_and_stays_on_screen()
    {
        var (x, y, max) = Flyout.Fit(500, 100, 300, 400, 1, Screen, DockEdge.Top);
        Assert.Equal(350, x);
        Assert.Equal(94, y);
        Assert.Equal(986, max, 6);
    }

    [Theory]
    [InlineData(DockEdge.Bottom)]
    [InlineData(DockEdge.Top)]
    [InlineData(DockEdge.Left)]
    [InlineData(DockEdge.Right)]
    public void Panel_lays_items_along_its_edge(DockEdge edge) => Sta(() =>
    {
        var (panel, items) = Panel(edge, 0);
        var across = edge switch { DockEdge.Top => 11, DockEdge.Left => 11, _ => 149 };
        Assert.Equal([132.0, 180, 228], items.Select(i => Along(edge, i)));
        Assert.All(items, i => Assert.Equal(across, Across(edge, i)));
        Assert.Equal(156, DockGeometry.Vertical(edge) ? panel.Bar.Height : panel.Bar.Width);
        Assert.Equal(59, DockGeometry.Vertical(edge) ? panel.Bar.Width : panel.Bar.Height);
    });

    [Theory]
    [InlineData(DockEdge.Bottom)]
    [InlineData(DockEdge.Top)]
    [InlineData(DockEdge.Left)]
    [InlineData(DockEdge.Right)]
    public void Panel_lens_pushes_neighbors_and_grows_into_the_screen(DockEdge edge) => Sta(() =>
    {
        var (_, flat) = Panel(edge, 0);
        var (panel, items) = Panel(edge, 1);
        Assert.Equal(180, Along(edge, items[1]), 6);
        Assert.True(Along(edge, items[0]) < 132);
        Assert.True(Along(edge, items[2]) > 228);
        Assert.Equal(Across(edge, flat[1]), Across(edge, items[1]));
        Assert.Equal(2, ((ScaleTransform)items[1].RenderTransform).ScaleX, 6);
        Assert.Equal(DockGeometry.Origin(edge), items[1].RenderTransformOrigin);
        Assert.True((DockGeometry.Vertical(edge) ? panel.Bar.Height : panel.Bar.Width) > 156);
    });

    [Fact]
    public void A_visible_undo_toast_follows_the_dock_to_its_new_edge() => Sta(() =>
    {
        var toast = new Border { Width = 100, Height = 20 };
        DockWindow.Follow(DockEdge.Bottom, toast, new Rect(0, 300, 400, 0), 10);
        DockWindow.Follow(DockEdge.Left, toast, new Rect(60, 0, 0, 400), 10);
        Assert.Equal((70.0, 190.0), (Canvas.GetLeft(toast), Canvas.GetTop(toast)));

        toast.Visibility = Visibility.Collapsed;
        DockWindow.Follow(DockEdge.Bottom, toast, new Rect(0, 300, 400, 0), 10);
        Assert.Equal((70.0, 190.0), (Canvas.GetLeft(toast), Canvas.GetTop(toast)));
    });

    static double Along(DockEdge edge, FrameworkElement item) =>
        DockGeometry.Along(edge, LayoutInformation.GetLayoutSlot(item).TopLeft);

    static double Across(DockEdge edge, FrameworkElement item) =>
        DockGeometry.Across(edge, LayoutInformation.GetLayoutSlot(item).TopLeft);

    static (LensPanel Panel, Border[] Items) Panel(DockEdge edge, double amplitude)
    {
        var panel = new LensPanel
        {
            Edge = edge,
            Inset = DockGeometry.Inset(edge, 40),
            Gap = 8,
            Magnification = 2,
            Radius = 100,
            Pointer = 200,
            Amplitude = amplitude
        };
        var items = Enumerable.Range(0, 3).Select(_ => new Border { Width = 40, Height = 40 }).ToArray();
        foreach (var item in items)
        {
            LensPanel.SetLens(item, true);
            panel.Children.Add(item);
        }
        var size = DockGeometry.Vertical(edge) ? new Size(200, 400) : new Size(400, 200);
        panel.Measure(size);
        panel.Arrange(new Rect(size));
        return (panel, items);
    }

    [Fact]
    public void Bounce_target_is_the_icon_inside_the_lens_container() => Sta(() =>
    {
        var icon = new FrameworkElementFactory(typeof(Border));
        icon.SetValue(FrameworkElement.WidthProperty, 40.0);
        icon.SetValue(FrameworkElement.HeightProperty, 40.0);
        var lens = new FrameworkElementFactory(typeof(LensPanel));
        lens.SetValue(LensPanel.InsetProperty, DockGeometry.Inset(DockEdge.Bottom, 40));
        lens.SetValue(LensPanel.GapProperty, 8.0);
        lens.SetValue(LensPanel.MagnificationProperty, 2.0);
        lens.SetValue(LensPanel.RadiusProperty, 100.0);
        lens.SetValue(LensPanel.PointerProperty, 200.0);
        var strip = new ItemsControl
        {
            ItemsPanel = new ItemsPanelTemplate(lens),
            ItemTemplate = new DataTemplate { VisualTree = icon },
            ItemContainerStyle = new Style(typeof(ContentPresenter)) { Setters = { new Setter(LensPanel.LensProperty, true) } },
            ItemsSource = new[] { "a", "b", "c" }
        };
        using var host = new HwndSource(new HwndSourceParameters("bounce") { Width = 400, Height = 200 }) { RootVisual = strip };
        strip.UpdateLayout();

        var container = (ContentPresenter)strip.ItemContainerGenerator.ContainerFromIndex(1);
        var panel = (LensPanel)VisualTreeHelper.GetParent(container);
        DockWindow.Shift(DockWindow.ElementIn(strip, "b")!).Y = -10;

        Assert.IsType<ScaleTransform>(container.RenderTransform);
        Assert.Equal(1, ((ScaleTransform)container.RenderTransform).ScaleX, 6);

        panel.Amplitude = 1;
        strip.UpdateLayout();
        Assert.IsType<ScaleTransform>(container.RenderTransform);
        Assert.True(((ScaleTransform)container.RenderTransform).ScaleX > 1.5);
    });

    static void Sta(Action act)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { act(); }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
    }
}
