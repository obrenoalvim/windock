using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using WinDock.Services;

namespace WinDock.Views;

public sealed class TrayPanel : Flyout
{
    readonly Action showWindowsTray;
    readonly StackPanel body = new() { Width = 300 };

    public TrayPanel(bool dark, Action showWindowsTray) : base(dark)
    {
        this.showWindowsTray = showWindowsTray;
        SetBody(body);
        Render();
    }

    void Render()
    {
        body.Children.Clear();
        body.Children.Add(Text(Loc.T("trayTitle"), 13, font: Display));
        var apps = TrayApps.Running();
        var list = new StackPanel { Margin = new Thickness(-6, 12, -6, 10) };
        foreach (var app in apps) list.Children.Add(Row(app));
        if (apps.Count == 0)
        {
            var empty = Text(Loc.T("trayEmpty"), 11, muted: true);
            empty.TextWrapping = TextWrapping.Wrap;
            empty.Margin = new Thickness(6, 0, 6, 0);
            list.Children.Add(empty);
        }
        body.Children.Add(new ScrollViewer { Content = list, MaxHeight = 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        void ShowWindows()
        {
            SafeClose();
            showWindowsTray();
        }
        var face = Action(Loc.T("trayShowWindows"), ShowWindows, "");
        var windows = Bare(face, Loc.T("trayShowWindows"), ShowWindows);
        windows.GotKeyboardFocus += (_, _) => face.BorderBrush = Ink;
        windows.LostKeyboardFocus += (_, _) => face.BorderBrush = Track;
        body.Children.Add(windows);
    }

    Border Row(TrayApp app)
    {
        var icon = new Image { Width = 22, Height = 22, Source = ShellIcons.ForPath(app.Exe, 64), Margin = new Thickness(0, 0, 10, 0) };
        RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
        var quitFace = new Border
        {
            Width = 26,
            Height = 26,
            CornerRadius = new CornerRadius(8),
            Background = Brushes.Transparent,
            ToolTip = Loc.T("trayEnd"),
            Child = Centered(Glyph("", 11))
        };
        var quit = Bare(quitFace, Loc.F("trayQuitOf", app.Name), End);
        quit.MouseEnter += (_, _) => quitFace.Background = Paint("#40E5483B");
        quit.MouseLeave += (_, _) => quitFace.Background = Brushes.Transparent;
        quit.GotKeyboardFocus += (_, _) => quitFace.Background = Paint("#40E5483B");
        quit.LostKeyboardFocus += (_, _) => quitFace.Background = Brushes.Transparent;

        void End()
        {
            if (!TrayApps.End(app)) quitFace.ToolTip = Loc.T("trayEndFailed");
            var later = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            later.Tick += (_, _) =>
            {
                later.Stop();
                Render();
            };
            later.Start();
        }

        void Open()
        {
            SafeClose();
            TrayApps.Open(app);
        }

        var label = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(icon, Dock.Left);
        label.Children.Add(icon);
        label.Children.Add(Text(app.Name, 11.5));
        var open = Bare(label, Loc.F("openOf", app.Name), Open);

        var line = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(quit, Dock.Right);
        line.Children.Add(quit);
        line.Children.Add(open);

        var row = new Border
        {
            Padding = new Thickness(6, 4, 4, 4),
            CornerRadius = new CornerRadius(10),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            ToolTip = app.Exe,
            Child = line
        };
        row.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            Open();
        };
        row.MouseEnter += (_, _) => row.Background = Hover;
        row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
        row.GotKeyboardFocus += (_, _) => row.Background = Hover;
        row.LostKeyboardFocus += (_, _) => row.Background = Brushes.Transparent;
        return row;
    }

    static TextBlock Centered(TextBlock glyph)
    {
        glyph.HorizontalAlignment = HorizontalAlignment.Center;
        return glyph;
    }
}
