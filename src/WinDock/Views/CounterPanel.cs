using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class CounterPanel : Flyout
{
    sealed record View(StackPanel Root, TextBox Name, TextBox Step, TextBlock Number, CheckBox Daily, Button Minus, Button Plus, Button Reset, Button Up, Button Remove);

    readonly CounterWidget widget;
    readonly StackPanel rows = new();
    readonly List<View> views = [];
    readonly TextBlock empty;
    readonly Button add;
    readonly Button undo;
    IReadOnlyList<CounterItem>? before;

    public CounterPanel(CounterWidget widget, bool dark) : base(dark)
    {
        this.widget = widget;

        empty = Text(Loc.T("counterNone"), 11, muted: true);
        empty.TextWrapping = TextWrapping.Wrap;
        empty.TextTrimming = TextTrimming.None;
        empty.Margin = new Thickness(0, 0, 0, 8);
        add = Tool(Loc.T("counterAdd"), () => Apply(widget.Add, rebuild: true));
        undo = Tool(Loc.T("counterUndo"), Undo);
        undo.Margin = new Thickness(0, 8, 0, 0);

        var title = Text(Loc.T("widget_counter"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        var scroll = new ScrollViewer { Content = rows, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        SetBody(new StackPanel { Width = 300, Children = { title, empty, scroll, add, undo } });
        Refresh(rebuild: true);

        Action refresh = () =>
        {
            before = null;
            Refresh();
        };
        widget.Changed += refresh;
        Closed += (_, _) => widget.Changed -= refresh;
    }

    void Apply(Action change, int? announce = null, bool undoable = false, bool rebuild = false)
    {
        var saved = widget.Items;
        change();
        before = undoable ? saved : null;
        Refresh(rebuild);
        if (announce is { } index && index < views.Count)
            UIElementAutomationPeer.CreatePeerForElement(views[index].Number)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    void Undo()
    {
        if (before is not { } previous) return;
        Apply(() => widget.Restore(previous), rebuild: true);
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
                var view = Row(i, items[i]);
                views.Add(view);
                rows.Children.Add(view.Root);
            }
        }
        else
        {
            for (var i = 0; i < items.Count; i++) Show(views[i], items[i], i);
        }
        empty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        add.Visibility = items.Count < Counters.MaxCounters ? Visibility.Visible : Visibility.Collapsed;
        undo.Visibility = before is null ? Visibility.Collapsed : Visibility.Visible;
    }

    View Row(int index, CounterItem item)
    {
        var name = Field(new TextBox { Text = item.Name, MaxLength = Counters.MaxName, Margin = new Thickness(0, 0, 0, 6) });
        AutomationProperties.SetName(name, Loc.F("counterNameOf", index + 1));
        name.TextChanged += (_, _) => Apply(() => widget.Rename(index, name.Text));

        var number = Text("", 22, font: Display);
        number.TextAlignment = TextAlignment.Center;
        number.TextTrimming = TextTrimming.None;
        number.HorizontalAlignment = HorizontalAlignment.Center;
        AutomationProperties.SetLiveSetting(number, AutomationLiveSetting.Assertive);
        var minus = Tool("−", () => Apply(() => widget.Nudge(index, -1), announce: index));
        var plus = Tool("+", () => Apply(() => widget.Nudge(index, 1), announce: index));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Children = { minus, plus } };
        DockPanel.SetDock(buttons, Dock.Right);
        var value = new DockPanel { Children = { buttons, number } };

        var step = Field(new TextBox { Text = item.Step.ToString(CultureInfo.InvariantCulture), Width = 56, MaxLength = 4, HorizontalAlignment = HorizontalAlignment.Left });
        AutomationProperties.SetName(step, Loc.F("counterStepOf", index + 1));
        step.TextChanged += (_, _) =>
        {
            if (int.TryParse(step.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var by) && by != widget.Items[index].Step) Apply(() => widget.SetStep(index, by));
        };
        step.LostFocus += (_, _) =>
        {
            var items = widget.Items;
            if (index < items.Count) step.Text = items[index].Step.ToString(CultureInfo.InvariantCulture);
        };
        var stepLabel = Text(Loc.T("counterStep"), 10, muted: true);
        stepLabel.Margin = new Thickness(0, 0, 6, 0);
        var stepRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0), Children = { stepLabel, step } };

        var daily = new CheckBox { Content = Loc.T("counterDaily"), IsChecked = item.Daily, Foreground = Ink, Margin = new Thickness(0, 6, 0, 0) };
        daily.Click += (_, _) => Apply(() => widget.SetDaily(index, daily.IsChecked == true));

        var reset = Tool(Loc.T("counterReset"), () => Apply(() => widget.Zero(index), announce: index, undoable: true));
        var up = Tool(Loc.T("counterUp"), () => Apply(() => widget.MoveUp(index), rebuild: true));
        var remove = Tool(Loc.T("counterRemove"), () => Apply(() => widget.Remove(index), rebuild: true, undoable: true));
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0), Children = { reset, up, remove } };

        var root = new StackPanel { Margin = new Thickness(0, 0, 0, 12), Children = { name, value, stepRow, daily, tools } };
        var view = new View(root, name, step, number, daily, minus, plus, reset, up, remove);
        Show(view, item, index);
        return view;
    }

    void Show(View view, CounterItem item, int index)
    {
        var shown = Counters.Shown(item.Value);
        view.Number.Text = shown;
        AutomationProperties.SetName(view.Number, Loc.F("counterValueOf", item.Name, shown));
        AutomationProperties.SetName(view.Minus, Loc.F("counterMinusOf", item.Name));
        AutomationProperties.SetName(view.Plus, Loc.F("counterPlusOf", item.Name));
        AutomationProperties.SetName(view.Reset, Loc.F("counterResetOf", item.Name));
        AutomationProperties.SetName(view.Up, Loc.F("counterUpOf", item.Name));
        AutomationProperties.SetName(view.Remove, Loc.F("counterRemoveOf", item.Name));
        view.Up.IsEnabled = index > 0;
    }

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
