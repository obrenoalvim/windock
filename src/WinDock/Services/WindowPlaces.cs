using System.Runtime.InteropServices;
using WinDock.Models;
using WinDock.ViewModels;
using Forms = System.Windows.Forms;

namespace WinDock.Services;

public sealed record MovedWindow(nint Handle, WindowPlace Before);

public static class WindowPlaces
{
    public const int MaxPlaces = 200;
    const int MaxCoordinate = 100_000;
    const int TitleHeight = 30, TitleGrab = 80, TitleSlack = 8;
    const int ShowMaximized = 3, ShowNoActivate = 4;
    const int StyleIndex = -16;
    const long ThickFrame = 0x40000, MaximizeBox = 0x10000, Maximized = 0x1000000;
    const uint NoZOrder = 0x4, FrameChanged = 0x20;
    const int FrameMetric = 32, PaddedBorderMetric = 92;

    public static Box Fit(Box saved, MonitorSpot was, IReadOnlyList<MonitorSpot> screens, Box primary)
    {
        var unchanged = screens.Contains(was);
        if (unchanged && screens.Any(s => TitleReachable(saved, s.Bounds))) return saved;
        var area = unchanged ? was.Bounds : primary;
        var width = Math.Min(saved.Width, area.Width);
        var height = Math.Min(saved.Height, area.Height);
        var x = Math.Clamp(saved.X, area.X, area.X + area.Width - width);
        var y = Math.Clamp(saved.Y, area.Y, area.Y + area.Height - height);
        return new Box(x, y, width, height);
    }

    static bool TitleReachable(Box window, Box screen) =>
        window.Y >= screen.Y - TitleSlack && window.Y <= screen.Y + screen.Height - TitleHeight
        && Math.Min(window.X + window.Width, screen.X + screen.Width) - Math.Max(window.X, screen.X) >= Math.Min(window.Width, TitleGrab);

    public static ILookup<string, AppWindow> Assign(IEnumerable<PinItem> pins, IEnumerable<AppWindow> windows)
    {
        var matches = PinGroups.Flatten(pins).Where(p => !p.Separator).DistinctBy(p => p.Identity).Select(p => (p.Identity, Match: AppMatch.For(p))).ToList();
        return windows
            .Select(w => (Window: w, Owner: matches.FirstOrDefault(m => m.Match.Matches(w)).Identity ?? matches.FirstOrDefault(m => m.Match.Hosts(w)).Identity))
            .Where(a => a.Owner is not null)
            .ToLookup(a => a.Owner!, a => a.Window);
    }

    public static bool ShouldArrange(bool wanted, bool fullscreenInFront, int places) => wanted && !fullscreenInFront && places > 0;

    public static List<WindowPlace>? Clean(IEnumerable<WindowPlace?>? places)
    {
        var good = (places ?? [])
            .OfType<WindowPlace>()
            .Where(p => p is { Pin.Length: > 0 } && Usable(p.Window) && Usable(p.Monitor))
            .Take(MaxPlaces)
            .ToList();
        return good.Count > 0 ? good : null;
    }

    static bool Usable(Box? box) =>
        box is { Width: > 0 and <= MaxCoordinate, Height: > 0 and <= MaxCoordinate, X: >= -MaxCoordinate and <= MaxCoordinate, Y: >= -MaxCoordinate and <= MaxCoordinate };

    public static IReadOnlyList<(nint Handle, WindowPlace Place, Box Target)> Plan(
        IReadOnlyList<PinItem> pins, IReadOnlyList<WindowPlace> places, IReadOnlyList<AppWindow> windows, IReadOnlyList<MonitorSpot> screens, Box primary)
    {
        var plan = new List<(nint, WindowPlace, Box)>();
        foreach (var owned in Assign(pins, windows))
        {
            var saved = places.Where(p => p.Pin == owned.Key);
            foreach (var (window, place) in owned.Where(w => !w.Minimized).Zip(saved))
                plan.Add((window.Handle, place, Fit(place.Window, new(place.Monitor, place.Dpi), screens, primary)));
        }
        return plan;
    }

    public static List<WindowPlace> Merge(IReadOnlyList<WindowPlace>? old, IReadOnlyList<WindowPlace> fresh, IReadOnlyList<PinItem> pins)
    {
        var own = PinGroups.Flatten(pins).Select(p => p.Identity).ToHashSet();
        var seen = fresh.Select(p => p.Pin).ToHashSet();
        return fresh.Concat((old ?? []).Where(p => own.Contains(p.Pin) && !seen.Contains(p.Pin))).Take(MaxPlaces).ToList();
    }

    public static List<WindowPlace> Capture(IReadOnlyList<PinItem> shared, IReadOnlyList<PinItem> pins, IReadOnlyList<AppWindow> windows)
    {
        var list = new List<WindowPlace>();
        var own = PinGroups.Flatten(pins).Where(p => !p.Separator).Select(p => p.Identity).ToHashSet();
        foreach (var owned in Assign(shared.Concat(pins), windows).Where(a => own.Contains(a.Key)))
        {
            foreach (var window in owned.Where(w => !w.Minimized))
            {
                if (list.Count >= MaxPlaces) return list;
                if (Read(window.Handle, owned.Key) is { } place) list.Add(place);
            }
        }
        return list;
    }

    public static IReadOnlyList<MovedWindow> Arrange(IReadOnlyList<PinItem> pins, IReadOnlyList<WindowPlace> places, IReadOnlyList<AppWindow> windows)
    {
        var screens = Forms.Screen.AllScreens.Select(Spot).ToList();
        var primary = Of(Forms.Screen.PrimaryScreen!.WorkingArea);
        var moved = new List<MovedWindow>();
        foreach (var (handle, place, target) in Plan(pins, places, windows, screens, primary))
        {
            if (Read(handle, place.Pin) is not { } before) continue;
            var there = place.Maximized
                ? before.Maximized && before.Monitor == Spot(Forms.Screen.FromRectangle(Rectangle(target))).Bounds
                : !before.Maximized && before.Window == target;
            if (!there && Put(handle, place.Maximized, target)) moved.Add(new(handle, before));
        }
        return moved;
    }

    public static void Undo(IReadOnlyList<MovedWindow> moved)
    {
        foreach (var (handle, before) in moved) Put(handle, before.Maximized, Restored(before));
    }

    public static Box Restored(WindowPlace before)
    {
        var (window, monitor) = (before.Window, before.Monitor);
        var x = window.X + window.Width / 2;
        var y = window.Y + window.Height / 2;
        if (!before.Maximized || (x >= monitor.X && x < monitor.X + monitor.Width && y >= monitor.Y && y < monitor.Y + monitor.Height)) return window;
        return new(monitor.X + Math.Max(0, (monitor.Width - window.Width) / 2), monitor.Y + Math.Max(0, (monitor.Height - window.Height) / 2),
            Math.Min(window.Width, monitor.Width), Math.Min(window.Height, monitor.Height));
    }

    public static bool FullscreenInFront()
    {
        if (Native.FullScreenApp()) return true;
        var front = Native.GetForegroundWindow();
        if (front == 0 || Native.ClassOf(front) is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return false;
        Native.GetWindowThreadProcessId(front, out var pid);
        return pid != Environment.ProcessId
               && MonitorOf(Native.MonitorFromWindow(front, 2)) is { } info
               && Native.GetWindowRect(front, out var r)
               && IsFullscreen(front, r, info.Monitor);
    }

    static WindowPlace? Read(nint hwnd, string pin)
    {
        var placement = Placement();
        var monitor = Native.MonitorFromWindow(hwnd, 2);
        if (Native.IsIconic(hwnd) || MonitorOf(monitor) is not { } info) return null;
        if (!Native.GetWindowPlacement(hwnd, ref placement) || !Native.GetWindowRect(hwnd, out var now)) return null;
        if (IsFullscreen(hwnd, now, info.Monitor)) return null;
        var maximized = placement.ShowCmd == ShowMaximized;
        var normal = placement.NormalPosition;
        return new WindowPlace
        {
            Pin = pin,
            Window = maximized
                ? new Box(normal.Left + info.Work.Left - info.Monitor.Left, normal.Top + info.Work.Top - info.Monitor.Top, normal.Width, normal.Height)
                : Of(now),
            Maximized = maximized,
            Monitor = Of(info.Monitor),
            Dpi = Dpi(monitor)
        };
    }

    static bool Put(nint hwnd, bool maximized, Box target)
    {
        if (!Native.IsWindowVisible(hwnd) || Native.IsIconic(hwnd) || Native.IsHungAppWindow(hwnd)) return false;
        var monitor = Native.MonitorFromPoint(new Native.Point { X = target.X + target.Width / 2, Y = target.Y + target.Height / 2 }, 2);
        if (MonitorOf(monitor) is not { } info) return false;
        if (maximized || Native.IsZoomed(hwnd))
        {
            var placement = Placement();
            if (!Native.GetWindowPlacement(hwnd, ref placement)) return false;
            var left = target.X - (info.Work.Left - info.Monitor.Left);
            var top = target.Y - (info.Work.Top - info.Monitor.Top);
            placement.Flags = 0;
            placement.ShowCmd = ShowNoActivate;
            placement.NormalPosition = new Native.Rect { Left = left, Top = top, Right = left + target.Width, Bottom = top + target.Height };
            if (!Native.SetWindowPlacement(hwnd, ref placement)) return false;
        }
        if (maximized) return Maximize(hwnd, info, Dpi(monitor));
        if (!Move(hwnd, target.X, target.Y, target.Width, target.Height, 0)) return false;
        if (Native.GetWindowRect(hwnd, out var now) && Of(now) != target) Move(hwnd, target.X, target.Y, target.Width, target.Height, 0);
        return true;
    }

    static bool Maximize(nint hwnd, Native.MonitorInfo info, int dpi)
    {
        var style = (long)Native.GetWindowLongPtr(hwnd, StyleIndex);
        if ((style & MaximizeBox) == 0) return false;
        var frame = (style & ThickFrame) == 0 ? 0 : Native.GetSystemMetricsForDpi(FrameMetric, (uint)dpi) + Native.GetSystemMetricsForDpi(PaddedBorderMetric, (uint)dpi);
        if (Native.SetWindowLongPtr(hwnd, StyleIndex, (nint)(style | Maximized)) == 0) return false;
        var work = info.Work;
        if (Move(hwnd, work.Left - frame, work.Top - frame, work.Width + 2 * frame, work.Height + 2 * frame, FrameChanged)) return true;
        Native.SetWindowLongPtr(hwnd, StyleIndex, (nint)style);
        return false;
    }

    static bool Move(nint hwnd, int x, int y, int width, int height, uint extra) =>
        Native.SetWindowPos(hwnd, 0, x, y, width, height, NoZOrder | Native.SWP_NOACTIVATE | extra);

    static Native.WindowPlacement Placement() => new() { Length = Marshal.SizeOf<Native.WindowPlacement>() };

    static Native.MonitorInfo? MonitorOf(nint monitor)
    {
        var info = new Native.MonitorInfo { Size = Marshal.SizeOf<Native.MonitorInfo>() };
        return Native.GetMonitorInfo(monitor, ref info) ? info : null;
    }

    static int Dpi(nint monitor) => Native.GetDpiForMonitor(monitor, 0, out var x, out _) == 0 ? (int)x : 96;

    static MonitorSpot Spot(Forms.Screen screen)
    {
        var b = screen.Bounds;
        var center = new Native.Point { X = b.Left + b.Width / 2, Y = b.Top + b.Height / 2 };
        return new(Of(b), Dpi(Native.MonitorFromPoint(center, 2)));
    }

    static bool IsFullscreen(nint hwnd, Native.Rect r, Native.Rect m) =>
        !Native.IsZoomed(hwnd) && r.Left <= m.Left && r.Top <= m.Top && r.Right >= m.Right && r.Bottom >= m.Bottom;

    static Box Of(Native.Rect r) => new(r.Left, r.Top, r.Width, r.Height);

    static Box Of(System.Drawing.Rectangle r) => new(r.X, r.Y, r.Width, r.Height);

    static System.Drawing.Rectangle Rectangle(Box b) => new(b.X, b.Y, b.Width, b.Height);
}
