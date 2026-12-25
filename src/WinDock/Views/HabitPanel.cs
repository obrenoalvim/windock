using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class HabitPanel : Flyout
{
    const int Week = 7;

    readonly HabitWidget widget;
    readonly StackPanel list = new();
    readonly TextBlock label;
    readonly TextBox name;
    readonly TextBlock message;
    int? armed;

    public HabitPanel(HabitWidget widget, bool dark) : base(dark)
    {
        this.widget = widget;
        var title = Text(Loc.T("widget_habits"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        var scroll = new ScrollViewer { Content = list, MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        label = Text(Loc.T("habitNew"), 10, muted: true);
        label.Margin = new Thickness(0, 8, 0, 3);
        name = Field(new TextBox { MaxLength = Habits.MaxName, Margin = new Thickness(0, 0, 0, 4) });
        AutomationProperties.SetName(name, Loc.T("habitNew"));
        message = Text("", 10.5, muted: true);
        message.TextWrapping = TextWrapping.Wrap;
        message.TextTrimming = TextTrimming.None;
        message.Margin = new Thickness(0, 6, 0, 0);
        name.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            Add();
        };
        SetBody(new StackPanel { Width = 300, Children = { title, scroll, label, name, message } });
        Fill();
        widget.Changed += Fill;
        Closed += (_, _) => widget.Changed -= Fill;
        Loaded += (_, _) => name.Focus();
    }

    void Add()
    {
        var text = name.Text.Trim();
        if (text.Length == 0) return;
        Change(items => items.Add(new Habit(text, [])));
        name.Clear();
    }

    void Change(Action<List<Habit>> edit)
    {
        armed = null;
        var items = widget.Read(Today);
        edit(items);
        widget.Set(items);
        Fill();
    }

    static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    void Fill()
    {
        var today = Today;
        var items = widget.Read(today);
        list.Children.Clear();
        if (items.Count == 0) list.Children.Add(Text(Loc.T("habitNone"), 11, muted: true));
        for (var i = 0; i < items.Count; i++) list.Children.Add(Row(i, items[i], today));
        list.Margin = items.Count > 0 ? new Thickness(-4, 0, -4, 8) : new Thickness(0);
        var full = items.Count >= Habits.Max;
        label.Visibility = name.Visibility = full ? Visibility.Collapsed : Visibility.Visible;
        message.Text = full ? Loc.T("habitLimit") : "";
    }

    Border Row(int index, Habit habit, DateOnly today)
    {
        var check = new CheckBox { IsChecked = habit.Done.Contains(today), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 8, 0) };
        AutomationProperties.SetName(check, Loc.F("habitCheck", habit.Name));
        check.Click += (_, _) => Change(items => Habits.Toggle(items[index], today));

        var body = new StackPanel { Children = { Text(habit.Name, 11.5), Dots(index, habit, today) } };
        var streak = Habits.Streak(habit.Done, today);
        var count = streak == 1 ? Loc.T("habitDay") : Loc.F("habitDays", streak >= Habits.Window ? "60+" : streak);
        var chip = new Border
        {
            Padding = new Thickness(10, 7, 12, 7),
            CornerRadius = new CornerRadius(10),
            Background = Brushes.Transparent,
            BorderBrush = Track,
            BorderThickness = new Thickness(1),
            Child = Text(armed == index ? Loc.T("habitConfirm") : Loc.T("delete"))
        };
        var label = Loc.F("habitDelete", habit.Name);
        var remove = Bare(chip, armed == index ? $"{Loc.T("habitConfirm")}: {label}" : label, () => Remove(index));
        remove.MouseEnter += (_, _) => chip.Background = Hover;
        remove.MouseLeave += (_, _) => chip.Background = Brushes.Transparent;
        var side = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(8, 0, 0, 0), Children = { Text(count, 10, muted: true), remove } };

        var line = new DockPanel();
        DockPanel.SetDock(check, Dock.Left);
        DockPanel.SetDock(side, Dock.Right);
        line.Children.Add(check);
        line.Children.Add(side);
        line.Children.Add(body);
        var row = new Border
        {
            Padding = new Thickness(4, 5, 4, 5),
            CornerRadius = new CornerRadius(8),
            Background = Brushes.Transparent,
            Child = line
        };
        row.MouseEnter += (_, _) => row.Background = Hover;
        row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
        return row;
    }

    void Remove(int index)
    {
        if (armed != index)
        {
            armed = index;
            Fill();
            return;
        }
        Change(items => items.RemoveAt(index));
    }

    StackPanel Dots(int index, Habit habit, DateOnly today)
    {
        var culture = Loc.Instance.Culture;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-3, 1, 0, 0) };
        for (var back = Week - 1; back >= 0; back--)
        {
            var day = today.AddDays(-back);
            var done = habit.Done.Contains(day);
            var circle = new Ellipse
            {
                Width = 9,
                Height = 9,
                Stroke = done ? Ink : Muted,
                StrokeThickness = 1.2,
                Fill = done ? Ink : Brushes.Transparent
            };
            var dot = Bare(new Border { Background = Brushes.Transparent, Padding = new Thickness(3, 5, 3, 5), Child = circle }, $"{day.ToString("D", culture)}: {Loc.T(done ? "habitDone" : "habitTodo")}",
                () => Change(items => Habits.Toggle(items[index], day)));
            dot.ToolTip = day.ToString("D", culture);
            row.Children.Add(dot);
        }
        return row;
    }
}
