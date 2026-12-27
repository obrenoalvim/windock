using System.Windows;
using System.Windows.Controls;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class TextGrabPanel : Flyout
{
    readonly TextGrabWidget widget;
    readonly Border body = new();

    public TextGrabPanel(TextGrabWidget widget, bool dark) : base(dark)
    {
        this.widget = widget;
        var title = Text(Loc.T("widget_textgrab"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        SetBody(new StackPanel { Width = 280, Children = { title, body } });
        ShowList();
    }

    void ShowList()
    {
        var content = new StackPanel();
        if (widget.Recent.Count == 0)
        {
            var hint = Text(Loc.T("textGrabEmpty"), 10.5, muted: true);
            hint.TextWrapping = TextWrapping.Wrap;
            hint.TextTrimming = TextTrimming.None;
            content.Children.Add(hint);
        }
        else
        {
            var rows = new StackPanel();
            foreach (var text in widget.Recent) rows.Children.Add(Row(text));
            content.Children.Add(rows);
            var clear = Command(Loc.T("clipClear"), Loc.T("clipClear"), () =>
            {
                widget.Clear();
                ShowList();
            });
            clear.Margin = new Thickness(0, 10, 0, 0);
            clear.HorizontalAlignment = HorizontalAlignment.Left;
            content.Children.Add(clear);
        }
        var note = Text(Loc.T("textGrabNote"), 10, muted: true);
        note.Margin = new Thickness(0, 10, 0, 0);
        note.TextWrapping = TextWrapping.Wrap;
        note.TextTrimming = TextTrimming.None;
        content.Children.Add(note);
        body.Child = content;
    }

    DockPanel Row(string text)
    {
        var copy = Command(Loc.T("textGrabCopy"), Loc.F("textGrabCopyOf", TextGrab.Preview(text, 60)), () =>
        {
            widget.CopyText(text);
            SafeClose();
        });
        copy.Margin = new Thickness(8, 0, 0, 0);
        var label = Text(TextGrab.Preview(text, 120), 11.5);
        label.VerticalAlignment = VerticalAlignment.Center;
        var line = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
        DockPanel.SetDock(copy, Dock.Right);
        line.Children.Add(copy);
        line.Children.Add(label);
        return line;
    }

    Button Command(string label, string name, Action click)
    {
        var face = Action(label, click);
        var button = Bare(face, name, click);
        button.GotKeyboardFocus += (_, _) => face.BorderBrush = Ink;
        button.LostKeyboardFocus += (_, _) => face.BorderBrush = Track;
        return button;
    }
}
