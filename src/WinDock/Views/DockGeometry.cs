using System.Windows;
using WinDock.Models;
using Rectangle = System.Drawing.Rectangle;

namespace WinDock.Views;

public enum DockEdge { Bottom, Top, Left, Right }

public static class DockGeometry
{
    const int SharedZone = 12;

    public static DockEdge EdgeOf(string edge) => edge switch
    {
        DockSettings.EdgeTop => DockEdge.Top,
        DockSettings.EdgeLeft => DockEdge.Left,
        DockSettings.EdgeRight => DockEdge.Right,
        _ => DockEdge.Bottom
    };

    public static bool Vertical(DockEdge edge) => edge is DockEdge.Left or DockEdge.Right;

    public static int Inward(DockEdge edge) => edge is DockEdge.Top or DockEdge.Left ? 1 : -1;

    public static double Along(DockEdge edge, Point point) => Vertical(edge) ? point.Y : point.X;

    public static double Across(DockEdge edge, Point point) => Vertical(edge) ? point.X : point.Y;

    public static Rect Oriented(DockEdge edge, double along, double across, double length, double thickness) =>
        Vertical(edge) ? new Rect(across, along, thickness, length) : new Rect(along, across, length, thickness);

    public static int ScreenSide(DockEdge edge, Rectangle area) => edge switch
    {
        DockEdge.Top => area.Top,
        DockEdge.Left => area.Left,
        DockEdge.Right => area.Right,
        _ => area.Bottom
    };

    public static Rectangle Window(DockEdge edge, Rectangle screen, int side, double width, double height, double scale)
    {
        var w = (int)Math.Round(width * scale);
        var h = (int)Math.Round(height * scale);
        if (!Vertical(edge)) return new(screen.Left + (screen.Width - w) / 2, edge == DockEdge.Top ? side : side - h, w, h);
        w = Math.Min(w, screen.Width);
        h = Math.Min(h, screen.Height);
        return new(edge == DockEdge.Left ? side : side - w, screen.Top + (screen.Height - h) / 2, w, h);
    }

    public static int AppBarHeight(double barHeight, double gap, double scale) => (int)Math.Ceiling((barHeight + gap) * scale);

    public static Rectangle ProposedAppBar(DockEdge edge, Rectangle screen, int thickness) => edge switch
    {
        DockEdge.Top => new(screen.Left, screen.Top, screen.Width, thickness),
        DockEdge.Left => new(screen.Left, screen.Top, thickness, screen.Height),
        DockEdge.Right => new(screen.Right - thickness, screen.Top, thickness, screen.Height),
        _ => new(screen.Left, screen.Bottom - thickness, screen.Width, thickness)
    };

    public static Rectangle SettledAppBar(DockEdge edge, Rectangle queried, int thickness) => edge switch
    {
        DockEdge.Top => new(queried.Left, queried.Top, queried.Width, thickness),
        DockEdge.Left => new(queried.Left, queried.Top, thickness, queried.Height),
        DockEdge.Right => new(queried.Right - thickness, queried.Top, thickness, queried.Height),
        _ => new(queried.Left, queried.Bottom - thickness, queried.Width, thickness)
    };

    public static bool AppBarFits(DockEdge edge, Rectangle reserved, Rectangle screen, int thickness) => edge switch
    {
        DockEdge.Left => reserved.Width == thickness && reserved.Left == screen.Left,
        DockEdge.Right => reserved.Width == thickness && reserved.Right == screen.Right,
        _ => reserved.Height == thickness && reserved.Left == screen.Left && reserved.Right == screen.Right
    };

    public static bool Shared(DockEdge edge, Rectangle screen, IEnumerable<Rectangle> screens) =>
        Vertical(edge) && screens.Any(o => (edge == DockEdge.Left ? o.Right == screen.Left : o.Left == screen.Right)
            && o.Top < screen.Bottom && o.Bottom > screen.Top);

    public static bool AtEdge(DockEdge edge, Rectangle screen, int x, int y, bool shared = false)
    {
        var zone = shared ? SharedZone : 2;
        var inColumn = x >= screen.Left && x < screen.Right;
        var inRow = y >= screen.Top && y < screen.Bottom;
        return edge switch
        {
            DockEdge.Top => inColumn && y >= screen.Top && y < screen.Top + zone,
            DockEdge.Left => inRow && x >= screen.Left && x < screen.Left + zone,
            DockEdge.Right => inRow && x >= screen.Right - zone && x < screen.Right,
            _ => inColumn && y >= screen.Bottom - zone && y < screen.Bottom
        };
    }

    public static Vector Hidden(DockEdge edge, double thickness, double gap) => Outward(edge, thickness + gap + 16);

    public static Vector ShadowOffset(DockEdge edge, int k) => Outward(edge, k);

    static Vector Outward(DockEdge edge, double distance) =>
        Vertical(edge) ? new Vector(-Inward(edge) * distance, 0) : new Vector(0, -Inward(edge) * distance);

    public static Thickness Inset(DockEdge edge, double icon)
    {
        var side = Math.Round(icon * 0.26);
        var far = Math.Round(icon * 0.2);
        var near = Math.Round(icon * 0.27);
        return edge switch
        {
            DockEdge.Left => new(near, side, far, side),
            DockEdge.Right => new(far, side, near, side),
            DockEdge.Top => new(side, near, side, far),
            _ => new(side, far, side, near)
        };
    }

    public static Thickness Margin(DockEdge edge, double gap) => edge switch
    {
        DockEdge.Top => new(0, gap, 0, 0),
        DockEdge.Left => new(gap, 0, 0, 0),
        DockEdge.Right => new(0, 0, gap, 0),
        _ => new(0, 0, 0, gap)
    };

    public static double BarStart(DockEdge edge, double extent, double thickness) => Inward(edge) > 0 ? 0 : extent - thickness;

    public static double Anchor(DockEdge edge, double extent, Thickness inset) => edge switch
    {
        DockEdge.Top => inset.Top,
        DockEdge.Left => inset.Left,
        DockEdge.Right => extent - inset.Right,
        _ => extent - inset.Bottom
    };

    public static double Dot(DockEdge edge, double barStart, double thickness, Thickness inset) => edge switch
    {
        DockEdge.Top => barStart + inset.Top / 2,
        DockEdge.Left => barStart + inset.Left / 2,
        DockEdge.Right => barStart + thickness - inset.Right / 2,
        _ => barStart + thickness - inset.Bottom / 2
    };

    public static double InnerSide(DockEdge edge, Rect bar) => edge switch
    {
        DockEdge.Top => bar.Bottom,
        DockEdge.Left => bar.Right,
        DockEdge.Right => bar.Left,
        _ => bar.Top
    };

    public static Rect Catcher(DockEdge edge, Rect bar, Size panel, double reach) => edge switch
    {
        DockEdge.Top => new(bar.Left, bar.Bottom, bar.Width, Math.Max(0, panel.Height - bar.Bottom)),
        DockEdge.Left => new(bar.Right, bar.Top, Math.Clamp(panel.Width - bar.Right, 0, reach), bar.Height),
        DockEdge.Right => new(Math.Max(0, bar.Left - reach), bar.Top, Math.Clamp(bar.Left, 0, reach), bar.Height),
        _ => new(bar.Left, 0, bar.Width, Math.Max(0, bar.Top))
    };

    public static Point Origin(DockEdge edge) => edge switch
    {
        DockEdge.Top => new(0.5, 0),
        DockEdge.Left => new(0, 0.5),
        DockEdge.Right => new(1, 0.5),
        _ => new(0.5, 1)
    };

    public static Point Glow(DockEdge edge) => edge switch
    {
        DockEdge.Top => new(0.5, -0.25),
        DockEdge.Left => new(-0.25, 0.5),
        DockEdge.Right => new(1.25, 0.5),
        _ => new(0.5, 1.25)
    };

    public static Point Beside(DockEdge edge, Rect target, Size size, double gap) => edge switch
    {
        DockEdge.Top => new(target.Left + target.Width / 2 - size.Width / 2, target.Bottom + gap),
        DockEdge.Left => new(target.Right + gap, target.Top + target.Height / 2 - size.Height / 2),
        DockEdge.Right => new(target.Left - size.Width - gap, target.Top + target.Height / 2 - size.Height / 2),
        _ => new(target.Left + target.Width / 2 - size.Width / 2, target.Top - size.Height - gap)
    };

    public static Vector Drag(DockEdge edge, Vector moved) => edge switch
    {
        DockEdge.Top => new(moved.X, Math.Max(0, moved.Y)),
        DockEdge.Left => new(Math.Max(0, moved.X), moved.Y),
        DockEdge.Right => new(Math.Min(0, moved.X), moved.Y),
        _ => new(moved.X, Math.Min(0, moved.Y))
    };

    public static double PreviewEdge(DockEdge edge, double barEdge, double elementStart, double elementEnd) =>
        Inward(edge) > 0 ? Math.Max(barEdge, Math.Max(elementStart, elementEnd)) : Math.Min(barEdge, Math.Min(elementStart, elementEnd));

    public static (int X, int Y) Popup(DockEdge edge, double along, double barEdge, int width, int height, double gap, Rectangle screen)
    {
        var size = Vertical(edge) ? width : height;
        var (start, end) = Vertical(edge) ? (screen.Left, screen.Right) : (screen.Top, screen.Bottom);
        var across = Inward(edge) > 0 ? (int)Math.Min(end - size - 8, barEdge + gap) : (int)Math.Max(start + 8, barEdge - size - gap);
        var length = Vertical(edge) ? height : width;
        var (from, to) = Vertical(edge) ? (screen.Top, screen.Bottom) : (screen.Left, screen.Right);
        var at = (int)Math.Clamp(along - length / 2.0, from + 8, Math.Max(from + 8, to - length - 8));
        return Vertical(edge) ? (across, at) : (at, across);
    }
}
