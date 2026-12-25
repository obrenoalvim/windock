using System.Windows;
using System.Windows.Controls;
using WinDock.Services;

namespace WinDock.Views;

public sealed class UsagePanel : Flyout
{
    const int Shown = 8;

    readonly UsageMeter meter;
    readonly TextBlock total;
    readonly TextBlock yesterday;
    readonly StackPanel list = new();
    readonly TextBlock note;
    readonly Dictionary<string, string> names = [];
    readonly Border clear;
    bool armed;

    public UsagePanel(UsageMeter meter, bool dark) : base(dark)
    {
        this.meter = meter;
        var title = Text(Loc.T("widget_usage"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 8);
        total = Text("", 12);
        yesterday = Text("", 11, muted: true);
        yesterday.Margin = new Thickness(0, 2, 0, 10);
        note = Text(Loc.T("usageEmpty"), 11, muted: true);
        note.TextTrimming = TextTrimming.None;
        note.TextWrapping = TextWrapping.Wrap;
        var privacy = Text(Loc.T("usageNote"), 10, muted: true);
        privacy.Margin = new Thickness(0, 8, 0, 0);
        clear = Action(Loc.T("usageClear"), Clear);
        clear.Margin = new Thickness(0, 8, 0, 0);
        SetBody(new StackPanel { Width = 300, Children = { title, total, yesterday, list, note, privacy, clear } });
        Fill();
        meter.Sampled += Fill;
        Closed += (_, _) => meter.Sampled -= Fill;
    }

    void Fill()
    {
        var day = DateOnly.FromDateTime(DateTime.Now);
        var rows = meter.Data.Top(day, Shown).Where(r => r.Seconds >= 30).ToList();
        var most = rows.Count == 0 ? 0 : rows[0].Seconds;
        total.Text = Loc.F("usageTotal", AppUsage.Long(meter.Data.Total(day)));
        yesterday.Text = Loc.F("usageYesterday", AppUsage.Long(meter.Data.Total(day.AddDays(-1))));
        list.Children.Clear();
        foreach (var (app, seconds) in rows) list.Children.Add(Row(app, seconds, most));
        note.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        clear.Visibility = meter.Data.IsEmpty ? Visibility.Collapsed : Visibility.Visible;
    }

    StackPanel Row(string app, double seconds, double most)
    {
        if (!names.TryGetValue(app, out var name)) names[app] = name = UsageMeter.Friendly(app);
        var time = Text(AppUsage.Long(seconds), 10.5, muted: true);
        time.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(time, Dock.Right);
        var head = new DockPanel { Children = { time, Text(name, 11) } };
        var bar = Meter(most > 0 ? seconds / most : 0, Ink);
        bar.Margin = new Thickness(0, 4, 0, 10);
        return new StackPanel { Children = { head, bar } };
    }

    void Clear()
    {
        if (!armed)
        {
            armed = true;
            Label(Loc.T("usageSure"));
            return;
        }
        armed = false;
        meter.Data.Clear();
        meter.Flush();
        Label(Loc.T("usageClear"));
        Fill();
    }

    void Label(string text) => ((TextBlock)((StackPanel)clear.Child).Children[0]).Text = text;
}
