using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class CleanupPanel : Flyout
{
    const double PanelWidth = 340;
    const int TipLines = 15;
    static readonly Brush Accent = Paint("#2FB37A");
    static readonly Brush Danger = Paint("#E5483B");

    readonly CleanupWidget widget;
    readonly StackPanel body = new() { Width = PanelWidth };
    bool confirming;
    readonly Dictionary<string, UIElement> keys = [];
    string? held;
    CleanupResult? announced;

    public CleanupPanel(CleanupWidget widget, bool dark) : base(dark)
    {
        this.widget = widget;
        SetBody(body);
        announced = widget.Last;
        Render();
        widget.Changed += OnChanged;
        Closed += (_, _) => widget.Changed -= OnChanged;
        Loaded += (_, _) => _ = widget.Scan();
    }

    void OnChanged() => Dispatcher.BeginInvoke(Render);

    void Render()
    {
        held = keys.FirstOrDefault(k => k.Value.IsKeyboardFocused).Key ?? held;
        keys.Clear();
        body.Children.Clear();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        if (!widget.Busy)
        {
            var rescan = Glyph("", 12);
            rescan.ToolTip = Loc.T("cleanupRescan");
            var scan = Bare(rescan, Loc.T("cleanupRescan"), () => _ = widget.Scan(force: true));
            DockPanel.SetDock(scan, Dock.Right);
            header.Children.Add(scan);
            keys["rescan"] = scan;
        }
        var icon = Glyph(CleanupWidget.BroomGlyph, 14);
        icon.Margin = new Thickness(0, 0, 8, 0);
        header.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { icon, Text(Loc.T("widget_cleanup"), 14, font: Display) } });
        body.Children.Add(header);

        if (widget.Last is { } last && !widget.Busy)
        {
            var result = Note(CleanupWidget.Summary(last), Accent);
            AutomationProperties.SetLiveSetting(result, AutomationLiveSetting.Polite);
            body.Children.Add(result);
            if (!ReferenceEquals(last, announced)) UIElementAutomationPeer.CreatePeerForElement(result)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
            announced = last;
        }
        if (widget.Busy)
        {
            body.Children.Add(Note(Loc.T(widget.Scanning ? "cleanupScanning" : "cleanupCleaning"), null));
            return;
        }

        var list = new StackPanel { Margin = new Thickness(-6, 0, -6, 8) };
        foreach (var category in widget.Categories) list.Children.Add(Row(category));
        body.Children.Add(list);

        var footer = new WrapPanel();
        var size = widget.SelectedSize;
        var any = widget.Categories.Any(c => widget.Selected.Contains(c.Id) && !c.IsEmpty);
        if (any)
        {
            var label = confirming ? Loc.T("cleanupConfirm") : Loc.F("cleanupRun", Cleanup.Bytes(size));
            void Run()
            {
                if (!confirming)
                {
                    confirming = true;
                    Render();
                    return;
                }
                confirming = false;
                _ = widget.Clean();
            }
            var face = Action(label, Run, CleanupWidget.BroomGlyph);
            if (confirming) face.BorderBrush = Danger;
            var clean = Bare(face, label, Run);
            clean.Margin = new Thickness(0, 0, 6, 6);
            footer.Children.Add(clean);
            keys["clean"] = clean;
        }
        void Open()
        {
            Launcher.OpenFile("ms-settings:storagerecommendations");
            SafeClose();
        }
        var storage = Action(Loc.T("cleanupWindows"), Open, "");
        var windows = Bare(storage, Loc.T("cleanupWindows"), Open);
        windows.Margin = new Thickness(0, 0, 6, 6);
        footer.Children.Add(windows);
        keys["windows"] = windows;
        body.Children.Add(footer);
        if (held is null) return;
        (keys.GetValueOrDefault(held) is { IsEnabled: true } same ? same : windows).Focus();
        held = null;
    }

    TextBlock Note(string text, Brush? color)
    {
        var note = Text(text, 11, muted: color is null);
        if (color is not null) note.Foreground = color;
        note.TextWrapping = TextWrapping.Wrap;
        note.TextTrimming = TextTrimming.None;
        note.Margin = new Thickness(0, 0, 0, 12);
        return note;
    }

    Border Row(CleanupCategory category)
    {
        var check = new CheckBox
        {
            IsChecked = widget.Selected.Contains(category.Id),
            IsEnabled = !category.IsEmpty,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 8, 0)
        };
        keys[category.Id] = check;
        AutomationProperties.SetName(check, Loc.F("cleanupSelectOf", category.Label));
        check.Click += (_, _) =>
        {
            confirming = false;
            widget.Toggle(category.Id);
        };
        var size = Text(category.IsEmpty ? "—" : Cleanup.Bytes(category.Size), 11, muted: category.IsEmpty);
        size.VerticalAlignment = VerticalAlignment.Top;
        size.Margin = new Thickness(8, 0, 0, 0);
        var detail = Text(Detail(category), 9.5, muted: true);
        detail.TextWrapping = TextWrapping.Wrap;
        detail.TextTrimming = TextTrimming.None;
        var texts = new StackPanel { Children = { Text(category.Label, 11.5, muted: category.IsEmpty), detail } };
        var line = new DockPanel();
        DockPanel.SetDock(check, Dock.Left);
        DockPanel.SetDock(size, Dock.Right);
        line.Children.Add(check);
        line.Children.Add(size);
        line.Children.Add(texts);
        var row = new Border { Padding = new Thickness(6, 5, 6, 5), CornerRadius = new CornerRadius(8), Background = Brushes.Transparent, Child = line };
        if (category.Paths.Count > 0)
            row.ToolTip = string.Join('\n', category.Paths.Take(TipLines)) + (category.Paths.Count > TipLines ? "\n" + Loc.F("uninstallMore", category.Paths.Count - TipLines) : "");
        row.MouseEnter += (_, _) => row.Background = Hover;
        row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
        return row;
    }

    static string Detail(CleanupCategory category)
    {
        var parts = new List<string> { Loc.T("cleanupWhy_" + category.Id) };
        if (category.Count > 0 && category.Method != CleanupMethod.Delete) parts.Add(Loc.F("cleanupItems", category.Count));
        if (category.Busy.Count > 0) parts.Add(Loc.F("cleanupBusy", string.Join(", ", category.Busy)));
        return string.Join(" · ", parts);
    }
}
