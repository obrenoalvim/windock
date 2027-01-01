using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using WinDock.Services;
using Forms = System.Windows.Forms;

namespace WinDock.Views;

public abstract class Flyout : Window
{
    readonly Border face;
    readonly Border inner = new() { Padding = new Thickness(16, 14, 16, 14) };
    readonly DropShadowEffect shadow = new() { BlurRadius = 24, ShadowDepth = 6, Direction = 270, Opacity = 0.45 };
    bool closing;
    (double CenterX, double BarEdge, Forms.Screen Screen, DockEdge Edge)? anchor;

    protected Flyout(bool dark)
    {
        Dark = dark;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        SizeToContent = SizeToContent.WidthAndHeight;
        UseLayoutRounding = true;
        FontFamily = (FontFamily)Application.Current.FindResource("Mono");

        face = new Border
        {
            Margin = new Thickness(14),
            CornerRadius = new CornerRadius(18),
            Background = Paint(dark ? "#F21C1E26" : "#F7F8F8FA"),
            BorderBrush = Paint(dark ? "#33FFFFFF" : "#24000000"),
            BorderThickness = new Thickness(1),
            Effect = shadow,
            RenderTransformOrigin = new Point(0.5, 1),
            RenderTransform = new ScaleTransform(1, 1)
        };
        face.Child = new Scroller
        {
            Content = inner,
            Focusable = false,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        Content = face;

        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            var ex = (long)Native.GetWindowLongPtr(hwnd, Native.GWL_EXSTYLE);
            Native.SetWindowLongPtr(hwnd, Native.GWL_EXSTYLE, (nint)(ex | Native.WS_EX_TOOLWINDOW));
        };
        SizeChanged += (_, _) => Place();
        DpiChanged += (_, _) => Place();
        Deactivated += (_, _) => SafeClose();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) SafeClose();
        };
    }

    protected bool Dark { get; }
    protected Brush Ink => Paint(Dark ? "#F4EFE7" : "#1B1D24");
    protected Brush Muted => Paint(Dark ? "#B3F4EFE7" : "#991B1D24");
    protected Brush Hover => Paint(Dark ? "#24FFFFFF" : "#14000000");
    protected Brush Track => Paint(Dark ? "#26FFFFFF" : "#1A000000");
    protected static FontFamily Display => (FontFamily)Application.Current.FindResource("Display");
    protected static FontFamily Glyphs { get; } = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    protected void SetBody(UIElement body) => inner.Child = body;

    protected void Brand(string background, string border)
    {
        face.Background = Paint(background);
        face.BorderBrush = Paint(border);
    }

    public void ShowAt(double center, double barEdge, Forms.Screen screen, DockEdge edge = DockEdge.Bottom)
    {
        Opacity = 0;
        Show();
        UpdateLayout();
        anchor = (center, barEdge, screen, edge);
        shadow.Direction = edge switch { DockEdge.Top => 90, DockEdge.Left => 0, DockEdge.Right => 180, _ => 270 };
        face.RenderTransformOrigin = DockGeometry.Origin(edge);
        Place();
        Opacity = 1;
        Activate();

        var grow = new DoubleAnimation(0.88, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = new BackEase { Amplitude = 0.25, EasingMode = EasingMode.EaseOut } };
        var transform = (ScaleTransform)face.RenderTransform;
        transform.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        transform.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        face.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150)));
    }

    void Place()
    {
        if (anchor is not var (center, barEdge, screen, edge)) return;
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        Limit(Fit(center, barEdge, ActualWidth, ActualHeight, scale, screen.Bounds, edge).MaxHeight);
        UpdateLayout();
        var (x, y, _) = Fit(center, barEdge, ActualWidth, ActualHeight, scale, screen.Bounds, edge);
        Native.SetWindowPos(new WindowInteropHelper(this).Handle, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE);
    }

    public static (int X, int Y, double MaxHeight) Fit(double center, double barEdge, double width, double height, double scale, System.Drawing.Rectangle screen, DockEdge edge = DockEdge.Bottom)
    {
        var w = (int)Math.Round(width * scale);
        var maxLeft = Math.Max(screen.Left, screen.Right - w);
        if (DockGeometry.Vertical(edge))
        {
            var tall = Math.Min(Math.Round(height * scale), screen.Height);
            var left = edge == DockEdge.Left ? barEdge - 6 * scale : barEdge + 6 * scale - w;
            var top = Math.Clamp(center - tall / 2, screen.Top, screen.Bottom - tall);
            return ((int)Math.Clamp(left, screen.Left, maxLeft), (int)top, screen.Height / scale);
        }
        var below = edge == DockEdge.Top;
        var side = below ? Math.Max(barEdge - 6 * scale, screen.Top) : Math.Min(barEdge + 6 * scale, screen.Bottom);
        var room = below ? Math.Max(0, screen.Bottom - side) : Math.Max(0, side - screen.Top);
        var h = Math.Min(Math.Round(height * scale), room);
        var x = (int)Math.Clamp(center - w / 2.0, screen.Left, maxLeft);
        return (x, (int)(below ? side : side - h), room / scale);
    }

    public void Limit(double height) => face.MaxHeight = Math.Max(0, height - face.Margin.Top - face.Margin.Bottom);

    protected void SafeClose()
    {
        if (closing) return;
        closing = true;
        Dispatcher.BeginInvoke(Close);
    }

    protected TextBlock Text(string text, double size = 11, bool muted = false, FontFamily? font = null) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = muted ? Muted : Ink,
        FontFamily = font ?? FontFamily,
        TextTrimming = TextTrimming.CharacterEllipsis,
        VerticalAlignment = VerticalAlignment.Center
    };

    protected TextBox Field(TextBox box)
    {
        box.Style = (Style)Application.Current.FindResource("FlatBox");
        box.Background = Track;
        box.BorderBrush = Muted;
        box.Foreground = Ink;
        box.CaretBrush = Ink;
        return box;
    }

    protected TextBlock Glyph(string glyph, double size = 14) => new()
    {
        Text = glyph,
        FontFamily = Glyphs,
        FontSize = size,
        Foreground = Ink,
        VerticalAlignment = VerticalAlignment.Center
    };

    protected Border Action(string label, Action click, string? glyph = null)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        if (glyph is not null)
        {
            var icon = Glyph(glyph, 12);
            icon.Margin = new Thickness(0, 0, 8, 0);
            row.Children.Add(icon);
        }
        row.Children.Add(Text(label, 11));
        var button = new Border
        {
            Padding = new Thickness(10, 7, 12, 7),
            CornerRadius = new CornerRadius(10),
            Background = Brushes.Transparent,
            BorderBrush = Track,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            Child = row
        };
        button.MouseEnter += (_, _) => button.Background = Hover;
        button.MouseLeave += (_, _) => button.Background = Brushes.Transparent;
        button.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            click();
        };
        return button;
    }

    protected static Button Bare(UIElement content, string name, Action click)
    {
        var button = new Button
        {
            Content = content,
            Cursor = Cursors.Hand,
            Template = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) }
        };
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => click();
        return button;
    }

    protected Grid Meter(double value, Brush fill, double height = 6)
    {
        var bar = new Border
        {
            CornerRadius = new CornerRadius(height / 2),
            Background = fill,
            RenderTransformOrigin = new Point(0, 0.5),
            RenderTransform = new ScaleTransform(Math.Clamp(value, 0, 1), 1)
        };
        return new Grid
        {
            Height = height,
            Children = { new Border { CornerRadius = new CornerRadius(height / 2), Background = Track }, bar }
        };
    }

    protected static void SetMeter(Grid meter, double value) =>
        ((ScaleTransform)((Border)meter.Children[1]).RenderTransform).ScaleX = Math.Clamp(value, 0, 1);

    protected static SolidColorBrush Paint(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    protected sealed class Scroller : ScrollViewer
    {
        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            if (ScrollableHeight > 0) base.OnMouseWheel(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (ScrollableHeight > 0 && e.Key is not (Key.Left or Key.Right)) base.OnKeyDown(e);
        }
    }
}
