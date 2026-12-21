using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using WinDock.Models;
using WinDock.ViewModels;

namespace WinDock.Tests;

public class ThemeTests
{
    [Fact]
    public void Menu_items_with_children_get_a_submenu_popup_and_an_arrow()
    {
        Exception? failure = null;
        var popup = false;
        var arrow = false;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                var theme = new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") };
                app.Resources.MergedDictionaries.Add(theme);
                var parent = new MenuItem { Header = "Look", Style = (Style)theme[typeof(MenuItem)] };
                parent.Items.Add(new MenuItem { Header = "Dark" });
                parent.ApplyTemplate();
                popup = parent.Template.FindName("Submenu", parent) is Popup;
                arrow = parent.Template.FindName("Arrow", parent) is TextBlock { Visibility: Visibility.Visible };
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.True(popup);
        Assert.True(arrow);
    }

    [Fact]
    public void Widget_settings_view_shows_one_field_per_visible_option()
    {
        Exception? failure = null;
        var boxes = 0;
        var combos = 0;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var spec = new WidgetSpec { Kind = WidgetSpec.Pomodoro };
                var view = new WinDock.Views.WidgetSettingsView { DataContext = new WidgetSettings(spec, () => { }) };
                view.Measure(new Size(800, 2000));
                view.Arrange(new Rect(0, 0, 800, 2000));
                view.UpdateLayout();
                boxes = Descendants(view).OfType<TextBox>().Count(b => b.Visibility == Visibility.Visible);
                combos = Descendants(view).OfType<ComboBox>().Count(c => c.Visibility == Visibility.Visible);
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Equal(4, boxes);
        Assert.Equal(1, combos);
    }

    [Fact]
    public void Pomodoro_mode_view_draws_both_cards_with_their_timelines()
    {
        Exception? failure = null;
        var titles = new List<string>();
        var bars = 0;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var view = new WinDock.Views.PomodoroModeView { DataContext = new PomodoroModes(new WidgetSpec { Kind = WidgetSpec.Pomodoro }, () => { }) };
                view.Measure(new Size(760, 2000));
                view.Arrange(new Rect(0, 0, 760, 2000));
                view.UpdateLayout();
                titles = [.. Descendants(view).OfType<TextBlock>().Select(t => t.Text).Where(t => t is "Classic" or "Smart")];
                bars = Descendants(view).OfType<Border>().Count(b => b.Height == 12);
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Equal(["Classic", "Smart"], titles);
        Assert.Equal(6, bars);
    }

    [Fact]
    public void Widget_settings_page_puts_the_mode_cards_above_the_options()
    {
        Exception? failure = null;
        var titles = new List<string>();
        var boxes = 0;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var page = new WinDock.Views.WidgetSettingsPage { DataContext = new WidgetSettings(new WidgetSpec { Kind = WidgetSpec.Pomodoro }, () => { }) };
                page.Measure(new Size(760, 3000));
                page.Arrange(new Rect(0, 0, 760, 3000));
                page.UpdateLayout();
                titles = [.. Descendants(page).OfType<TextBlock>().Select(t => t.Text).Where(t => t is "Classic" or "Smart" or "OPTIONS")];
                boxes = Descendants(page).OfType<TextBox>().Count(b => b.Visibility == Visibility.Visible);
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Equal(["Classic", "Smart", "OPTIONS"], titles);
        Assert.Equal(4, boxes);
    }

    [Fact]
    public void Cs2_panel_shows_the_countdown_and_both_defuse_options_while_the_bomb_is_planted()
    {
        Exception? failure = null;
        var texts = new List<string>();
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                WinDock.Services.Cs2Gsi.Shared.Apply("""{"auth":{"token":"TOKEN"},"round":{"bomb":"planted"},"phase_countdowns":{"phase":"bomb","phase_ends_in":"30"},"player":{"team":"CT","state":{"defusekit":true}}}""".Replace("TOKEN", WinDock.Services.Cs2Gsi.Token));
                var panel = new WinDock.Views.Cs2Panel(true);
                var content = (FrameworkElement)panel.Content;
                content.Measure(new Size(600, 2000));
                content.Arrange(new Rect(0, 0, 600, 2000));
                content.UpdateLayout();
                texts = [.. Descendants(content).OfType<TextBlock>().Select(t => t.Text)];
                panel.Close();
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Contains(texts, t => t is "30 s" or "29 s");
        Assert.Contains(texts, t => t.StartsWith('+') && t.EndsWith("s"));
        Assert.True(texts.Count >= 5);
    }

    static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var deeper in Descendants(child)) yield return deeper;
        }
    }
}
