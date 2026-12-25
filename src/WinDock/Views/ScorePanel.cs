using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class ScorePanel : Flyout
{
    sealed record View(StackPanel Root, TextBox Name, TextBlock Marker, TextBlock Points, Button Minus, Button Plus, Button Remove);

    readonly ScoreWidget widget;
    readonly StackPanel rows = new();
    readonly List<View> views = [];
    readonly Button add;
    readonly Button step;
    readonly Button undo;

    public ScorePanel(ScoreWidget widget, bool dark) : base(dark)
    {
        this.widget = widget;

        add = Tool(Loc.T("scoreAdd"), () => Apply(widget.Add, rebuild: true));
        step = Tool("", () => Apply(() => widget.SetStep(Scores.Next(widget.Step))));
        var reset = Tool(Loc.T("scoreReset"), () => Apply(widget.Zero));
        undo = Tool(Loc.T("scoreUndo"), () => Apply(widget.Undo, rebuild: true));
        undo.Margin = new Thickness(0, 8, 0, 0);

        var title = Text(Loc.T("widget_score"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        var scroll = new ScrollViewer { Content = rows, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0), Children = { step, reset } };
        SetBody(new StackPanel { Width = 300, Children = { title, scroll, add, tools, undo } });
        Refresh(rebuild: true);
    }

    void Apply(Action change, int? announce = null, bool rebuild = false)
    {
        change();
        Refresh(rebuild);
        if (announce is { } index && index < views.Count)
            UIElementAutomationPeer.CreatePeerForElement(views[index].Points)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    void Refresh(bool rebuild = false)
    {
        var items = widget.Items;
        if (rebuild || items.Count != views.Count)
        {
            views.Clear();
            rows.Children.Clear();
            for (var i = 0; i < items.Count; i++)
            {
                var view = Row(i, items);
                views.Add(view);
                rows.Children.Add(view.Root);
            }
        }
        else
        {
            for (var i = 0; i < items.Count; i++) Show(views[i], i, items);
        }
        add.Visibility = items.Count < Scores.MaxPlayers ? Visibility.Visible : Visibility.Collapsed;
        var stepLabel = Loc.F("scoreStep", widget.Step);
        SetLabel(step, stepLabel);
        AutomationProperties.SetName(step, stepLabel);
        undo.Visibility = widget.CanUndo ? Visibility.Visible : Visibility.Collapsed;
    }

    View Row(int index, IReadOnlyList<ScoreItem> items)
    {
        var name = Field(new TextBox { Text = items[index].Name, MaxLength = Scores.MaxName, Margin = new Thickness(0, 0, 0, 6) });
        AutomationProperties.SetName(name, Loc.F("scoreNameOf", index + 1));
        name.TextChanged += (_, _) => Apply(() => widget.Rename(index, name.Text));
        name.LostFocus += (_, _) =>
        {
            var current = widget.Items;
            if (index < current.Count) name.Text = current[index].Name;
        };

        var marker = Glyph("", 12);
        marker.Width = 16;
        DockPanel.SetDock(marker, Dock.Left);
        var number = Text("", 22, font: Display);
        number.TextAlignment = TextAlignment.Center;
        number.TextTrimming = TextTrimming.None;
        number.HorizontalAlignment = HorizontalAlignment.Center;
        AutomationProperties.SetLiveSetting(number, AutomationLiveSetting.Assertive);
        var minus = Tool("−", () => Apply(() => widget.Nudge(index, -1), announce: index));
        var plus = Tool("+", () => Apply(() => widget.Nudge(index, 1), announce: index));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Children = { minus, plus } };
        DockPanel.SetDock(buttons, Dock.Right);
        var value = new DockPanel { Children = { buttons, marker, number } };

        var remove = Tool(Loc.T("scoreRemove"), () => Apply(() => widget.Remove(index), rebuild: true));
        var root = new StackPanel { Margin = new Thickness(0, 0, 0, 12), Children = { name, value, remove } };
        var view = new View(root, name, marker, number, minus, plus, remove);
        Show(view, index, items);
        return view;
    }

    void Show(View view, int index, IReadOnlyList<ScoreItem> items)
    {
        var item = items[index];
        var shown = Scores.Shown(item.Points);
        var leader = index == Scores.Leader(items);
        view.Marker.Text = leader ? ScoreWidget.ScoreGlyph : "";
        view.Points.Text = shown;
        AutomationProperties.SetName(view.Points, Loc.F(leader ? "scoreLeaderOf" : "scoreValueOf", item.Name, shown));
        AutomationProperties.SetName(view.Minus, Loc.F("scoreMinusOf", item.Name));
        AutomationProperties.SetName(view.Plus, Loc.F("scorePlusOf", item.Name));
        AutomationProperties.SetName(view.Remove, Loc.F("scoreRemoveOf", item.Name));
        view.Remove.Visibility = items.Count > Scores.MinPlayers ? Visibility.Visible : Visibility.Collapsed;
    }

    static void SetLabel(Button button, string text) => ((TextBlock)((Border)button.Content).Child).Text = text;

    Button Tool(string label, Action click)
    {
        var button = Bare(new Border
        {
            Padding = new Thickness(8, 4, 8, 4),
            CornerRadius = new CornerRadius(8),
            BorderBrush = Track,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 6, 0),
            Child = Text(label, 11)
        }, "", click);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            click();
        };
        return button;
    }
}
