using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using WinDock.Services;
using WinDock.ViewModels;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace WinDock.Views;

public sealed class ColorPickWindow : Window
{
    const int Cells = 11, Half = Cells / 2;
    const double Zoom = 10, Reach = 18;

    readonly Drawing.Bitmap capture;
    readonly BitmapSource source;
    readonly Drawing.Rectangle screen;
    readonly Action<string> picked;
    readonly Line vertical = new() { StrokeThickness = 1, IsHitTestVisible = false };
    readonly Line horizontal = new() { StrokeThickness = 1, IsHitTestVisible = false };
    readonly Border label;
    readonly Border swatch = new() { Height = 14, CornerRadius = new CornerRadius(3) };
    readonly TextBlock code = new() { Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
    readonly Image lens = new() { Width = Cells * Zoom, Height = Cells * Zoom, Stretch = Stretch.Fill };
    readonly Border mark = new() { Width = Zoom, Height = Zoom, BorderThickness = new Thickness(1.5), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    Drawing.Point at;

    ColorPickWindow(Drawing.Bitmap capture, Drawing.Rectangle screen, Action<string> picked)
    {
        this.capture = capture;
        this.screen = screen;
        this.picked = picked;
        source = ToSource(capture);

        Native.GetCursorPos(out var cursor);
        at = Inside(ToCapture(screen, new Drawing.Point(cursor.X, cursor.Y)));

        RenderOptions.SetBitmapScalingMode(lens, BitmapScalingMode.NearestNeighbor);
        var lensGrid = new Grid
        {
            Width = Cells * Zoom,
            Height = Cells * Zoom,
            Children = { lens, mark }
        };
        label = new Border
        {
            Width = Cells * Zoom + 12,
            Padding = new Thickness(6),
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(Color.FromArgb(0xEE, 0x1B, 0x1D, 0x24)),
            IsHitTestVisible = false,
            Child = new StackPanel { Children = { lensGrid, swatch, code } }
        };

        var overlay = new Canvas { IsHitTestVisible = false, Children = { vertical, horizontal, label } };
        Content = new Grid { Children = { new Image { Source = source, Stretch = Stretch.Fill }, overlay } };

        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        Background = Brushes.Black;
        Cursor = Cursors.None;
        Width = screen.Width;
        Height = screen.Height;

        SourceInitialized += (_, _) => Cover();
        Loaded += (_, _) =>
        {
            Cover();
            Activate();
            Redraw();
        };
        SizeChanged += (_, _) => Redraw();
        MouseMove += (_, e) =>
        {
            var p = e.GetPosition(this);
            at = Inside(new Drawing.Point((int)(p.X * capture.Width / ActualWidth), (int)(p.Y * capture.Height / ActualHeight)));
            Redraw();
        };
        MouseLeftButtonDown += (_, _) => Done(true);
        MouseRightButtonDown += (_, _) => Done(false);
        KeyDown += (_, e) =>
        {
            switch (e.Key)
            {
                case Key.Enter: Done(true); break;
                case Key.Escape: Done(false); break;
                case Key.Left: Step(-1, 0); break;
                case Key.Right: Step(1, 0); break;
                case Key.Up: Step(0, -1); break;
                case Key.Down: Step(0, 1); break;
                default: return;
            }
            e.Handled = true;
        };
        Closed += (_, _) => capture.Dispose();
    }

    public static void Open(Action<string> picked)
    {
        var screen = Forms.Screen.AllScreens.Select(s => s.Bounds).Aggregate(Drawing.Rectangle.Union);
        var capture = new Drawing.Bitmap(screen.Width, screen.Height, Drawing.Imaging.PixelFormat.Format32bppArgb);
        try
        {
            using (var graphics = Drawing.Graphics.FromImage(capture)) graphics.CopyFromScreen(screen.Location, Drawing.Point.Empty, screen.Size);
            new ColorPickWindow(capture, screen, picked).Show();
        }
        catch
        {
            capture.Dispose();
            throw;
        }
    }

    public static Drawing.Point ToCapture(Drawing.Rectangle screen, Drawing.Point point) => new(point.X - screen.X, point.Y - screen.Y);

    public static int LensStart(int at, int size) => Math.Clamp(at - Half, 0, size - Cells);

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Dispatcher.BeginInvoke(Cover);
    }

    void Cover() => Native.SetWindowPos(new WindowInteropHelper(this).Handle, Native.HWND_TOPMOST, screen.X, screen.Y, screen.Width, screen.Height, 0);

    internal static BitmapSource ToSource(Drawing.Bitmap bitmap)
    {
        var handle = bitmap.GetHbitmap();
        try
        {
            var source = Imaging.CreateBitmapSourceFromHBitmap(handle, nint.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        finally
        {
            Native.DeleteObject(handle);
        }
    }

    Drawing.Point Inside(Drawing.Point p) => new(Math.Clamp(p.X, 0, capture.Width - 1), Math.Clamp(p.Y, 0, capture.Height - 1));

    void Step(int dx, int dy)
    {
        at = Inside(new Drawing.Point(at.X + dx, at.Y + dy));
        Redraw();
    }

    void Done(bool keep)
    {
        var hex = keep ? Under() : null;
        Close();
        if (hex is not null) picked(hex);
    }

    string Under()
    {
        var color = capture.GetPixel(at.X, at.Y);
        return ColorPickWidget.Hex(color.R, color.G, color.B);
    }

    void Redraw()
    {
        var x = (at.X + 0.5) * ActualWidth / capture.Width;
        var y = (at.Y + 0.5) * ActualHeight / capture.Height;
        vertical.X1 = vertical.X2 = x;
        vertical.Y2 = ActualHeight;
        horizontal.Y1 = horizontal.Y2 = y;
        horizontal.X2 = ActualWidth;

        var color = capture.GetPixel(at.X, at.Y);
        swatch.Background = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
        vertical.Stroke = horizontal.Stroke = mark.BorderBrush = color.GetBrightness() > 0.5 ? Brushes.Black : Brushes.White;
        code.Text = Under();
        var startX = LensStart(at.X, capture.Width);
        var startY = LensStart(at.Y, capture.Height);
        lens.Source = new CroppedBitmap(source, new Int32Rect(startX, startY, Cells, Cells));
        mark.Margin = new Thickness((at.X - startX) * Zoom, (at.Y - startY) * Zoom, 0, 0);

        var left = x + Reach;
        if (left + label.ActualWidth > ActualWidth) left = x - Reach - label.ActualWidth;
        var top = y + Reach;
        if (top + label.ActualHeight > ActualHeight) top = y - Reach - label.ActualHeight;
        Canvas.SetLeft(label, left);
        Canvas.SetTop(label, top);
    }
}
