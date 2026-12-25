using WinDock.Models;
using WinDock.Services;

namespace WinDock.ViewModels;

public static class WebApps
{
    public static (string Exe, string? Args)? ParseCommand(string command)
    {
        var text = command.Trim();
        if (text.Length == 0) return null;
        if (text[0] == '"')
        {
            var close = text.IndexOf('"', 1);
            return close < 0 ? null : Split(text[1..close], text[(close + 1)..]);
        }
        var end = -1;
        for (var i = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); i >= 0; i = text.IndexOf(".exe", i + 1, StringComparison.OrdinalIgnoreCase))
            if (i + 4 == text.Length || char.IsWhiteSpace(text[i + 4])) end = i + 4;
        return end < 0 ? null : Split(text[..end], text[end..]);
    }

    public static PinItem? Pin(string browser, ShellLinks.Relaunch relaunch, string name, string folder)
    {
        if (ParseCommand(relaunch.Command) is not { } command || !Path.IsPathFullyQualified(command.Exe) || !File.Exists(command.Exe)) return null;
        if (command.Args?.Contains("--app-id=") != true && command.Args?.Contains("--app=") != true) return null;
        if (!AppMatch.SameProgramFolder(command.Exe, browser) && !SameFolder(command.Exe, browser)) return null;

        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, FileName(relaunch.AppId));
        File.WriteAllBytes(path, ShellLinks.CreateLauncher(command.Exe, command.Args ?? "", IconFile(relaunch.Icon), relaunch.AppId));
        return new PinItem
        {
            Name = relaunch.Name is { Length: > 0 } text && !text.StartsWith('@') ? text : name,
            Target = path,
            AppId = relaunch.AppId
        };
    }

    static (string Exe, string? Args)? Split(string exe, string rest) => (exe, rest.Trim() is { Length: > 0 } args ? args : null);

    static bool SameFolder(string a, string b) =>
        string.Equals(Path.GetDirectoryName(a), Path.GetDirectoryName(b), StringComparison.OrdinalIgnoreCase);

    static string FileName(string appId) =>
        string.Concat(appId.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)) + ".lnk";

    static string? IconFile(string? resource)
    {
        if (resource is null) return null;
        var comma = resource.LastIndexOf(',');
        if (comma < 0 || resource[(comma + 1)..].Trim() != "0") return null;
        var path = resource[..comma].Trim();
        return File.Exists(path) ? path : null;
    }
}
