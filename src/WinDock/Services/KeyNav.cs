using System.Text;

namespace WinDock.Services;

public static class KeyNav
{
    public static int Step(IReadOnlyList<string?> items, int current, int step)
    {
        var n = items.Count;
        var at = current >= 0 ? current : step > 0 ? -1 : n;
        for (var k = 1; k <= n; k++)
        {
            var i = ((at + step * k) % n + n) % n;
            if (items[i] is not null) return i;
        }
        return -1;
    }

    public static int Letter(IReadOnlyList<string?> items, int current, char letter)
    {
        var n = items.Count;
        var target = Fold(letter);
        for (var k = 1; k <= n; k++)
        {
            var i = ((current < 0 ? -1 : current) + k) % n;
            if (items[i] is { Length: > 0 } name && Fold(name[0]) == target) return i;
        }
        return -1;
    }

    public static nint NextWindow(IEnumerable<nint> windows, nint current)
    {
        var order = windows.Order().ToList();
        var at = order.IndexOf(current);
        return at < 0 ? 0 : order[(at + 1) % order.Count];
    }

    static char Fold(char c) => char.IsSurrogate(c) ? c : char.ToLowerInvariant(c.ToString().Normalize(NormalizationForm.FormD)[0]);
}
