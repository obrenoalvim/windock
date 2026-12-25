using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class PowerPanel : Flyout
{
    readonly PowerWidget widget;
    readonly TextBlock clock;
    readonly TextBlock postponed;
    readonly StackPanel scheduled = new() { Margin = new Thickness(0, 0, 0, 10) };
    readonly StackPanel later = new() { Margin = new Thickness(0, 0, 0, 10) };
    readonly Dictionary<PowerAction, (Button Button, TextBlock Text)> choices = [];
    readonly DispatcherTimer disarm = new();
    readonly TextBox minutes;
    readonly TextBlock summary;
    readonly Button start;
    PowerAction chosen = PowerAction.Shutdown;

    public PowerPanel(PowerWidget widget, bool dark) : base(dark)
    {
        this.widget = widget;
        disarm.Tick += (_, _) => Refresh();
        PreviewKeyDown += (_, e) => e.Handled |= e.IsRepeat && e.Key is System.Windows.Input.Key.Enter or System.Windows.Input.Key.Space;

        var title = Text(Loc.T("widget_power"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);

        clock = Text("", 12);
        clock.TextWrapping = TextWrapping.Wrap;
        clock.Margin = new Thickness(0, 0, 0, 6);
        var extend = Chip(Text(Loc.T("powerExtend"), 11), Loc.T("powerExtend"), () =>
        {
            widget.Extend();
            Refresh();
        });
        extend.Margin = new Thickness(0, 0, 6, 0);
        var cancel = Chip(Text(Loc.T("powerCancel"), 11), Loc.T("powerCancel"), () =>
        {
            widget.Cancel();
            Refresh();
        });
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(extend);
        row.Children.Add(cancel);
        postponed = Text(Loc.T("powerPostponed"), 11, muted: true);
        postponed.TextWrapping = TextWrapping.Wrap;
        postponed.Margin = new Thickness(0, 0, 0, 6);
        scheduled.Children.Add(clock);
        scheduled.Children.Add(postponed);
        scheduled.Children.Add(row);

        var hint = Text(Loc.T("powerLater"), 10, muted: true);
        hint.Margin = new Thickness(0, 0, 0, 3);
        var actions = new WrapPanel { Width = 264 };
        foreach (var action in Power.Choices)
        {
            var name = Loc.T(PowerWidget.ActionKey(action));
            var chip = Chip(Text(name, 11), name, () =>
            {
                chosen = action;
                Refresh();
            });
            chip.Margin = new Thickness(0, 0, 6, 6);
            actions.Children.Add(chip);
        }
        minutes = Field(new TextBox { Text = "30", MaxLength = 3, Width = 72, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 6) });
        AutomationProperties.SetName(minutes, Loc.T("powerMinutes"));
        minutes.TextChanged += (_, _) => Refresh();
        minutes.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) Schedule(); };
        var times = new WrapPanel { Width = 264 };
        foreach (var option in Power.Options)
        {
            var name = Loc.F("powerIn", option);
            var chip = Chip(Text(name, 11), name, () => minutes.Text = option.ToString(CultureInfo.InvariantCulture));
            chip.Margin = new Thickness(0, 0, 6, 6);
            times.Children.Add(chip);
        }
        summary = Text("", 11);
        summary.TextWrapping = TextWrapping.Wrap;
        summary.Margin = new Thickness(0, 0, 0, 6);
        start = Chip(Text(Loc.T("powerStart"), 11), Loc.T("powerStart"), Schedule);
        later.Children.Add(hint);
        later.Children.Add(actions);
        later.Children.Add(times);
        later.Children.Add(minutes);
        later.Children.Add(summary);
        later.Children.Add(start);

        var instant = new StackPanel { Width = 264 };
        foreach (var action in Enum.GetValues<PowerAction>())
        {
            var text = Text("", 11);
            var chip = Chip(text, Loc.T(PowerWidget.ActionKey(action)), () => Press(action));
            chip.Margin = new Thickness(0, 0, 0, 6);
            choices[action] = (chip, text);
            instant.Children.Add(chip);
        }

        SetBody(new StackPanel { Width = 264, Children = { title, scheduled, later, instant } });
        widget.CountChanged += Refresh;
        Closed += (_, _) =>
        {
            widget.CountChanged -= Refresh;
            disarm.Stop();
        };
        Refresh();
    }

    Button Chip(TextBlock text, string name, Action click) => Bare(new Border
    {
        Padding = new Thickness(10, 7, 12, 7),
        CornerRadius = new CornerRadius(10),
        BorderBrush = Track,
        BorderThickness = new Thickness(1),
        Cursor = Cursors.Hand,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        Child = text
    }, name, click);

    void Press(PowerAction action)
    {
        widget.Press(action);
        Refresh();
    }

    void Schedule()
    {
        if (Minutes() is not { } count) return;
        widget.Schedule(chosen, count);
        Refresh();
    }

    int? Minutes() => int.TryParse(minutes.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var count) && Power.ValidMinutes(count) ? count : null;

    void Refresh()
    {
        var left = widget.Left;
        scheduled.Visibility = left is null ? Visibility.Collapsed : Visibility.Visible;
        later.Visibility = left is null ? Visibility.Visible : Visibility.Collapsed;
        postponed.Visibility = widget.Postponed ? Visibility.Visible : Visibility.Collapsed;
        if (left is { } span && widget.ScheduledAction is { } running)
            clock.Text = Loc.F("powerRemaining", Loc.T(PowerWidget.ActionKey(running)), Loc.F("powerIn", (int)Math.Ceiling(span.TotalMinutes)));

        var count = Minutes();
        start.IsEnabled = count is not null;
        summary.Text = count is { } n ? Loc.F("powerRemaining", Loc.T(PowerWidget.ActionKey(chosen)), Loc.F("powerIn", n)) : "";

        var pending = widget.Pending;
        foreach (var (action, (button, text)) in choices)
        {
            var label = Loc.T(PowerWidget.ActionKey(action));
            text.Text = action == pending ? Loc.F("powerConfirm", label) : label;
            AutomationProperties.SetName(button, text.Text);
        }
        disarm.Stop();
        if (pending is null) return;
        disarm.Interval = widget.ConfirmLeft;
        disarm.Start();
    }
}
