using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class GitHubPanel : Flyout
{
    readonly GitHubWidget widget;
    readonly TextBlock status;
    readonly StackPanel list = new();
    IReadOnlyList<GitHubItem> drawn = [];

    public GitHubPanel(GitHubWidget widget, bool dark) : base(dark)
    {
        this.widget = widget;

        var title = Text(Loc.T("widget_github"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        status = Text("", 10.5, muted: true);
        status.TextWrapping = TextWrapping.Wrap;
        status.TextTrimming = TextTrimming.None;

        var actions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        actions.Children.Add(Tool(Loc.T("githubRefresh"), widget.CheckNow));

        SetBody(new StackPanel { Width = 300, Children = { title, status, list, actions } });
        Refresh();

        Action refresh = Refresh;
        widget.Changed += refresh;
        Closed += (_, _) => widget.Changed -= refresh;
    }

    void Refresh()
    {
        status.Text = widget.Status;
        status.Visibility = widget.Status.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        var items = widget.Items;
        if (ReferenceEquals(items, drawn)) return;
        drawn = items;
        list.Children.Clear();
        foreach (var (kind, key) in GitHubWidget.Sections)
        {
            var group = items.Where(item => item.Kind == kind).ToList();
            if (group.Count == 0) continue;
            var header = Text(Loc.T(key), 11, font: Display);
            header.FontWeight = FontWeights.SemiBold;
            header.Margin = new Thickness(0, 4, 0, 6);
            list.Children.Add(header);
            foreach (var item in group) list.Children.Add(Row(item));
        }
        var more = widget.Total - items.Count;
        if (more > 0) list.Children.Add(Text(Loc.F("githubMore", more), 10, muted: true));
    }

    FrameworkElement Row(GitHubItem item)
    {
        var line = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        var headline = Text(item.Title, 11.5);
        headline.TextWrapping = TextWrapping.Wrap;
        headline.MaxHeight = 32;
        line.Children.Add(headline);
        var ago = Feeds.Ago(item.Updated, DateTimeOffset.Now);
        var meta = string.Join(" · ", new[] { $"{item.Repo}#{item.Number}", item.Author, ago }.Where(s => !string.IsNullOrEmpty(s)));
        line.Children.Add(Text(meta, 9.5, muted: true));
        return Bare(line, $"{item.Repo}#{item.Number} {item.Title}", () => Open(item.Url));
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
