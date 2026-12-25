using WinDock.Models;

namespace WinDock.Services;

public static class PinGroups
{
    public const int Max = 12;

    public static bool Plain(PinItem item) => !item.Separator && item.Group is null;

    public static List<PinItem> Flatten(IEnumerable<PinItem> items) =>
        items.SelectMany(i => i.Group is { } members ? members : [i]).ToList();

    public static bool CanJoin(IReadOnlyList<PinItem> items, int at) =>
        at >= 0 && at + 1 < items.Count && Fits(items[at + 1])
        && (items[at].Group is { } members ? members.Count < Max : Fits(items[at]));

    static bool Fits(PinItem item) => Plain(item) && !item.IsFolder;

    public static List<PinItem> Join(IReadOnlyList<PinItem> items, int at)
    {
        var top = items.ToList();
        var next = items[at + 1];
        var group = items[at];
        if (group.Group is null) top[at] = group = new PinItem { Name = Loc.T("groupName"), Group = [items[at]] };
        group.Group = [.. group.Group!, next];
        top.RemoveAt(at + 1);
        return top;
    }

    public static List<PinItem>? Leave(IReadOnlyList<PinItem> items, PinItem group, PinItem member)
    {
        var at = items.ToList().IndexOf(group);
        if (at < 0 || group.Group is not { } members || !members.Contains(member)) return null;
        var rest = members.Where(m => !ReferenceEquals(m, member)).ToList();
        var top = items.ToList();
        if (rest.Count == 1) top[at] = rest[0];
        else group.Group = rest;
        top.Insert(at + 1, member);
        return top;
    }

    public static List<PinItem>? Ungroup(IReadOnlyList<PinItem> items, PinItem group)
    {
        var top = items.ToList();
        var at = top.IndexOf(group);
        if (at < 0 || group.Group is not { } members) return null;
        top.RemoveAt(at);
        top.InsertRange(at, members);
        return top;
    }

    public static List<PinItem> Clean(IEnumerable<PinItem> items)
    {
        var top = new List<PinItem>();
        foreach (var item in items)
        {
            if (item.Separator) item.Group = null;
            if (item.Group is not { } members)
            {
                top.Add(item);
                continue;
            }
            var kept = members.OfType<PinItem>().Where(Plain).Take(Max).ToList();
            if (kept.Count == 0) continue;
            if (kept.Count == 1) top.Add(kept[0]);
            else
            {
                item.Group = kept;
                top.Add(item);
            }
        }
        return top;
    }

    public static Action Snapshot(IReadOnlyList<PinItem> items, Action<List<PinItem>> replace)
    {
        var top = items.ToList();
        var groups = items.Where(p => p.Group is not null).Select(p => (Pin: p, Members: p.Group!)).ToList();
        var known = top.Concat(groups.SelectMany(g => g.Members)).ToHashSet(ReferenceEqualityComparer.Instance);
        return () =>
        {
            var added = items
                .SelectMany(p => p.Group is { } now && (known.Contains(p) || now.Any(known.Contains)) ? now : [p])
                .Where(p => !known.Contains(p))
                .ToList();
            foreach (var (pin, members) in groups) pin.Group = members;
            replace([.. top, .. added]);
        };
    }
}
