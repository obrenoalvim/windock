using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;
using WinDock.Views;

namespace WinDock.Tests;

[Collection("Language")]
public class FlyoutTests
{
    [Theory]
    [InlineData(0, 0, 1366, 768, 2, 608)]
    [InlineData(-1920, -1080, 1920, 1080, 1.5, -100)]
    [InlineData(-1366, 200, 1366, 768, 1, 880)]
    public void A_panel_taller_than_the_screen_stays_inside_the_visible_area(int left, int top, int width, int height, double scale, double barTop)
    {
        var screen = new Rectangle(left, top, width, height);

        var (x, y, max) = Flyout.Fit(left, barTop, 330, 900, scale, screen);

        Assert.Equal(screen.Left, x);
        Assert.Equal(screen.Top, y);
        Assert.Equal(barTop + 6 * scale, y + max * scale, 6);
    }

    [Fact]
    public void A_panel_that_fits_sits_just_above_the_bar_and_inside_the_right_edge()
    {
        var (x, y, _) = Flyout.Fit(-10, 1000, 300, 400, 1.5, new Rectangle(-1920, 0, 1920, 1080));

        Assert.Equal(-450, x);
        Assert.Equal(409, y);
    }

    [Fact]
    public void A_bar_slid_below_the_screen_does_not_push_the_panel_out()
    {
        var (_, y, _) = Flyout.Fit(500, 1100, 300, 400, 1, new Rectangle(0, 0, 1920, 1080));

        Assert.Equal(680, y);
    }

    [Fact]
    public void A_full_todo_panel_limited_to_a_small_screen_scrolls()
    {
        Exception? failure = null;
        double desired = 0, scrollable = 0;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var text = string.Join('\n', Enumerable.Range(1, 30).Select(i => $"[x] item {i}"));
                var panel = new TodoPanel(new TodoWidget("todo", new WidgetSpec { Kind = WidgetSpec.Todo, Text = text }), true);
                panel.Limit(300);
                var content = (FrameworkElement)panel.Content;
                content.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
                content.Arrange(new Rect(content.DesiredSize));
                content.UpdateLayout();
                desired = content.DesiredSize.Height;
                scrollable = ((ScrollViewer)((Border)content).Child).ScrollableHeight;
                panel.Close();
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.InRange(desired, 1, 300);
        Assert.True(scrollable > 0);
    }

    [Fact]
    public void Note_text_reaches_the_widget_while_the_panel_is_still_open()
    {
        Exception? failure = null;
        string? seen = null;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var note = new NoteWidget("n", new WidgetSpec { Kind = WidgetSpec.Note });
                var panel = new NotePanel(note, true);
                Within<TextBox>(panel.Content).Single().Text = "rascunho";
                seen = note.Note;
                panel.Close();
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Equal("rascunho", seen);
    }

    [Fact]
    public void A_task_typed_without_Enter_comes_back_when_the_panel_reopens()
    {
        var todo = new TodoWidget("t", new WidgetSpec { Kind = WidgetSpec.Todo });
        string? seen = null;
        Sta(() =>
        {
            var panel = new TodoPanel(todo, true);
            Within<TextBox>(panel.Content).Single().Text = "rascunho";
            panel.Close();
            var again = new TodoPanel(todo, true);
            seen = Within<TextBox>(again.Content).Single().Text;
            again.Close();
        });
        Assert.Equal("rascunho", seen);
    }

    [Fact]
    public void Saving_a_snippet_draft_does_not_overwrite_another_one_after_a_delete()
    {
        var spec = new WidgetSpec { Kind = WidgetSpec.Snippets, Text = SnippetsWidget.Format([new("A", "um"), new("B", "dois"), new("C", "três")]) };
        var here = new SnippetsWidget("s1", spec);
        var there = new SnippetsWidget("s2", spec);
        Sta(() =>
        {
            var panel = new SnippetsPanel(here, true);
            Click(Within<TextBlock>(panel.Content).Single(t => Equals(t.ToolTip, Loc.F("snippetEditOf", "B"))));
            Within<TextBox>(panel.Content).Last().Text = "dois novo";
            panel.Close();
            there.Set(there.Items.Skip(1));
            var again = new SnippetsPanel(here, true);
            Click(Within<Border>(again.Content).Single(b => b.Child is StackPanel row && row.Children.OfType<TextBlock>().Any(t => t.Text == Loc.T("snippetSave"))));
            again.Close();
        });
        Assert.Equal([new SnippetItem("B", "dois novo"), new SnippetItem("C", "três")], here.Items);
    }

    static void Click(UIElement target) =>
        target.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });

    static void Sta(Action act)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                act();
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
    }

    static IEnumerable<T> Within<T>(object root) where T : DependencyObject
    {
        foreach (var child in LogicalTreeHelper.GetChildren((DependencyObject)root).OfType<DependencyObject>())
        {
            if (child is T match) yield return match;
            foreach (var inner in Within<T>(child)) yield return inner;
        }
    }

    [Theory]
    [InlineData(Key.Left, 2000)]
    [InlineData(Key.Right, 300)]
    [InlineData(Key.Down, 2000)]
    public void The_scroll_area_leaves_the_arrows_to_the_panel(Key key, double limit)
    {
        Exception? failure = null;
        var handled = true;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var text = string.Join('\n', Enumerable.Range(1, 30).Select(i => $"[x] item {i}"));
                var panel = new TodoPanel(new TodoWidget("todo", new WidgetSpec { Kind = WidgetSpec.Todo, Text = text }), true);
                panel.Limit(limit);
                var content = (Border)panel.Content;
                content.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
                content.Arrange(new Rect(content.DesiredSize));
                using var source = new HwndSource(new HwndSourceParameters("t") { WindowStyle = 0 });
                var press = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.KeyDownEvent };
                content.Child.RaiseEvent(press);
                handled = press.Handled;
                panel.Close();
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.False(handled);
    }
}
