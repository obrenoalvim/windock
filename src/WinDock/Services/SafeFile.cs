using System.Globalization;
using System.Text;
using System.Text.Json;
using WinDock.Models;

namespace WinDock.Services;

public static class SafeFile
{
    const int KeepDays = 14;
    const string DayFormat = "yyyy-MM-dd";
    const string Undo = "before-restore";
    const string Undoing = "during-undo";

    static string Root => Path.Combine(Settings.Dir, "backups");

    public static void Write(string path, string text)
    {
        var full = Path.GetFullPath(path);
        var dir = Path.GetDirectoryName(full)!;
        Directory.CreateDirectory(dir);
        var temp = Path.Combine(dir, $"{Path.GetFileName(full)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(new UTF8Encoding(false).GetBytes(text));
                stream.Flush(true);
            }
            File.Move(temp, full, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    public static bool Backup(string path, DateTime day)
    {
        var copy = Path.Combine(Root, day.ToString(DayFormat, CultureInfo.InvariantCulture), Relative(path));
        try
        {
            if (!File.Exists(path) || !IsValid(File.ReadAllText(path))) return true;
            if (File.Exists(copy)) return true;
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(path, copy);
            foreach (var old in DayDirs().Skip(KeepDays)) Directory.Delete(old, true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            App.Log(e);
            return File.Exists(copy);
        }
    }

    public static string? Recover(string path)
    {
        var rel = Relative(path);
        foreach (var dir in DayDirs())
        {
            var copy = Path.Combine(dir, rel);
            if (!File.Exists(copy)) continue;
            string text;
            try { text = File.ReadAllText(copy); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
            if (IsValid(text)) return text;
        }
        return null;
    }

    public static string? Repair(string path)
    {
        var text = Recover(path);
        App.Log(new InvalidDataException(text is null
            ? $"{path} could not be read and has no valid backup; using defaults"
            : $"{path} could not be read; using backup"));
        try
        {
            File.Copy(path, path + ".bad", true);
            if (text is not null) Write(path, text);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            App.Log(e);
        }
        return text;
    }

    public static bool IsValid(string text)
    {
        try
        {
            using var _ = JsonDocument.Parse(text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            return true;
        }
        catch (JsonException) { return false; }
    }

    public static IReadOnlyList<RestorePoint> Days() =>
        DayDirs().Select(d => new RestorePoint(Path.GetFileName(d), Valid(d).Count(IsPreset))).ToList();

    public static bool CanUndo => Directory.Exists(Path.Combine(Root, Undo));

    public static bool Restore(string day, Action? beforeSwap = null)
    {
        if (!IsDay(day)) return false;
        var copies = Valid(Path.Combine(Root, day));
        if (!copies.Any(IsPreset)) return false;
        beforeSwap?.Invoke();
        Apply(copies, Undo);
        return true;
    }

    public static bool UndoRestore(Action? beforeSwap = null)
    {
        var from = Path.Combine(Root, Undo);
        var copies = Valid(from);
        if (copies.Count == 0) return false;
        beforeSwap?.Invoke();
        Apply(copies, Undoing);
        Directory.Delete(from, true);
        var spare = Path.Combine(Root, Undoing);
        if (Directory.Exists(spare)) Directory.Delete(spare, true);
        return true;
    }

    static bool IsPreset((string Name, string Text) copy) => Path.GetDirectoryName(copy.Name) == "presets";

    static void Apply(List<(string Name, string Text)> copies, string snapshot)
    {
        Capture(snapshot);
        var done = new List<string>();
        try
        {
            foreach (var (name, text) in copies)
            {
                var target = Path.Combine(Settings.Dir, name);
                Write(target, text);
                done.Add(target);
            }
        }
        catch
        {
            foreach (var target in done) Rollback(target, snapshot);
            throw;
        }
    }

    static void Capture(string snapshot)
    {
        var dir = Path.Combine(Root, snapshot);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        foreach (var file in Parts(Settings.Dir))
        {
            var copy = Path.Combine(dir, Relative(file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }

    static void Rollback(string target, string snapshot)
    {
        var saved = Path.Combine(Root, snapshot, Relative(target));
        if (File.Exists(saved)) File.Copy(saved, target, true);
        else File.Delete(target);
    }

    static List<(string Name, string Text)> Valid(string root)
    {
        var list = new List<(string Name, string Text)>();
        foreach (var file in Parts(root))
        {
            try
            {
                var text = File.ReadAllText(file);
                if (IsValid(text)) list.Add((Path.GetRelativePath(root, file), text));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { App.Log(e); }
        }
        return list;
    }

    static IEnumerable<string> Parts(string root) =>
        Files(root, "settings.json").Concat(Files(Path.Combine(root, "presets"), "*.json"));

    static IEnumerable<string> Files(string dir, string pattern) =>
        Directory.Exists(dir) ? Directory.GetFiles(dir, pattern) : [];

    static bool IsDay(string day) => DateTime.TryParseExact(day, DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    static string Relative(string path) => Path.GetRelativePath(Settings.Dir, Path.GetFullPath(path));

    static IEnumerable<string> DayDirs() =>
        !Directory.Exists(Root) ? [] : Directory.GetDirectories(Root)
            .Where(d => IsDay(Path.GetFileName(d)))
            .OrderByDescending(d => Path.GetFileName(d), StringComparer.Ordinal);
}

public sealed record RestorePoint(string Day, int Environments);
