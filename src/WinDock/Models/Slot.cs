using System.Text.Json.Serialization;

namespace WinDock.Models;

public sealed class Slot
{
    HashSet<DayOfWeek>? parsed;
    string days = "Mon-Sun";

    string start = "00:00";
    string end = "24:00";

    public string Days
    {
        get => days;
        set { days = value ?? ""; parsed = null; }
    }

    public string Start { get => start; set => start = value ?? ""; }
    public string End { get => end; set => end = value ?? ""; }

    [JsonIgnore]
    HashSet<DayOfWeek> ParsedDays => parsed ??= DaySet.Parse(Days);

    public bool Contains(DateTime t)
    {
        var minute = t.Hour * 60 + t.Minute;
        if (!TryMinutes(Start, out var start) || !TryMinutes(End, out var end)) return false;
        var today = ParsedDays.Contains(t.DayOfWeek);
        if (start < end) return today && minute >= start && minute < end;
        return minute >= start ? today : minute < end && ParsedDays.Contains((DayOfWeek)(((int)t.DayOfWeek + 6) % 7));
    }

    public static bool TryNormalize(string text, out string normalized)
    {
        normalized = "";
        var p = text.Trim().Split(':');
        if (p.Length != 2 || !int.TryParse(p[0], out var h) || !int.TryParse(p[1], out var m)) return false;
        if (m is < 0 or > 59 || h < 0 || h > 24 || (h == 24 && m != 0)) return false;
        normalized = $"{h:00}:{m:00}";
        return true;
    }

    static bool TryMinutes(string text, out int minutes)
    {
        minutes = 0;
        if (!TryNormalize(text, out var hhmm)) return false;
        minutes = int.Parse(hhmm[..2]) * 60 + int.Parse(hhmm[3..]);
        return true;
    }
}
