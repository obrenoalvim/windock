using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Views;

public sealed class QrPanel : Flyout
{
    const int Box = 220;

    readonly QrWidget widget;
    readonly TextBox input;
    readonly Image picture = new() { Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock message;
    readonly DispatcherTimer pause = new() { Interval = TimeSpan.FromMilliseconds(250) };
    bool[,]? modules;

    public QrPanel(QrWidget widget, bool dark) : base(dark)
    {
        this.widget = widget;
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.NearestNeighbor);
        input = Field(new TextBox { Margin = new Thickness(0, 0, 0, 10) });
        AutomationProperties.SetName(input, Loc.T("qrInput"));
        message = new TextBlock
        {
            Foreground = Paint("#1B1D24"),
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16)
        };
        var frame = new Grid { Width = Box, Height = Box, Background = Brushes.White, Margin = new Thickness(0, 0, 0, 10), Children = { picture, message } };

        pause.Tick += (_, _) =>
        {
            pause.Stop();
            Refresh();
        };
        input.TextChanged += (_, _) =>
        {
            pause.Stop();
            pause.Start();
        };

        var copy = Action(Loc.T("qrCopyImage"), () =>
        {
            pause.Stop();
            Refresh();
            if (modules is { } shown) widget.Copy(shown);
        });
        var title = Text(Loc.T("widget_qrcode"), 13, font: Display);
        title.Margin = new Thickness(0, 0, 0, 10);
        SetBody(new StackPanel { Width = 320, Children = { title, input, frame, copy } });
        Refresh();
        Loaded += (_, _) => input.Focus();
    }

    void Refresh()
    {
        var text = input.Text;
        modules = text.Length == 0 ? null : QrCode.Encode(text);
        message.Text = modules is not null ? "" : text.Length == 0 ? Loc.T("qrEmpty") : Loc.T("qrTooLong");
        Draw(VisualTreeHelper.GetDpi(this).DpiScaleX);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Draw(newDpi.DpiScaleX);
    }

    void Draw(double dpiScale) => picture.Source = modules is { } shown ? Picture(shown, dpiScale) : null;

    public static BitmapSource Picture(bool[,] modules, double dpiScale) =>
        QrCode.Render(modules, Math.Max(1, (int)(Box * dpiScale / QrCode.Span(modules))), 96 * dpiScale);
}
