using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;
using Forms = System.Windows.Forms;

namespace WinDock.Views;

public sealed class QuickSearchPanel : Flyout
{
    static readonly TimeSpan Stale = TimeSpan.FromMinutes(10);
    static Task<List<CatalogEntry>>? programs;
    static DateTime programsAt;
    static QuickSearchPanel? current;

    readonly MainViewModel main;
    readonly TextBox input;
    readonly StackPanel rows = new();
    List<QuickSearch.Candidate<Hit>> hits = [];
    int selected;
    string announced = "";
    nint previous;

    sealed record Hit(string Name, string Kind, string? Icon, Action Run, Action? Another);

    QuickSearchPanel(MainViewModel main) : base(DockTheme.Find(main.Dock.Theme, main.Dock.Custom).Dark)
    {
        this.main = main;
        input = Field(new TextBox { Margin = new Thickness(0, 0, 0, 8) });
        AutomationProperties.SetName(input, Loc.T("quickSearchHint"));
        input.TextChanged += (_, _) =>
        {
            selected = 0;
            Refresh();
        };
        input.PreviewKeyDown += OnKey;
        rows.Width = 420;
        SetBody(new StackPanel { Width = 420, Children = { input, rows } });
        Refresh();
        var pending = Programs();
        if (!pending.IsCompleted) pending.ContinueWith(_ => Dispatcher.BeginInvoke((Action)Refresh), TaskScheduler.Default);
        Loaded += (_, _) =>
        {
            input.Focus();
            Announce();
        };
    }

    public static void Warm() => Programs();

    public static void Open(MainViewModel main)
    {
        if (current is { IsVisible: true })
        {
            current.Dismiss();
            return;
        }
        if (Native.FullScreenApp()) return;
        current = new QuickSearchPanel(main);
        current.Summon();
    }

    void Summon()
    {
        previous = Native.GetForegroundWindow();
        var screen = Forms.Screen.FromPoint(Forms.Cursor.Position);
        var bounds = screen.Bounds;
        ShowAt(bounds.Left + bounds.Width / 2.0, bounds.Top + bounds.Height * 0.4, screen, DockEdge.Top);
    }

    static Task<List<CatalogEntry>> Programs()
    {
        if (programs is null || programs.IsFaulted || DateTime.UtcNow - programsAt > Stale)
        {
            programs = Task.Run(() => Catalog.Load());
            programsAt = DateTime.UtcNow;
        }
        return programs;
    }

    void Refresh()
    {
        var query = input.Text;
        var (value, _) = QuickSearch.IsSum(query) ? Calc.Evaluate(query) : default;
        hits = [];
        if (value is { } number)
        {
            var text = Calc.Plain(number, Loc.Instance.Culture);
            hits.Add(new QuickSearch.Candidate<Hit>(new Hit(Calc.Format(number, Loc.Instance.Culture), Loc.T("searchResult"), null, () => Copy(text), null), "", ""));
        }
        var uses = QuickSearchUsage.Load();
        var candidates = Candidates();
        if (string.IsNullOrWhiteSpace(query)) candidates = candidates.Where(c => c.Key.Length == 0 || uses.ContainsKey(c.Key));
        var found = QuickSearch.Rank(candidates, uses, query);
        hits.AddRange(found);
        selected = hits.Count == 0 ? 0 : Math.Min(selected, hits.Count - 1);
        Draw();
        if (IsLoaded) Announce();
    }

    IEnumerable<QuickSearch.Candidate<Hit>> Candidates()
    {
        foreach (var window in main.OpenWindows().Where(w => w.Title.Length > 0))
            yield return new(new Hit(window.Title, Loc.T("searchWindow"), window.Exe, () => WindowTracker.Activate(window.Handle), () => Another(window)), window.Title, "");
        foreach (var preset in main.Presets)
            yield return Candidate(preset.Name, QuickSearch.EnvironmentEntry(preset.Name), null, () => _ = main.ApplyAsync(preset, false));
        var texts = main.Presets.SelectMany(p => p.Model.ShownWidgets).Where(w => w.Kind == WidgetSpec.Snippets).SelectMany(w => SnippetsWidget.Parse(w.Text));
        foreach (var item in texts.Distinct())
            yield return Candidate(SnippetsWidget.Label(item), QuickSearch.TextEntry(SnippetsWidget.Label(item)), null, () => Copy(item.Text));
        if (programs is { IsCompletedSuccessfully: true })
            foreach (var entry in programs.Result)
                yield return Candidate(entry.Name, QuickSearch.ProgramEntry(entry), entry.IconSource,
                    () => Resume(entry), () => Launch(entry.Name, entry.Make()));
    }

    void Resume(CatalogEntry entry)
    {
        var pin = entry.Make();
        var match = AppMatch.For(pin);
        if (main.OpenWindows().FirstOrDefault(match.Matches) is { } window) WindowTracker.Activate(window.Handle);
        else Launch(entry.Name, pin);
    }

    void Launch(string name, PinItem pin)
    {
        if (!Launcher.Open(pin)) main.Notify(Loc.F("launchFailed", name));
    }

    void Another(AppWindow window)
    {
        if (window.AppId is { } id && Launcher.OpenAppId(id)) return;
        if (window.Exe is { } exe && Launcher.OpenFile(exe)) return;
        main.Notify(Loc.F("launchFailed", window.Title));
    }

    static QuickSearch.Candidate<Hit> Candidate(string name, (string Label, string Key) entry, string? icon, Action run, Action? another = null)
    {
        var (label, key) = entry;
        Action Counted(Action action) => () =>
        {
            QuickSearchUsage.Count(key);
            action();
        };
        return new(new Hit(name, label, icon, Counted(run), another is null ? null : Counted(another)), name, key);
    }

    void Copy(string text)
    {
        try
        {
            System.Windows.Clipboard.SetDataObject(text, true);
        }
        catch (COMException) { }
        if (previous != 0) WindowTracker.Activate(previous);
    }

    void Draw()
    {
        rows.Children.Clear();
        for (var i = 0; i < hits.Count; i++) rows.Children.Add(Row(hits[i].Item, i));
        if (hits.Count == 0) rows.Children.Add(Text(Loc.T(input.Text.Length > 0 ? "quickSearchEmpty" : "quickSearchHint"), 12, muted: true));
    }

    Border Row(Hit hit, int index)
    {
        var row = new Border
        {
            Padding = new Thickness(8, 6, 8, 6),
            CornerRadius = new CornerRadius(8),
            Background = index == selected ? Hover : Brushes.Transparent,
            Cursor = Cursors.Hand
        };
        var grid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition(),
                new ColumnDefinition { Width = GridLength.Auto }
            }
        };
        if (hit.Icon is { } path)
        {
            var image = new Image { Width = 22, Height = 22, Margin = new Thickness(0, 0, 10, 0) };
            Grid.SetColumn(image, 0);
            grid.Children.Add(image);
            Dispatcher.BeginInvoke(() =>
            {
                if (rows.Children.Contains(row)) image.Source = ShellIcons.ForPath(path, 32);
            }, DispatcherPriority.Background);
        }
        var name = Text(hit.Name, 13);
        name.TextWrapping = TextWrapping.NoWrap;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(name, 1);
        var kind = Text(hit.Kind, 10.5, muted: true);
        kind.Margin = new Thickness(10, 0, 0, 0);
        Grid.SetColumn(kind, 2);
        grid.Children.Add(name);
        grid.Children.Add(kind);
        row.Child = grid;
        row.MouseEnter += (_, _) => row.Background = Hover;
        row.MouseLeave += (_, _) => row.Background = index == selected ? Hover : Brushes.Transparent;
        row.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            selected = index;
            Choose(false);
        };
        return row;
    }

    void OnKey(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down: Move(1); break;
            case Key.Up: Move(-1); break;
            case Key.Enter: Choose(Keyboard.Modifiers.HasFlag(ModifierKeys.Control)); break;
            case Key.Escape: Dismiss(); break;
            default: return;
        }
        e.Handled = true;
    }

    void Move(int delta)
    {
        if (hits.Count == 0) return;
        selected = (selected + delta + hits.Count) % hits.Count;
        Draw();
        Announce();
    }

    void Announce()
    {
        var text = selected < hits.Count ? hits[selected].Item.Name + ", " + hits[selected].Item.Kind
            : input.Text.Length > 0 ? Loc.T("quickSearchEmpty") : "";
        if (text == announced) return;
        announced = text;
        UIElementAutomationPeer.CreatePeerForElement(input)?.RaiseNotificationEvent(
            AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, text, "quick-search");
    }

    void Choose(bool another)
    {
        if (selected >= hits.Count) return;
        var hit = hits[selected].Item;
        SafeClose();
        ((another ? hit.Another : null) ?? hit.Run)();
    }

    void Dismiss()
    {
        SafeClose();
        if (previous != 0) WindowTracker.Activate(previous);
    }
}
