using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using WinDock.Services;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace WinDock.Views;

public sealed class TextGrabWindow : Window
{
    static readonly List<TextGrabWindow> open = [];
    static readonly EventHandler onDisplays = (_, _) => CancelAll();
    static readonly SessionSwitchEventHandler onSession = (_, _) => CancelAll();

    readonly Drawing.Bitmap capture;
    readonly Drawing.Rectangle monitor;
    readonly Action<Drawing.Bitmap> picked;
    readonly System.Windows.Shapes.Path shade = new() { Fill = Brushes.Black, Opacity = 0.45, IsHitTestVisible = false };
    readonly Border frame = new() { BorderBrush = Brushes.White, BorderThickness = new Thickness(1.5), IsHitTestVisible = false, Visibility = Visibility.Collapsed };
    Point? from;
    Point to;

    TextGrabWindow(Drawing.Bitmap capture, Drawing.Rectangle monitor, Action<Drawing.Bitmap> picked)
    {
        this.capture = capture;
        this.monitor = monitor;
        this.picked = picked;

        var overlay = new Canvas { IsHitTestVisible = false, Children = { shade, frame } };
        Content = new Grid { Children = { new Image { Source = ColorPickWindow.ToSource(capture), Stretch = Stretch.Fill }, overlay } };

        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        Background = Brushes.Black;
        Cursor = Cursors.Cross;
        Width = monitor.Width;
        Height = monitor.Height;

        SourceInitialized += (_, _) => Cover();
        Loaded += (_, _) =>
        {
            Cover();
            Activate();
            Draw();
        };
        SizeChanged += (_, _) => Draw();
        Deactivated += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            if (open.Count > 0 && !open.Any(w => w.IsActive)) CancelAll();
        });
        MouseLeftButtonDown += (_, e) =>
        {
            from = to = e.GetPosition(this);
            CaptureMouse();
            Draw();
        };
        MouseMove += (_, e) =>
        {
            if (from is null) return;
            to = e.GetPosition(this);
            Draw();
        };
        MouseLeftButtonUp += (_, _) =>
        {
            if (from is not { } start) return;
            from = null;
            ReleaseMouseCapture();
            var area = TextGrab.Area(monitor, OnMonitor(start), OnMonitor(to));
            Finish(TextGrab.Large(area) ? capture.Clone(area, capture.PixelFormat) : null);
        };
        MouseRightButtonDown += (_, _) => CancelAll();
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            CancelAll();
            e.Handled = true;
        };
        Closed += (_, _) =>
        {
            open.Remove(this);
            capture.Dispose();
            if (open.Count > 0) return;
            SystemEvents.DisplaySettingsChanged -= onDisplays;
            SystemEvents.SessionSwitch -= onSession;
        };
    }

    public static void Open(Action<Drawing.Bitmap> picked, Action failed, Action<Drawing.Bitmap, Drawing.Rectangle>? copy = null, IReadOnlyList<Drawing.Rectangle>? screens = null)
    {
        if (open.Count > 0) return;
        var monitors = screens ?? Forms.Screen.AllScreens.Select(s => s.Bounds).ToList();
        if (Freeze(monitors, copy ?? CopyScreen) is not { } captures)
        {
            failed();
            return;
        }
        SystemEvents.DisplaySettingsChanged += onDisplays;
        SystemEvents.SessionSwitch += onSession;
        foreach (var (monitor, capture) in monitors.Zip(captures))
        {
            var window = new TextGrabWindow(capture, monitor, picked);
            open.Add(window);
            window.Show();
        }
    }

    static List<Drawing.Bitmap>? Freeze(IReadOnlyList<Drawing.Rectangle> monitors, Action<Drawing.Bitmap, Drawing.Rectangle> copy)
    {
        var captures = new List<Drawing.Bitmap>();
        try
        {
            foreach (var monitor in monitors)
            {
                captures.Add(new Drawing.Bitmap(monitor.Width, monitor.Height, Drawing.Imaging.PixelFormat.Format32bppArgb));
                copy(captures[^1], monitor);
            }
            return captures;
        }
        catch (Exception e)
        {
            captures.ForEach(capture => capture.Dispose());
            App.Log(e);
            return null;
        }
    }

    static void CopyScreen(Drawing.Bitmap capture, Drawing.Rectangle monitor)
    {
        using var graphics = Drawing.Graphics.FromImage(capture);
        graphics.CopyFromScreen(monitor.Location, Drawing.Point.Empty, monitor.Size);
    }

    static void CancelAll()
    {
        if (open.Count > 0) open[0].Finish(null);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Dispatcher.BeginInvoke(Cover);
    }

    void Cover() => Native.SetWindowPos(new WindowInteropHelper(this).Handle, Native.HWND_TOPMOST, monitor.X, monitor.Y, monitor.Width, monitor.Height, 0);

    Drawing.Point OnMonitor(Point p) =>
        new(monitor.X + (int)(p.X * capture.Width / ActualWidth), monitor.Y + (int)(p.Y * capture.Height / ActualHeight));

    void Finish(Drawing.Bitmap? area)
    {
        foreach (var window in open.ToList()) window.Close();
        if (area is not null) picked(area);
    }

    void Draw()
    {
        var full = new Rect(0, 0, ActualWidth, ActualHeight);
        if (from is not { } start)
        {
            shade.Data = new RectangleGeometry(full);
            frame.Visibility = Visibility.Collapsed;
            return;
        }
        var box = Bounds(start, to);
        shade.Data = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(full), new RectangleGeometry(box));
        Canvas.SetLeft(frame, box.X);
        Canvas.SetTop(frame, box.Y);
        frame.Width = box.Width;
        frame.Height = box.Height;
        frame.Visibility = Visibility.Visible;
    }

    static Rect Bounds(Point a, Point b) => new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
}
