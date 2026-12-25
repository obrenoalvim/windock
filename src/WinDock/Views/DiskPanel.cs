using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class DiskPanel : Flyout
{
    const string OpenGlyph = "\uE8B7";

    readonly DiskWidget widget;
    readonly StackPanel list = new();

    public DiskPanel(DiskWidget widget, bool dark) : base(dark)
    {
        this.widget = widget;
        var title = Text(Loc.T("widget_disk"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        SetBody(new StackPanel { Width = 300, Children = { title, list } });
        widget.Changed += Fill;
        Closed += (_, _) => widget.Changed -= Fill;
        Fill();
        Loaded += (_, _) => widget.Reread();
    }

    void Fill()
    {
        list.Children.Clear();
        if (widget.Found.Count == 0) list.Children.Add(Text(Loc.T("diskNone"), 11, muted: true));
        foreach (var disk in widget.Found) list.Children.Add(Row(disk));
    }

    Border Row(Disk disk)
    {
        var culture = Loc.Instance.Culture;
        var selected = widget.Shown?.Root == disk.Root;
        var letter = Text(disk.Letter, 12, font: Display);
        letter.Width = 30;
        var name = Text(string.IsNullOrWhiteSpace(disk.Label) ? Loc.T("diskUnnamed") : disk.Label, 11);
        var meter = Meter(disk.Used, disk.FreeShare < 0.10 ? Paint("#FF6B5E") : Ink);
        meter.Margin = new Thickness(0, 4, 0, 4);
        var space = Text(Loc.F("diskSpace", Disks.Size(disk.Free, culture), Disks.Size(disk.Total, culture)), 10.5, muted: true);
        var body = new StackPanel { Children = { name, meter, space } };

        var open = Glyph(OpenGlyph, 12);
        open.Margin = new Thickness(8, 0, 0, 0);
        open.Cursor = Cursors.Hand;
        open.ToolTip = Loc.T("diskOpen");
        AutomationProperties.SetName(open, Loc.T("diskOpen"));
        open.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            Launcher.OpenFile(disk.Root);
        };

        var line = new DockPanel();
        DockPanel.SetDock(letter, Dock.Left);
        DockPanel.SetDock(open, Dock.Right);
        line.Children.Add(letter);
        line.Children.Add(open);
        line.Children.Add(body);
        var row = new Border
        {
            Padding = new Thickness(6, 6, 6, 6),
            CornerRadius = new CornerRadius(8),
            Background = selected ? Hover : Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = line
        };
        row.MouseEnter += (_, _) => row.Background = Hover;
        row.MouseLeave += (_, _) => row.Background = selected ? Hover : Brushes.Transparent;
        row.MouseLeftButtonUp += (_, _) => widget.Choose(disk.Root);
        return row;
    }
}
