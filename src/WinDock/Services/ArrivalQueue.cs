using WinDock.Models;

namespace WinDock.Services;

public sealed class ArrivalQueue
{
    sealed record Waiting(PinItem Pin, List<WindowPlace> Places, DateTime Until)
    {
        public nint[] Taken { get; } = new nint[Places.Count];
    }

    readonly Dictionary<string, Waiting> waiting = [];

    public bool Empty => waiting.Count == 0;

    public void Expect(PinItem pin, IEnumerable<WindowPlace> places, DateTime until)
    {
        var saved = places.Where(p => p.Pin == pin.Identity).ToList();
        if (saved.Count > 0) waiting[pin.Identity] = new(pin, saved, until);
    }

    public IReadOnlyList<(PinItem Pin, WindowPlace Place, AppWindow Window)> Arrived(IEnumerable<PinItem> pins, IReadOnlyList<AppWindow> windows, DateTime now)
    {
        var arrived = new List<(PinItem, WindowPlace, AppWindow)>();
        var owned = WindowPlaces.Assign(pins, windows);
        foreach (var (key, entry) in waiting.ToList())
        {
            if (now > entry.Until)
            {
                waiting.Remove(key);
                continue;
            }
            foreach (var window in owned[key].Where(w => !w.Minimized))
            {
                if (entry.Taken.Contains(window.Handle)) continue;
                var free = Array.FindIndex(entry.Taken, taken => taken == 0 || windows.All(w => w.Handle != taken));
                if (free < 0) break;
                entry.Taken[free] = window.Handle;
                arrived.Add((entry.Pin, entry.Places[free], window));
            }
        }
        return arrived;
    }

    public void Clear() => waiting.Clear();
}
