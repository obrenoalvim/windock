using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class PowerWarning : Window
{
    static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(0xF4, 0xEF, 0xE7));

    readonly Power power;
    readonly TextBlock message = new() { FontSize = 14, Foreground = Ink, Margin = new Thickness(0, 0, 0, 10) };
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(500) };

    PowerWarning(Power power)
    {
        this.power = power;
        Title = Loc.T("widget_power");
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        SizeToContent = SizeToContent.WidthAndHeight;
        Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x20, 0x29));

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(Choice(Loc.T("powerExtend"), () => power.Extend(power.Now)));
        buttons.Children.Add(Choice(Loc.T("powerCancel"), power.Cancel));
        Content = new StackPanel { Margin = new Thickness(16, 12, 16, 12), MinWidth = 240, Children = { message, buttons } };

        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            var ex = (long)Native.GetWindowLongPtr(hwnd, Native.GWL_EXSTYLE);
            Native.SetWindowLongPtr(hwnd, Native.GWL_EXSTYLE, (nint)(ex | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE));
        };
        SizeChanged += (_, _) =>
        {
            var area = SystemParameters.WorkArea;
            Left = area.Right - ActualWidth - 16;
            Top = area.Bottom - ActualHeight - 16;
        };
        timer.Tick += (_, _) => Refresh();
        power.Changed += Refresh;
        Closed += (_, _) =>
        {
            timer.Stop();
            power.Changed -= Refresh;
        };
    }

    public static void Open(Power power)
    {
        var warning = new PowerWarning(power);
        warning.timer.Start();
        warning.Refresh();
    }

    void Refresh()
    {
        if (!power.Warning || power.Left(power.Now) is not { } left || power.ScheduledAction is not { } action)
        {
            Close();
            return;
        }
        message.Text = Loc.F("powerRemaining", Loc.T(PowerWidget.ActionKey(action)), $"{(int)Math.Ceiling(left.TotalSeconds)} s");
        if (Power.BusyFullScreen()) Hide();
        else if (!IsVisible) Show();
    }

    static Button Choice(string label, Action click)
    {
        var button = new Button
        {
            Content = label,
            Focusable = false,
            Cursor = Cursors.Hand,
            Padding = new Thickness(12, 5, 12, 5),
            Margin = new Thickness(8, 0, 0, 0)
        };
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) => click();
        return button;
    }
}
