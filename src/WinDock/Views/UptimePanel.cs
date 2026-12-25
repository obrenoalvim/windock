using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class UptimePanel : Flyout
{
    readonly UptimeWidget widget;
    readonly TextBlock status;
    readonly TextBlock detail;
    readonly StackPanel bars = new() { Orientation = Orientation.Horizontal, Height = 30 };
    readonly StackPanel watching = new();
    readonly StackPanel editor = new() { Visibility = Visibility.Collapsed };
    readonly TextBox address;
    readonly TextBox label;
    readonly TextBlock invalid;

    public UptimePanel(UptimeWidget widget, bool dark) : base(dark)
    {
        this.widget = widget;

        var title = Text(Loc.T("widget_uptime"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        status = Text("", 13, font: Display);
        detail = Text("", 10.5, muted: true);
        detail.TextWrapping = TextWrapping.Wrap;
        detail.TextTrimming = TextTrimming.None;
        var history = Text(Loc.T("uptimeHistory"), 10, muted: true);
        history.Margin = new Thickness(0, 10, 0, 4);
        var legend = Text(Loc.T("uptimeLegend"), 9.5, muted: true);
        legend.Margin = new Thickness(0, 6, 0, 0);
        legend.TextWrapping = TextWrapping.Wrap;
        legend.TextTrimming = TextTrimming.None;

        address = Field(new TextBox { MaxLength = Uptime.MaxAddress, Margin = new Thickness(0, 0, 0, 6) });
        AutomationProperties.SetName(address, Loc.T("uptimeAddressLabel"));
        label = Field(new TextBox { MaxLength = Counters.MaxName, Margin = new Thickness(0, 0, 0, 6) });
        AutomationProperties.SetName(label, Loc.T("uptimeNameLabel"));
        address.KeyDown += (_, e) => { if (e.Key == Key.Enter) Save(); };
        label.KeyDown += (_, e) => { if (e.Key == Key.Enter) Save(); };
        invalid = Text(Loc.T("uptimeInvalid"), 10);
        invalid.TextWrapping = TextWrapping.Wrap;
        invalid.TextTrimming = TextTrimming.None;
        invalid.Visibility = Visibility.Collapsed;
        editor.Children.Add(Text(Loc.T("uptimeAddressLabel"), 10, muted: true));
        editor.Children.Add(address);
        editor.Children.Add(Text(Loc.T("uptimeNameLabel"), 10, muted: true));
        editor.Children.Add(label);
        editor.Children.Add(invalid);
        editor.Children.Add(Tool(Loc.T("apply"), Save));

        var actions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        actions.Children.Add(Tool(Loc.T("uptimeCheck"), widget.CheckNow));
        actions.Children.Add(Tool(Loc.T("uptimeOpen"), Open));
        actions.Children.Add(Tool(Loc.T("uptimeChange"), Toggle));

        foreach (var part in new UIElement[] { detail, history, bars, legend, actions }) watching.Children.Add(part);
        SetBody(new StackPanel { Width = 300, Children = { title, status, watching, editor } });
        Refresh();
        if (Uptime.Address(widget.Spec.Text) is null) editor.Visibility = Visibility.Visible;

        Action refresh = Refresh;
        widget.Changed += refresh;
        Closed += (_, _) => widget.Changed -= refresh;
    }

    void Refresh()
    {
        var monitor = widget.Monitor;
        status.Text = monitor is null ? Loc.T("uptimeNoAddress") : widget.Change;
        detail.Text = widget.Detail;
        watching.Visibility = monitor is null ? Visibility.Collapsed : Visibility.Visible;
        bars.Children.Clear();
        if (monitor is null) return;
        foreach (var check in monitor.History) bars.Children.Add(Bar(check));
    }

    FrameworkElement Bar(UptimeCheck check)
    {
        if (check.State == UptimeState.Up)
            return new Border { Width = 6, Height = Math.Min(28, 4 + check.Ms / 100.0), Margin = new Thickness(2, 0, 2, 0), Background = Ink, VerticalAlignment = VerticalAlignment.Bottom };
        var mark = Text(check.State == UptimeState.Error ? "▲" : "✕", 9);
        mark.Width = 10;
        mark.TextAlignment = TextAlignment.Center;
        mark.TextTrimming = TextTrimming.None;
        mark.VerticalAlignment = VerticalAlignment.Bottom;
        return mark;
    }

    void Toggle()
    {
        if (editor.Visibility == Visibility.Visible)
        {
            editor.Visibility = Visibility.Collapsed;
            return;
        }
        address.Text = widget.Spec.Text ?? "";
        label.Text = widget.Spec.Label ?? "";
        invalid.Visibility = Visibility.Collapsed;
        editor.Visibility = Visibility.Visible;
    }

    void Save()
    {
        if (Uptime.Address(address.Text) is not { } url)
        {
            invalid.Visibility = Visibility.Visible;
            return;
        }
        widget.SetAddress(url, label.Text);
        invalid.Visibility = Visibility.Collapsed;
        editor.Visibility = Visibility.Collapsed;
    }

    void Open()
    {
        if (Uptime.Address(widget.Spec.Text) is { } url) Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
    }

    Button Tool(string text, Action click) => Bare(new Border
    {
        Padding = new Thickness(8, 4, 8, 4),
        CornerRadius = new CornerRadius(8),
        BorderBrush = Track,
        BorderThickness = new Thickness(1),
        Margin = new Thickness(0, 0, 6, 6),
        Child = Text(text, 11)
    }, text, click);
}
