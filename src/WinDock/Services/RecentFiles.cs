using System.Runtime.InteropServices;
using System.Text;

namespace WinDock.Services;

public static class RecentFiles
{
    const int Scanned = 60;
    const int Shown = 8;
    const uint AssocExecutable = 2;

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    static extern int AssocQueryStringW(uint flags, uint str, string assoc, string? extra, StringBuilder output, ref uint length);

    public static List<string> ForApp(string exe)
    {
        var folder = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
        if (!Directory.Exists(folder)) return [];
        var links = new DirectoryInfo(folder).EnumerateFiles("*.lnk").OrderByDescending(f => f.LastWriteTimeUtc).Select(f => f.FullName);
        return Pick(exe, links, ShellLinks.ReadTarget, DefaultProgram, File.Exists);
    }

    public static List<string> Pick(string exe, IEnumerable<string> links, Func<string, string?> target, Func<string, string?> program, Func<string, bool> isFile)
    {
        var programs = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var files = new List<string>();
        foreach (var link in links.Take(Scanned))
        {
            if (files.Count == Shown) break;
            var file = target(link);
            if (file is null || file.StartsWith(@"\\", StringComparison.Ordinal) || !isFile(file) || !seen.Add(file)) continue;
            var extension = Path.GetExtension(file);
            if (!programs.TryGetValue(extension, out var owner)) programs[extension] = owner = program(extension);
            if (string.Equals(owner, exe, StringComparison.OrdinalIgnoreCase)) files.Add(file);
        }
        return files;
    }

    static string? DefaultProgram(string extension)
    {
        var output = new StringBuilder(1024);
        uint length = 1024;
        return AssocQueryStringW(0, AssocExecutable, extension, null, output, ref length) == 0 ? output.ToString() : null;
    }
}
