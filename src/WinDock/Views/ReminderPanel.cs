using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class ReminderPanel : Flyout
{
    readonly ReminderWidget reminder;
    readonly StackPanel list = new();
    readonly TextBox text;
    readonly TextBox time;
    readonly CheckBox daily;
    readonly TextBlock message;

    public ReminderPanel(ReminderWidget reminder, bool dark) : base(dark)
    {
        this.reminder = reminder;
        var title = Text(Loc.T("widget_reminders"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        var scroll = new ScrollViewer { Content = list, MaxHeight = 240, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var textLabel = Text(Loc.T("reminderText"), 10, muted: true);
        textLabel.Margin = new Thickness(0, 8, 0, 3);
        text = Field(new TextBox { MaxLength = Reminders.MaxText, Margin = new Thickness(0, 0, 0, 8) });
        AutomationProperties.SetName(text, Loc.T("reminderText"));
        time = Field(new TextBox { Width = 90 });
        AutomationProperties.SetName(time, Loc.T("reminderTime"));
        daily = new CheckBox { Content = Text(Loc.T("reminderDaily"), 11), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
        var timeLabel = Text(Loc.T("reminderTime"), 10, muted: true);
        timeLabel.Margin = new Thickness(0, 0, 0, 3);
        var when = new StackPanel { Orientation = Orientation.Horizontal, Children = { time, daily } };
        message = Text("", 10.5, muted: true);
        message.TextWrapping = TextWrapping.Wrap;
        message.TextTrimming = TextTrimming.None;
        message.Margin = new Thickness(0, 8, 0, 0);
        var add = Action(Loc.T("reminderAdd"), Add);
        add.Margin = new Thickness(0, 10, 0, 0);
        add.HorizontalAlignment = HorizontalAlignment.Left;

        KeyEventHandler enter = (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            Add();
        };
        text.KeyDown += enter;
        time.KeyDown += enter;
        SetBody(new StackPanel { Width = 280, Children = { title, scroll, textLabel, text, timeLabel, when, add, message } });
        Fill();
        Loaded += (_, _) => text.Focus();
    }

    void Add()
    {
        var clock = Reminders.ParseTime(time.Text);
        if (clock is null)
        {
            message.Text = Loc.T("reminderBadTime");
            return;
        }
        var body = text.Text.Trim();
        if (body.Length == 0)
        {
            text.Focus();
            return;
        }
        var items = reminder.Items.ToList();
        if (items.Count >= Reminders.Max)
        {
            message.Text = Loc.T("reminderFull");
            return;
        }
        items.Add(new Reminder(body, Reminders.NextAt(DateTime.Now, clock.Value), daily.IsChecked == true));
        reminder.Set(items);
        text.Clear();
        message.Text = "";
        Fill();
    }

    void Change(Action<List<Reminder>> edit)
    {
        var items = reminder.Items.ToList();
        edit(items);
        reminder.Set(items);
        Fill();
    }

    void Fill()
    {
        list.Children.Clear();
        var items = reminder.Items.OrderBy(r => r.At).ToList();
        if (items.Count == 0) list.Children.Add(Text(Loc.T("reminderNone"), 11, muted: true));
        foreach (var item in items) list.Children.Add(Row(item));
        list.Margin = items.Count > 0 ? new Thickness(-4, 0, -4, 8) : new Thickness(0);
    }

    Border Row(Reminder item)
    {
        var when = Text(item.At.ToString("HH:mm", CultureInfo.InvariantCulture), 11.5);
        when.VerticalAlignment = VerticalAlignment.Top;
        when.Margin = new Thickness(0, 0, 10, 0);
        var body = Text(item.Text, 11.5);
        body.TextWrapping = TextWrapping.Wrap;
        body.TextTrimming = TextTrimming.None;
        var content = new StackPanel { Children = { body } };
        var note = string.Join(" · ", new[] { item.At.Date > DateTime.Today ? Loc.T("reminderTomorrow") : "", item.Daily ? Loc.T("reminderDaily") : "" }.Where(n => n.Length > 0));
        if (note.Length > 0) content.Children.Add(Text(note, 10, muted: true));
        var remove = Glyph("\uE711", 10);
        remove.Opacity = 0;
        remove.VerticalAlignment = VerticalAlignment.Top;
        remove.Margin = new Thickness(8, 0, 0, 0);
        remove.ToolTip = Loc.T("reminderRemove");

        var line = new DockPanel();
        DockPanel.SetDock(when, Dock.Left);
        DockPanel.SetDock(remove, Dock.Right);
        line.Children.Add(when);
        line.Children.Add(remove);
        line.Children.Add(content);
        var row = new Border
        {
            Padding = new Thickness(4, 5, 4, 5),
            CornerRadius = new CornerRadius(8),
            Background = Brushes.Transparent,
            Child = line
        };
        row.MouseEnter += (_, _) =>
        {
            row.Background = Hover;
            remove.Opacity = 1;
        };
        row.MouseLeave += (_, _) =>
        {
            row.Background = Brushes.Transparent;
            remove.Opacity = 0;
        };
        remove.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            Change(items => items.Remove(item));
        };
        return row;
    }
}
