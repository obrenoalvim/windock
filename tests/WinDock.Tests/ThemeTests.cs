using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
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

    [Theory]
    [InlineData(null)]
    [InlineData("speed kmh mph")]
    public void Units_panel_opens_with_the_saved_pair(string? saved)
    {
        Exception? failure = null;
        var selected = 0;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var panel = new WinDock.Views.UnitsPanel(new UnitsWidget("units", new WidgetSpec { Kind = WidgetSpec.Units, Text = saved }), true);
                var body = (FrameworkElement)panel.Content;
                body.Measure(new Size(400, 600));
                body.Arrange(new Rect(0, 0, 400, 600));
                body.UpdateLayout();
                selected = Descendants(body).OfType<ComboBox>().Count(c => c.SelectedIndex >= 0);
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Equal(3, selected);
    }

    [Fact]
    public void Calc_panel_opens_with_one_field_and_the_recent_expressions()
    {
        Exception? failure = null;
        var fields = 0;
        var rows = 0;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var calc = new CalcWidget("calc", new WidgetSpec { Kind = WidgetSpec.Calc });
                calc.Remember("2 + 2");
                var panel = new WinDock.Views.CalcPanel(calc, true);
                var body = (FrameworkElement)panel.Content;
                body.Measure(new Size(400, 600));
                body.Arrange(new Rect(0, 0, 400, 600));
                body.UpdateLayout();
                fields = Descendants(body).OfType<TextBox>().Count();
                rows = Descendants(body).OfType<TextBlock>().Count(t => t.Text == "2 + 2");
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Equal(1, fields);
        Assert.Equal(1, rows);
    }

    [Fact]
    public void Password_panel_opens_with_a_ready_password_and_its_options()
    {
        Exception? failure = null;
        var checks = 0;
        var sliders = 0;
        var shown = 0;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var password = new PasswordWidget("pw", new WidgetSpec { Kind = WidgetSpec.Password });
                var panel = new WinDock.Views.PasswordPanel(password, true);
                var body = (FrameworkElement)panel.Content;
                body.Measure(new Size(400, 600));
                body.Arrange(new Rect(0, 0, 400, 600));
                body.UpdateLayout();
                checks = Descendants(body).OfType<CheckBox>().Count();
                sliders = Descendants(body).OfType<Slider>().Count();
                shown = Descendants(body).OfType<TextBlock>().Count(t => t.TextWrapping == TextWrapping.Wrap && t.Text.Length == Passwords.DefaultLength);
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Equal(4, checks);
        Assert.Equal(1, sliders);
        Assert.Equal(1, shown);
    }

    [Fact]
    public void Qr_panel_opens_empty_with_its_hint_and_a_text_box()
    {
        Exception? failure = null;
        var boxes = 0;
        var hints = 0;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var qr = new QrWidget("qr", new WidgetSpec { Kind = WidgetSpec.QrCode });
                var panel = new WinDock.Views.QrPanel(qr, true);
                var body = (FrameworkElement)panel.Content;
                body.Measure(new Size(400, 600));
                body.Arrange(new Rect(0, 0, 400, 600));
                body.UpdateLayout();
                boxes = Descendants(body).OfType<TextBox>().Count();
                hints = Descendants(body).OfType<TextBlock>().Count(t => t.Text == Loc.T("qrEmpty"));
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Equal(1, boxes);
        Assert.Equal(1, hints);
    }

    [Fact]
    public void Disk_panel_lists_each_drive_once()
    {
        Exception? failure = null;
        var rows = 0;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var disk = new DiskWidget("disk", new WidgetSpec { Kind = WidgetSpec.Disk });
                disk.Show([new Disk(@"Q:\", "Data", 50, 100), new Disk(@"R:\", "", 10, 20)]);
                var panel = new WinDock.Views.DiskPanel(disk, true);
                var body = (FrameworkElement)panel.Content;
                body.Measure(new Size(400, 600));
                body.Arrange(new Rect(0, 0, 400, 600));
                body.UpdateLayout();
                rows = Descendants(body).OfType<TextBlock>().Count(t => t.Text is "Q:" or "R:");
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Equal(2, rows);
    }

    [Fact]
    public void Reminders_panel_opens_empty_with_its_message_and_two_boxes()
    {
        Exception? failure = null;
        var boxes = 0;
        var empty = 0;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var reminders = new ReminderWidget("rem", new WidgetSpec { Kind = WidgetSpec.Reminders });
                var panel = new WinDock.Views.ReminderPanel(reminders, true);
                var body = (FrameworkElement)panel.Content;
                body.Measure(new Size(400, 600));
                body.Arrange(new Rect(0, 0, 400, 600));
                body.UpdateLayout();
                boxes = Descendants(body).OfType<TextBox>().Count();
                empty = Descendants(body).OfType<TextBlock>().Count(t => t.Text == Loc.T("reminderNone"));
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Equal(2, boxes);
        Assert.Equal(1, empty);
    }

    [Fact]
    public void Habits_panel_opens_empty_with_its_message_and_name_box()
    {
        Exception? failure = null;
        var boxes = 0;
        var empty = 0;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var habits = new HabitWidget("hab", new WidgetSpec { Kind = WidgetSpec.Habits });
                var panel = new WinDock.Views.HabitPanel(habits, true);
                var body = (FrameworkElement)panel.Content;
                body.Measure(new Size(400, 600));
                body.Arrange(new Rect(0, 0, 400, 600));
                body.UpdateLayout();
                boxes = Descendants(body).OfType<TextBox>().Count();
                empty = Descendants(body).OfType<TextBlock>().Count(t => t.Text == Loc.T("habitNone"));
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Equal(1, boxes);
        Assert.Equal(1, empty);
    }

    [Fact]
    public void Habits_panel_tells_the_narrator_each_day_and_which_habit_is_deleted()
    {
        Exception? failure = null;
        List<string> names = [];
        var today = DateOnly.FromDateTime(DateTime.Now);
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var habits = new HabitWidget("hab", new WidgetSpec { Kind = WidgetSpec.Habits, Text = Habits.Format([new Habit("Água", [today])]) });
                var panel = new WinDock.Views.HabitPanel(habits, true);
                var body = (FrameworkElement)panel.Content;
                body.Measure(new Size(400, 600));
                body.Arrange(new Rect(0, 0, 400, 600));
                body.UpdateLayout();
                names = [.. Descendants(body).OfType<Button>().Select(b => System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(b).GetName())];
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        var culture = Loc.Instance.Culture;
        Assert.Contains($"{today.ToString("D", culture)}: {Loc.T("habitDone")}", names);
        Assert.Contains($"{today.AddDays(-1).ToString("D", culture)}: {Loc.T("habitTodo")}", names);
        Assert.Contains(Loc.F("habitDelete", "Água"), names);
        Assert.Equal(8, names.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Clipboard_panel_opens_empty_and_with_items(bool withItems)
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
                var history = new ClipHistory();
                if (withItems)
                {
                    history.Add("primeiro");
                    history.Add("segundo");
                }
                var panel = new WinDock.Views.ClipboardPanel(new ClipboardWidget("clip", new WidgetSpec { Kind = WidgetSpec.Clipboard }, history), true);
                var body = (FrameworkElement)panel.Content;
                body.Measure(new Size(400, 600));
                body.Arrange(new Rect(0, 0, 400, 600));
                body.UpdateLayout();
                texts = Descendants(body).OfType<TextBlock>().Select(t => t.Text).ToList();
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        if (withItems)
        {
            Assert.Contains("primeiro", texts);
            Assert.Contains("segundo", texts);
            Assert.DoesNotContain(Loc.T("clipEmpty"), texts);
        }
        else
        {
            Assert.Contains(Loc.T("clipEmpty"), texts);
        }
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
