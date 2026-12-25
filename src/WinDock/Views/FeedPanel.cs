using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class FeedPanel : Flyout
{
    readonly FeedWidget widget;
    readonly TextBlock status;
    readonly StackPanel headlines = new();
    readonly StackPanel editor = new() { Visibility = Visibility.Collapsed };
    readonly TextBox address;
    readonly TextBox label;
    readonly TextBlock invalid;
    IReadOnlyList<FeedItem> drawn = [];

    public FeedPanel(FeedWidget widget, bool dark) : base(dark)
    {
        this.widget = widget;
        widget.MarkRead();

        var title = Text(Loc.T("widget_feed"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        status = Text("", 10.5, muted: true);
        status.TextWrapping = TextWrapping.Wrap;
        status.TextTrimming = TextTrimming.None;

        address = Field(new TextBox { MaxLength = Uptime.MaxAddress, Margin = new Thickness(0, 0, 0, 6) });
        AutomationProperties.SetName(address, Loc.T("feedAddressLabel"));
        label = Field(new TextBox { MaxLength = Counters.MaxName, Margin = new Thickness(0, 0, 0, 6) });
        AutomationProperties.SetName(label, Loc.T("feedNameLabel"));
        address.KeyDown += (_, e) => { if (e.Key == Key.Enter) Save(); };
        label.KeyDown += (_, e) => { if (e.Key == Key.Enter) Save(); };
        invalid = Text(Loc.T("feedInvalid"), 10);
        invalid.TextWrapping = TextWrapping.Wrap;
        invalid.TextTrimming = TextTrimming.None;
        invalid.Visibility = Visibility.Collapsed;
        editor.Children.Add(Text(Loc.T("feedAddressLabel"), 10, muted: true));
        editor.Children.Add(address);
        editor.Children.Add(Text(Loc.T("feedNameLabel"), 10, muted: true));
        editor.Children.Add(label);
        editor.Children.Add(invalid);
        editor.Children.Add(Tool(Loc.T("apply"), Save));

        var actions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        actions.Children.Add(Tool(Loc.T("feedRefresh"), widget.CheckNow));
        actions.Children.Add(Tool(Loc.T("feedChange"), Toggle));

        SetBody(new StackPanel { Width = 300, Children = { title, status, headlines, actions, editor } });
        Refresh();
        if (Uptime.Address(widget.Spec.Text) is null) editor.Visibility = Visibility.Visible;

        Action refresh = Refresh;
        widget.Changed += refresh;
        Closed += (_, _) => widget.Changed -= refresh;
    }

    void Refresh()
    {
        status.Text = widget.Status;
        status.Visibility = widget.Status.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        var items = widget.Monitor?.Items ?? [];
        if (ReferenceEquals(items, drawn)) return;
        drawn = items;
        headlines.Children.Clear();
        foreach (var item in items) headlines.Children.Add(Row(item));
    }

    FrameworkElement Row(FeedItem item)
    {
        var line = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        var headline = Text(item.Title, 11.5);
        headline.TextWrapping = TextWrapping.Wrap;
        headline.MaxHeight = 32;
        line.Children.Add(headline);
        if (item.Published is { } at) line.Children.Add(Text(Loc.F("feedAgo", AppUsage.Long(Math.Max(0, (DateTimeOffset.Now - at).TotalSeconds))), 9.5, muted: true));
        return Feeds.Web(item.Link) is { } link ? Bare(line, item.Title, () => Open(link)) : line;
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

    static void Open(string link) => Process.Start(new ProcessStartInfo(link) { UseShellExecute = true })?.Dispose();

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
