using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class IntervalPanel : Flyout
{
    readonly IntervalWidget widget;
    readonly TextBlock number;
    readonly TextBlock phase;
    readonly Button start;
    readonly Button pause;
    readonly Button resume;
    readonly Button skip;
    readonly Button restart;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(250) };

    public IntervalPanel(IntervalWidget widget, bool dark) : base(dark)
    {
        this.widget = widget;

        var title = Text(Loc.T("widget_interval"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        number = Text("", 34, font: Display);
        number.TextAlignment = TextAlignment.Center;
        number.TextTrimming = TextTrimming.None;
        number.HorizontalAlignment = HorizontalAlignment.Center;
        phase = Text("", 13);
        phase.TextAlignment = TextAlignment.Center;
        phase.TextTrimming = TextTrimming.None;
        phase.TextWrapping = TextWrapping.Wrap;
        phase.HorizontalAlignment = HorizontalAlignment.Center;
        phase.Margin = new Thickness(0, 4, 0, 0);
        AutomationProperties.SetLiveSetting(phase, AutomationLiveSetting.Polite);

        start = Tool(Loc.T("intervalStart"), () => Do(() => widget.Start(DateTime.Now)));
        pause = Tool(Loc.T("intervalPause"), () => Do(() => widget.Pause(DateTime.Now)));
        resume = Tool(Loc.T("intervalResume"), () => Do(() => widget.Resume(DateTime.Now)));
        skip = Tool(Loc.T("intervalSkip"), () => Do(() => widget.Skip(DateTime.Now)));
        restart = Tool(Loc.T("intervalRestart"), () => Do(() => widget.Start(DateTime.Now)));
        var buttons = new WrapPanel { Margin = new Thickness(0, 14, 0, 0), Children = { start, pause, resume, skip, restart } };

        SetBody(new StackPanel { Width = 300, Children = { title, number, phase, buttons } });
        widget.Tick(DateTime.Now);
        Refresh();
        timer.Tick += (_, _) =>
        {
            widget.Tick(DateTime.Now);
            Refresh();
        };
        timer.Start();
        Closed += (_, _) => timer.Stop();
    }

    void Do(Action change)
    {
        change();
        Refresh();
    }

    void Refresh()
    {
        number.Text = widget.Text;
        var shown = widget.Started ? widget.PhaseText : Loc.T("intervalIdle");
        if (phase.Text != shown)
        {
            phase.Text = shown;
            phase.Foreground = widget.Phase is IntervalPhase.Work ? Ink : Muted;
            UIElementAutomationPeer.CreatePeerForElement(phase)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
        start.Visibility = widget.Started ? Visibility.Collapsed : Visibility.Visible;
        pause.Visibility = widget.Running ? Visibility.Visible : Visibility.Collapsed;
        resume.Visibility = widget.Started && !widget.Running ? Visibility.Visible : Visibility.Collapsed;
        skip.Visibility = widget.Started ? Visibility.Visible : Visibility.Collapsed;
        restart.Visibility = widget.Started ? Visibility.Visible : Visibility.Collapsed;
    }

    Button Tool(string label, Action click)
    {
        var button = Bare(new Border
        {
            Padding = new Thickness(8, 4, 8, 4),
            CornerRadius = new CornerRadius(8),
            BorderBrush = Track,
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 6, 6),
            Child = Text(label, 11)
        }, label, click);
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            click();
        };
        return button;
    }
}
