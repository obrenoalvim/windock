using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class CounterTests
{
    static readonly DateOnly Today = new(2026, 12, 24);

    static CounterWidget Widget(string? text = null) => new("c", new WidgetSpec { Kind = WidgetSpec.Counter, Text = text });

    static string Saved(params CounterItem[] items) => Counters.Format(items)!;

    [Fact]
    public void Values_and_steps_stay_inside_their_limits()
    {
        Assert.Equal(Counters.Limit, Counters.Bound(1_000_000));
        Assert.Equal(-Counters.Limit, Counters.Bound(-1_000_000));
        Assert.Equal(1, Counters.ClampStep(0));
        Assert.Equal(1000, Counters.ClampStep(1001));
        var item = Counters.Create("A", Today) with { Value = 999_990, Step = 50 };
        Assert.Equal(Counters.Limit, Counters.Shift(item, 50).Value);
        Assert.Equal(999_940, Counters.Shift(item, -50).Value);
    }

    [Fact]
    public void A_name_cut_inside_an_emoji_keeps_only_whole_characters()
    {
        Assert.Equal(new string('a', 29), Counters.Clean(new string('a', 29) + "😀"));
        Assert.Equal(new string('a', 7), Counters.Short(new string('a', 7) + "😀"));
    }

    [Fact]
    public void Names_are_cut_at_30_letters_and_line_breaks_become_spaces()
    {
        Assert.Equal(new string('a', 30), Counters.Clean(new string('a', 40)));
        Assert.Equal("Linha um  Linha dois", Counters.Clean("Linha um\r\nLinha dois"));
    }

    [Fact]
    public void Saved_counters_keep_special_names_and_the_other_counters_intact()
    {
        var items = new List<CounterItem>
        {
            new("Água | \"fria\"\nagora", 5, 10, true, Today),
            new("Ok", -3, 1, false, null)
        };
        var back = Counters.Parse(Counters.Format(items));
        Assert.Equal(new CounterItem("Água | \"fria\" agora", 5, 10, true, Today), back[0]);
        Assert.Equal(items[1], back[1]);
    }

    [Theory]
    [InlineData("lixo")]
    [InlineData("{")]
    [InlineData("5")]
    [InlineData("[null]")]
    [InlineData("")]
    public void Unreadable_text_loads_as_an_empty_list(string text) => Assert.Empty(Counters.Parse(text));

    [Fact]
    public void Missing_text_loads_as_an_empty_list() => Assert.Empty(Counters.Parse(null));

    [Fact]
    public void Loaded_counters_are_clamped_and_only_six_are_kept()
    {
        var items = Enumerable.Range(0, 7).Select(i => new CounterItem($"C{i}", 2_000_000, 0, false, null));
        var back = Counters.Parse(Counters.Format(items));
        Assert.Equal(Counters.MaxCounters, back.Count);
        Assert.All(back, c => Assert.Equal(new { Value = Counters.Limit, Step = 1 }, new { c.Value, c.Step }));
    }

    [Fact]
    public void Daily_counter_goes_back_to_zero_on_the_next_day_and_stays_there()
    {
        var turned = Counters.Turn(new CounterItem("A", 7, 1, true, Today.AddDays(-1)), Today);
        Assert.Equal(new CounterItem("A", 0, 1, true, Today), turned);
        Assert.Equal(turned, Counters.Turn(turned, Today));
    }

    [Fact]
    public void Daily_counter_resets_once_after_days_with_the_pc_off()
    {
        var turned = Counters.Turn(new CounterItem("A", 7, 1, true, Today.AddDays(-9)), Today);
        Assert.Equal(new CounterItem("A", 0, 1, true, Today), turned);
    }

    [Fact]
    public void Same_day_or_a_clock_that_went_back_keeps_the_value()
    {
        Assert.Equal(7, Counters.Turn(new CounterItem("A", 7, 1, true, Today), Today).Value);
        Assert.Equal(7, Counters.Turn(new CounterItem("A", 7, 1, true, Today.AddDays(2)), Today).Value);
    }

    [Fact]
    public void Counter_without_daily_reset_keeps_its_value_on_a_new_day()
    {
        Assert.Equal(7, Counters.Turn(new CounterItem("A", 7, 1, false, Today.AddDays(-1)), Today).Value);
    }

    [Fact]
    public void Wheel_over_the_counter_changes_nothing()
    {
        var widget = Widget(Saved(new CounterItem("A", 3, 1, false, null)));
        var before = widget.Spec.Text;
        Assert.False(widget.Wheel(3));
        Assert.Equal(before, widget.Spec.Text);
        Assert.Equal(3, widget.Items[0].Value);
    }

    [Fact]
    public void Widget_stops_adding_at_six_counters()
    {
        var widget = Widget();
        for (var i = 0; i < 8; i++) widget.Add();
        Assert.Equal(Counters.MaxCounters, widget.Items.Count);
    }

    [Fact]
    public void Steps_are_per_counter_and_move_the_value()
    {
        var widget = Widget(Saved(new CounterItem("A", 0, 1, false, null)));
        widget.SetStep(0, 250);
        widget.Nudge(0, 1);
        widget.Nudge(0, -1);
        widget.Nudge(0, 1);
        Assert.Equal(250, widget.Items[0].Value);
    }

    [Fact]
    public void Face_shows_the_first_counter_and_the_tip_lists_them_all()
    {
        var widget = Widget();
        widget.Add();
        widget.Rename(0, "Água");
        widget.Nudge(0, 1);
        widget.Add();
        widget.Rename(1, "Bia");
        Assert.Equal("1", widget.Face!.Value);
        Assert.Equal("Água", widget.Face.Caption);
        Assert.Equal("Água: 1, Bia: 0", widget.Tip);
    }

    [Fact]
    public void Tick_on_a_new_day_resets_daily_counters_saves_them_and_tells_the_panel_once()
    {
        var widget = Widget(Saved(new CounterItem("A", 7, 1, true, Today.AddDays(-1))));
        var saves = 0;
        var turns = 0;
        widget.Edited += _ => saves++;
        widget.Changed += () => turns++;
        widget.Tick(new DateTime(2026, 12, 24, 0, 30, 0));
        Assert.Equal(new CounterItem("A", 0, 1, true, Today), widget.Items[0]);
        widget.Tick(new DateTime(2026, 12, 24, 9, 0, 0));
        Assert.Equal((1, 1), (saves, turns));
    }

    [Fact]
    public void Tick_with_a_clock_that_went_back_keeps_the_value()
    {
        var widget = Widget(Saved(new CounterItem("A", 7, 1, true, Today)));
        var saves = 0;
        widget.Edited += _ => saves++;
        widget.Tick(new DateTime(2026, 12, 20, 9, 0, 0));
        Assert.Equal(7, widget.Items[0].Value);
        Assert.Equal(0, saves);
    }

    [Fact]
    public void Panel_names_its_controls_after_the_counter_and_hides_add_at_six()
    {
        var widget = Widget(Saved(Enumerable.Range(0, 6).Select(i => new CounterItem($"Água {i}", 0, 1, false, null)).ToArray()));
        List<string> named = [];
        Button? add = null;
        RunPanel(widget, body =>
        {
            named = Descendants(body).OfType<Button>().Select(b => AutomationProperties.GetName(b)).ToList();
            add = Descendants(body).OfType<Button>().First(b => b.Content is Border { Child: TextBlock label } && label.Text == Loc.T("counterAdd"));
        });
        Assert.Contains(Loc.F("counterPlusOf", "Água 0"), named);
        Assert.Contains(Loc.F("counterResetOf", "Água 5"), named);
        Assert.Equal(Visibility.Collapsed, add!.Visibility);
    }

    [Fact]
    public void An_open_panel_shows_the_new_value_when_the_day_turns()
    {
        var widget = Widget(Saved(new CounterItem("A", 7, 1, true, Today.AddDays(-1))));
        List<string> before = [];
        List<string> after = [];
        RunPanel(widget, body =>
        {
            before = Numbers(body);
            widget.Tick(new DateTime(2026, 12, 24, 0, 5, 0));
            after = Numbers(body);
        });
        Assert.Equal(new[] { "7" }, before);
        Assert.Equal(new[] { "0" }, after);
    }

    [Fact]
    public void Day_turn_drops_the_pending_undo()
    {
        var widget = Widget(Saved(new CounterItem("A", 7, 1, true, Today.AddDays(-1))));
        Visibility pending = default;
        Visibility turned = default;
        RunPanel(widget, body =>
        {
            var reset = Descendants(body).OfType<Button>().Single(b => AutomationProperties.GetName(b) == Loc.F("counterResetOf", "A"));
            reset.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            var undo = Descendants(body).OfType<Button>().First(b => b.Content is Border { Child: TextBlock label } && label.Text == Loc.T("counterUndo"));
            pending = undo.Visibility;
            widget.Tick(new DateTime(2026, 12, 24, 0, 5, 0));
            turned = undo.Visibility;
        });
        Assert.Equal((Visibility.Visible, Visibility.Collapsed), (pending, turned));
    }

    [Theory]
    [InlineData("0", "1")]
    [InlineData("5000", "1000")]
    [InlineData("", "25")]
    public void Step_box_shows_the_saved_step_when_it_loses_focus(string typed, string expected)
    {
        var widget = Widget(Saved(new CounterItem("A", 0, 25, false, null)));
        var shown = "";
        RunPanel(widget, body =>
        {
            var step = Descendants(body).OfType<TextBox>().Single(b => AutomationProperties.GetName(b) == Loc.F("counterStepOf", 1));
            step.Text = typed;
            step.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent));
            shown = step.Text;
        });
        Assert.Equal(expected, shown);
        Assert.Equal(expected, widget.Items[0].Step.ToString());
    }

    static List<string> Numbers(DependencyObject body) =>
        Descendants(body).OfType<TextBlock>().Where(t => t.FontSize == 22).Select(t => t.Text).ToList();

    static void RunPanel(CounterWidget widget, Action<FrameworkElement> check)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var panel = new WinDock.Views.CounterPanel(widget, true);
                var body = (FrameworkElement)panel.Content;
                body.Measure(new Size(400, 900));
                body.Arrange(new Rect(0, 0, 400, 900));
                body.UpdateLayout();
                check(body);
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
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
