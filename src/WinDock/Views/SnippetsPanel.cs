using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class SnippetsPanel : Flyout
{
    const string EditGlyph = "\uE70F", DeleteGlyph = "\uE74D", AddGlyph = "\uE710";

    readonly SnippetsWidget snippets;
    readonly Border body = new();

    public SnippetsPanel(SnippetsWidget snippets, bool dark) : base(dark)
    {
        this.snippets = snippets;
        var title = Text(Loc.T("widget_snippets"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        SetBody(new StackPanel { Width = 280, Children = { title, body } });
        if (snippets.Draft is { } draft) ShowForm(draft.Original, draft.Item);
        else ShowList();
    }

    void ShowList()
    {
        snippets.Draft = null;
        var items = snippets.Items;
        var content = new StackPanel();
        if (items.Count == 0)
        {
            var hint = Text(Loc.T("snippetsEmpty"), 10.5, muted: true);
            hint.TextWrapping = TextWrapping.Wrap;
            hint.TextTrimming = TextTrimming.None;
            content.Children.Add(hint);
        }
        else
        {
            var rows = new StackPanel { Margin = new Thickness(-4, 0, -4, 0) };
            for (var i = 0; i < items.Count; i++) rows.Children.Add(Row(items[i]));
            content.Children.Add(new ScrollViewer { Content = rows, MaxHeight = 300, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        }
        if (items.Count < SnippetsWidget.MaxItems)
        {
            var add = Action(Loc.T("snippetsAdd"), () => ShowForm(null), AddGlyph);
            add.Margin = new Thickness(0, 10, 0, 0);
            add.HorizontalAlignment = HorizontalAlignment.Left;
            content.Children.Add(add);
        }
        else
        {
            var limit = Text(Loc.T("snippetsLimit"), 10, muted: true);
            limit.Margin = new Thickness(0, 10, 0, 0);
            limit.TextWrapping = TextWrapping.Wrap;
            limit.TextTrimming = TextTrimming.None;
            content.Children.Add(limit);
        }
        body.Child = content;
    }

    Border Row(SnippetItem item)
    {
        var label = Text(SnippetsWidget.Label(item), 11.5);
        var edit = ActionIcon(EditGlyph, Loc.F("snippetEditOf", SnippetsWidget.Label(item)));
        var delete = ActionIcon(DeleteGlyph, Loc.F("snippetDeleteOf", SnippetsWidget.Label(item)));
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0), Opacity = 0, VerticalAlignment = VerticalAlignment.Center };
        actions.Children.Add(edit);
        actions.Children.Add(delete);

        var line = new DockPanel();
        DockPanel.SetDock(actions, Dock.Right);
        line.Children.Add(actions);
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
            snippets.Copy(item);
            SafeClose();
        };
        edit.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            ShowForm(item);
        };
        delete.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            var items = snippets.Items.ToList();
            items.Remove(item);
            snippets.Set(items);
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

    TextBlock Label(string key)
    {
        var label = Text(Loc.T(key), 10, muted: true);
        label.Margin = new Thickness(0, 0, 0, 4);
        return label;
    }

    void ShowForm(SnippetItem? original, SnippetItem? draft = null)
    {
        var current = draft ?? original ?? new SnippetItem();
        var name = Field(new TextBox { Text = current.Name, Margin = new Thickness(0, 0, 0, 8) });
        AutomationProperties.SetName(name, Loc.T("snippetName"));
        var text = Field(new TextBox
        {
            Text = current.Text,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            MinLines = 4,
            MaxLines = 8,
            MaxLength = SnippetsWidget.MaxText,
            Margin = new Thickness(0, 0, 0, 8)
        });
        AutomationProperties.SetName(text, Loc.T("snippetText"));
        var warning = Text(Loc.T("snippetWarning"), 10, muted: true);
        warning.TextWrapping = TextWrapping.Wrap;
        warning.TextTrimming = TextTrimming.None;
        var error = Text("", 10);
        error.TextWrapping = TextWrapping.Wrap;
        error.TextTrimming = TextTrimming.None;
        error.Margin = new Thickness(0, 6, 0, 0);

        var save = Action(Loc.T("snippetSave"), () =>
        {
            var value = text.Text.Trim('\r', '\n');
            if (value.Trim().Length == 0)
            {
                error.Text = Loc.T("snippetEmpty");
                return;
            }
            var items = snippets.Items.ToList();
            var item = new SnippetItem(name.Text.Trim(), value);
            var at = original is null ? -1 : items.IndexOf(original);
            if (at >= 0) items[at] = item;
            else items.Add(item);
            if (snippets.Set(items)) ShowList();
            else error.Text = Loc.T("snippetsLimit");
        });
        var cancel = Action(Loc.T("snippetCancel"), ShowList);
        cancel.Margin = new Thickness(8, 0, 0, 0);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0), Children = { save, cancel } };

        var form = new StackPanel { Children = { Label("snippetName"), name, Label("snippetText"), text, warning, error, buttons } };
        form.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            ShowList();
        };
        form.Loaded += (_, _) => name.Focus();
        name.TextChanged += (_, _) => Keep();
        text.TextChanged += (_, _) => Keep();
        void Keep() => snippets.Draft = (original, new SnippetItem(name.Text, text.Text));
        body.Child = form;
    }
}
