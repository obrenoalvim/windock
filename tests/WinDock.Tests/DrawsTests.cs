using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class DrawsTests
{
    [Fact]
    public void Options_drop_blank_and_repeated_lines_and_keep_special_text()
    {
        var back = Draws.Options("Ana; \"Bia\" | 50%\r\n\n   \nAna\nBia\n");
        Assert.Equal(new[] { "Ana; \"Bia\" | 50%", "Ana", "Bia" }, back);
    }

    [Fact]
    public void Options_cut_each_line_at_60_letters_and_stop_at_50_lines()
    {
        var lines = Enumerable.Range(0, 60).Select(i => $"{i:00}" + new string('x', 70));
        var back = Draws.Options(string.Join('\n', lines));
        Assert.Equal(Draws.MaxOptions, back.Count);
        Assert.All(back, option => Assert.Equal(Draws.MaxOption, option.Length));
    }

    [Fact]
    public void An_option_cut_inside_an_emoji_keeps_only_whole_characters()
    {
        Assert.Equal(new string('a', 59), Draws.Options(new string('a', 59) + "😀").Single());
    }

    [Theory]
    [InlineData(1, 6)]
    [InlineData(0, 6)]
    [InlineData(101, 6)]
    [InlineData(-3, 6)]
    [InlineData(double.NaN, 6)]
    [InlineData(2, 2)]
    [InlineData(100, 100)]
    [InlineData(7.9, 7)]
    public void Sides_outside_the_range_or_invalid_go_back_to_the_default(double value, int expected) =>
        Assert.Equal(expected, Draws.Sides(value));

    [Fact]
    public void Unknown_mode_is_coin()
    {
        Assert.Equal(Draws.Coin, Draws.Mode("xpto"));
        Assert.Equal(Draws.Coin, Draws.Mode(null));
        Assert.Equal(Draws.Die, Draws.Mode(Draws.Die));
    }

    [Fact]
    public void Coin_flips_between_two_faces()
    {
        Assert.True(Draws.Heads(n => { Assert.Equal(2, n); return 0; }));
        Assert.False(Draws.Heads(_ => 1));
    }

    [Fact]
    public void Die_stays_between_one_and_the_number_of_sides()
    {
        Assert.Equal(6, Draws.Roll(6, n => { Assert.Equal(6, n); return n - 1; }));
        Assert.Equal(1, Draws.Roll(6, _ => 0));
        Assert.Equal(100, Draws.Roll(100, n => n - 1));
        Assert.Equal(1, Draws.Roll(2, _ => 0));
    }

    [Fact]
    public void Pick_refuses_fewer_than_two_options()
    {
        Assert.Null(Draws.Pick(["A"], new HashSet<string>(), false, _ => 0));
    }

    [Fact]
    public void Unique_draw_does_not_repeat_until_the_list_is_empty()
    {
        string[] options = ["A", "B", "C"];
        var drawn = new HashSet<string>();
        var picks = Enumerable.Range(0, 3).Select(_ => Draws.Pick(options, drawn, true, n => n - 1)).ToList();
        Assert.Equal(options, picks.OrderBy(p => p));
        Assert.Null(Draws.Pick(options, drawn, true, n => n - 1));
        Assert.Equal(3, drawn.Count);
    }

    [Fact]
    public void Draw_without_unique_can_repeat_and_leaves_the_drawn_set_alone()
    {
        var drawn = new HashSet<string>();
        Assert.Equal("A", Draws.Pick(["A", "B"], drawn, false, _ => 0));
        Assert.Equal("A", Draws.Pick(["A", "B"], drawn, false, _ => 0));
        Assert.Empty(drawn);
    }

    [Fact]
    public void Widget_keeps_the_last_five_results_newest_first()
    {
        var widget = new DrawWidget("d", new WidgetSpec { Kind = WidgetSpec.Draw, Mode = Draws.Die });
        for (var i = 0; i < 7; i++) Assert.NotNull(widget.Roll());
        Assert.Equal(5, widget.Recent.Count);
        Assert.All(widget.Recent, r => Assert.InRange(int.Parse(r), 1, Draws.DefaultSides));
        Assert.Equal(Loc.F("drawLast", widget.Recent[0]), widget.Tip);
    }

    [Fact]
    public void Widget_list_stops_when_everyone_came_up_and_restart_draws_again()
    {
        var widget = new DrawWidget("d", new WidgetSpec { Kind = WidgetSpec.Draw });
        widget.SetMode(Draws.List);
        widget.SetOptions("A\nB");
        widget.Unique = true;
        Assert.NotNull(widget.Roll());
        Assert.NotNull(widget.Roll());
        Assert.Null(widget.Roll());
        Assert.True(widget.AllDrawn);
        widget.Restart();
        Assert.False(widget.AllDrawn);
        Assert.NotNull(widget.Roll());
    }

    [Fact]
    public void Widget_list_with_one_option_does_not_draw()
    {
        var widget = new DrawWidget("d", new WidgetSpec { Kind = WidgetSpec.Draw });
        widget.SetMode(Draws.List);
        widget.SetOptions("Só uma");
        Assert.Null(widget.Roll());
        Assert.Empty(widget.Recent);
    }

    [Fact]
    public void Saved_options_survive_special_characters_and_line_breaks()
    {
        const string text = "Ana; \"Bia\" | 50%\nCarlos\\n\n\u00c7a\u00ed";
        var widget = new DrawWidget("d", new WidgetSpec { Kind = WidgetSpec.Draw });
        widget.SetOptions(text);
        var back = JsonSerializer.Deserialize<WidgetSpec>(JsonSerializer.Serialize(widget.Spec));
        Assert.Equal(text, back!.Text);
        Assert.Equal(new[] { "Ana; \"Bia\" | 50%", "Carlos\\n", "\u00c7a\u00ed" }, Draws.Options(back.Text));
    }

    [Fact]
    public void Draw_panel_marks_the_result_for_the_narrator_and_names_its_controls()
    {
        Exception? failure = null;
        List<string> announced = [];
        var rolled = "";
        var named = new List<string>();
        var thread = new Thread(() =>
        {
            try
            {
                var app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                if (app.Resources.MergedDictionaries.Count == 0)
                    app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/WinDock;component/Themes/Theme.xaml") });
                var draw = new DrawWidget("draw", new WidgetSpec { Kind = WidgetSpec.Draw });
                rolled = draw.Roll()!;
                var panel = new WinDock.Views.DrawPanel(draw, true);
                var body = (FrameworkElement)panel.Content;
                body.Measure(new Size(400, 600));
                body.Arrange(new Rect(0, 0, 400, 600));
                body.UpdateLayout();
                announced = Descendants(body).OfType<TextBlock>()
                    .Where(t => AutomationProperties.GetLiveSetting(t) == AutomationLiveSetting.Assertive)
                    .Select(t => UIElementAutomationPeer.CreatePeerForElement(t).GetName())
                    .ToList();
                named = Descendants(body).OfType<UIElement>()
                    .Where(e => e is Button or ComboBox or Slider)
                    .Select(e => UIElementAutomationPeer.CreatePeerForElement(e)?.GetName() ?? "")
                    .ToList();
            }
            catch (Exception e) { failure = e; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
        Assert.Contains(rolled, Assert.Single(announced));
        Assert.Contains(Loc.T("drawRoll"), named);
        Assert.Contains(Loc.T("drawMode"), named);
        Assert.Contains(Loc.T("drawSides"), named);
    }

    static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var deeper in Descendants(child)) yield return deeper;
        }
    }
}
