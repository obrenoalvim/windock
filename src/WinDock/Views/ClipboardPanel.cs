using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class ClipboardPanel : Flyout
{
    const string PinGlyph = "\uE718", DeleteGlyph = "\uE74D";

    readonly ClipboardWidget clips;
    readonly Border body = new();

    public ClipboardPanel(ClipboardWidget clips, bool dark) : base(dark)
    {
        this.clips = clips;
        var title = Text(Loc.T("widget_clipboard"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        SetBody(new StackPanel { Width = 280, Children = { title, body } });
        ShowList();
    }

    void ShowList(string? message = null)
    {
        var pins = clips.Pins;
        var recent = clips.Recent;
        var content = new StackPanel();
        if (pins.Count + recent.Count == 0)
        {
            var hint = Text(Loc.T("clipEmpty"), 10.5, muted: true);
            hint.TextWrapping = TextWrapping.Wrap;
            hint.TextTrimming = TextTrimming.None;
            content.Children.Add(hint);
        }
        else
        {
            var rows = new StackPanel { Margin = new Thickness(-4, 0, -4, 0) };
            foreach (var text in pins) rows.Children.Add(Row(text, true));
            foreach (var text in recent) rows.Children.Add(Row(text, false));
            content.Children.Add(new ScrollViewer { Content = rows, MaxHeight = 300, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        }
        if (recent.Count > 0)
        {
            var clear = Action(Loc.T("clipClear"), () =>
            {
                clips.Clear();
                ShowList();
            });
            clear.Margin = new Thickness(0, 10, 0, 0);
            clear.HorizontalAlignment = HorizontalAlignment.Left;
            content.Children.Add(clear);
        }
        var note = Text(Loc.T("clipNote"), 10, muted: true);
        note.Margin = new Thickness(0, 10, 0, 0);
        note.TextWrapping = TextWrapping.Wrap;
        note.TextTrimming = TextTrimming.None;
        content.Children.Add(note);
        var error = Text(message ?? "", 10);
        error.TextWrapping = TextWrapping.Wrap;
        error.TextTrimming = TextTrimming.None;
        error.Margin = new Thickness(0, 6, 0, 0);
        content.Children.Add(error);
        body.Child = content;
    }

    Border Row(string text, bool pinned)
    {
        var name = ClipboardWidget.Label(text);
        var label = Text(name, 11.5);
        var pin = ActionIcon(PinGlyph, Loc.F(pinned ? "clipUnpin" : "clipPin", name));
        var remove = ActionIcon(DeleteGlyph, Loc.F("clipRemove", name));
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0), Opacity = 0, VerticalAlignment = VerticalAlignment.Center };
        actions.Children.Add(pin);
        actions.Children.Add(remove);

        var line = new DockPanel();
        DockPanel.SetDock(actions, Dock.Right);
        line.Children.Add(actions);
        if (pinned)
        {
            var mark = Glyph(PinGlyph, 9);
            mark.Margin = new Thickness(0, 0, 6, 0);
            line.Children.Add(mark);
        }
        line.Children.Add(label);
        var row = new Border
        {
            Padding = new Thickness(4, 5, 4, 5),
            CornerRadius = new CornerRadius(8),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = line
        };
        row.MouseEnter += (_, _) =>
        {
            row.Background = Hover;
            actions.Opacity = 1;
        };
        row.MouseLeave += (_, _) =>
        {
            row.Background = Brushes.Transparent;
            actions.Opacity = 0;
        };
        row.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            clips.Copy(text);
            SafeClose();
        };
        pin.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            ShowList(clips.SetPinned(text, !pinned) ? null : Loc.T("clipLimit"));
        };
        remove.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            clips.Forget(text);
            ShowList();
        };
        return row;
    }

    TextBlock ActionIcon(string glyph, string name)
    {
        var icon = Glyph(glyph, 10);
        icon.Cursor = Cursors.Hand;
        icon.ToolTip = name;
        AutomationProperties.SetName(icon, name);
        return icon;
    }
}
