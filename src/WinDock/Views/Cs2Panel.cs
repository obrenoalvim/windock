using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using WinDock.Services;

namespace WinDock.Views;

public sealed class Cs2Panel : Flyout
{
    static readonly Brush Good = Paint("#4CC38A");
    static readonly Brush Bad = Paint("#FF5A4E");
    static readonly Brush Warn = Paint("#FFB547");

    readonly StackPanel body = new() { Width = 280 };
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(500) };

    public Cs2Panel(bool dark) : base(dark)
    {
        SetBody(body);
        timer.Tick += (_, _) => Fill();
        Closed += (_, _) => timer.Stop();
        Fill();
        timer.Start();
    }

    void Fill()
    {
        body.Children.Clear();
        var title = Text("CS2", 14, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        body.Children.Add(title);

        var gsi = Cs2Gsi.Shared;
        if (gsi.Bomb is { } bomb) Planted(bomb, DateTime.Now);
        else
        {
            body.Children.Add(Text(Loc.T("cs2NoBomb"), 12));
            body.Children.Add(Wrap(Text(Loc.T("cs2NoBombHint"), 10, muted: true), 2));
        }
        if (gsi.Linked && gsi.Match is { } match)
        {
            var line = Wrap(Text(Loc.F("cs2Match", match.Map, match.Round, match.Ct, match.T), 10, muted: true), 12);
            body.Children.Add(line);
        }
    }

    void Planted(Cs2Bomb bomb, DateTime now)
    {
        var left = bomb.Left(now).TotalSeconds;
        var verdict = bomb.Verdict(now);
        var brush = verdict switch
        {
            Cs2Verdict.Late or Cs2Verdict.Lost => Bad,
            Cs2Verdict.KitOnly => Warn,
            _ => Good
        };

        body.Children.Add(Text(Math.Ceiling(left).ToString("0", CultureInfo.InvariantCulture) + " s", 28, font: Display));
        var meter = Meter(left / Cs2Bomb.FuseSeconds, brush, 5);
        meter.Margin = new Thickness(0, 6, 0, 10);
        body.Children.Add(meter);

        var headline = Wrap(Text(Headline(bomb, now, verdict), 12), 0);
        headline.Foreground = brush;
        body.Children.Add(headline);

        if (bomb.DefuseAt is not null) return;
        body.Children.Add(Option("cs2WithKit", Cs2Bomb.KitSeconds, bomb, now));
        body.Children.Add(Option("cs2NoKit", Cs2Bomb.BareSeconds, bomb, now));
    }

    static string Headline(Cs2Bomb bomb, DateTime now, Cs2Verdict verdict) => verdict switch
    {
        Cs2Verdict.Free => Loc.F("cs2PanelFree", Math.Floor(bomb.Deadline(now))),
        Cs2Verdict.KitOnly when bomb.WithoutKit => Loc.T("cs2PanelNoKit"),
        Cs2Verdict.KitOnly => Loc.F("cs2PanelKit", Math.Floor(bomb.Deadline(now))),
        Cs2Verdict.Late => Loc.F("cs2PanelLate", Math.Ceiling(bomb.Left(now).TotalSeconds), Cs2Bomb.KitSeconds),
        Cs2Verdict.Defusing => Loc.F("cs2PanelDefusing", Math.Floor(bomb.Margin)),
        _ => Loc.F("cs2PanelLost", Math.Ceiling(-bomb.Margin))
    };

    UIElement Option(string label, double needed, Cs2Bomb bomb, DateTime now)
    {
        var slack = bomb.Slack(now, needed);
        var line = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        var value = Text(Cs2Bomb.Signed(slack), 11);
        value.Foreground = slack >= 0 ? Good : Bad;
        DockPanel.SetDock(value, Dock.Right);
        line.Children.Add(value);
        line.Children.Add(Text($"{Loc.T(label)} ({needed:0}s)", 11, muted: true));
        return line;
    }

    static TextBlock Wrap(TextBlock text, double top)
    {
        text.TextWrapping = TextWrapping.Wrap;
        text.TextTrimming = TextTrimming.None;
        text.Margin = new Thickness(0, top, 0, 0);
        return text;
    }
}
