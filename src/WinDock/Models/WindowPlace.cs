namespace WinDock.Models;

public sealed record Box(int X, int Y, int Width, int Height);

public sealed record MonitorSpot(Box Bounds, int Dpi);

public sealed class WindowPlace
{
    public string Pin { get; set; } = "";
    public Box Window { get; set; } = new(0, 0, 0, 0);
    public bool Maximized { get; set; }
    public Box Monitor { get; set; } = new(0, 0, 0, 0);
    public int Dpi { get; set; }
}
