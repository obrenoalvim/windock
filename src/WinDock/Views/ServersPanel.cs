using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class ServersPanel : Flyout
{
    const string CopyGlyph = "\uE71B";

    sealed class Line
    {
        public required Server Server { get; set; }
        public required Border View { get; init; }
        public required TextBlock Folder { get; init; }
        public required TextBlock Scope { get; init; }
        public Button? Stop { get; set; }
    }

    readonly ServersWidget widget;
    readonly StackPanel list = new();
    readonly TextBlock empty;
    readonly Dictionary<(int, int, long, bool), Line> lines = [];
    readonly DispatcherTimer disarm = new() { Interval = TimeSpan.FromMilliseconds(Power.ConfirmMs) };
    (int, int, long, bool)? armed;

    public ServersPanel(ServersWidget widget, bool dark) : base(dark)
    {
        this.widget = widget;
        var title = Text(Loc.T("widget_servers"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        empty = Text(Loc.T("serversNone"), 11, muted: true);
        var all = new CheckBox { Content = Text(Loc.T("serversAll"), 11), IsChecked = widget.ShowAll, Foreground = Ink, Margin = new Thickness(0, 8, 0, 0) };
        AutomationProperties.SetName(all, Loc.T("serversAll"));
        all.Click += (_, _) => widget.ShowAll = all.IsChecked == true;
        SetBody(new StackPanel { Width = 300, Children = { title, empty, list, all } });

        disarm.Tick += (_, _) =>
        {
            disarm.Stop();
            armed = null;
            Fill();
        };
        widget.Changed += Fill;
        widget.Watching = true;
        Closed += (_, _) =>
        {
            widget.Changed -= Fill;
            widget.Watching = false;
            disarm.Stop();
        };
        Fill();
        Loaded += (_, _) => widget.Reread();
    }

    static (int, int, long, bool) Key(Server server) => (server.Port, server.Pid, server.Started, server.Owned);

    void Fill()
    {
        var shown = widget.Shown;
        var keys = shown.Select(Key).ToHashSet();
        foreach (var gone in lines.Keys.Where(k => !keys.Contains(k)).ToList())
        {
            list.Children.Remove(lines[gone].View);
            lines.Remove(gone);
        }
        for (var i = 0; i < shown.Count; i++)
        {
            var key = Key(shown[i]);
            if (!lines.TryGetValue(key, out var line))
            {
                lines[key] = line = Row(shown[i]);
                list.Children.Insert(i, line.View);
            }
            Update(line, shown[i]);
        }
        empty.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    Line Row(Server server)
    {
        var port = Text(server.Port.ToString(CultureInfo.InvariantCulture), 12, font: Display);
        port.Width = 52;
        DockPanel.SetDock(port, Dock.Left);
        var folder = Text("", 10);
        var scope = Text("", 10, muted: true);
        var body = new StackPanel { Children = { Text(server.Name, 11), folder, scope } };
        var content = new DockPanel { Children = { port, body } };
        var row = new DockPanel();
        var line = new Line
        {
            Server = server,
            View = new Border { Padding = new Thickness(6), CornerRadius = new CornerRadius(8), Child = row },
            Folder = folder,
            Scope = scope
        };
        var open = Bare(content, Loc.F("serversOpen", server.Port), () => widget.Open(line.Server));
        var copy = Bare(Glyph(CopyGlyph, 12), Loc.T("serversCopy"), () => widget.Copy(line.Server));
        copy.Margin = new Thickness(6, 0, 0, 0);
        if (widget.CanStop(server))
        {
            line.Stop = Bare(Text("", 10.5), Loc.T("serversStop"), () => Stop(line));
            line.Stop.Margin = new Thickness(6, 0, 0, 0);
            DockPanel.SetDock(line.Stop, Dock.Right);
            row.Children.Add(line.Stop);
        }
        DockPanel.SetDock(copy, Dock.Right);
        row.Children.Add(copy);
        row.Children.Add(open);
        return line;
    }

    void Update(Line line, Server server)
    {
        line.Server = server;
        line.Folder.Text = server.FolderName ?? "";
        line.Folder.Visibility = server.Folder is null ? Visibility.Collapsed : Visibility.Visible;
        line.View.ToolTip = server.Folder;
        line.Scope.Text = Loc.T(server.Local ? "serversLocal" : "serversNetwork");
        if (line.Stop is null) return;
        var text = armed == Key(server) ? Loc.F("serversConfirm", server.Name) : Loc.T("serversStop");
        ((TextBlock)line.Stop.Content).Text = text;
        AutomationProperties.SetName(line.Stop, text);
    }

    async void Stop(Line line)
    {
        var confirmed = armed == Key(line.Server);
        armed = confirmed ? null : Key(line.Server);
        disarm.Stop();
        if (!confirmed) disarm.Start();
        Fill();
        if (confirmed) await widget.Stop(line.Server);
    }
}
