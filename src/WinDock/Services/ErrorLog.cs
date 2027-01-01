using WinDock.Models;

namespace WinDock.Services;

public static class ErrorLog
{
    const long Limit = 1024 * 1024;
    static readonly object gate = new();

    public static string FilePath => Path.Combine(Settings.Dir, "error.log");

    public static bool Exists => File.Exists(FilePath);

    public static string Notice => Loc.F("crashNotice", Loc.T("reportProblem"));

    public static void Write(Exception error) => Write(error, FilePath, Limit);

    public static void Write(Exception error, string path, long limit)
    {
        try
        {
            lock (gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                if (File.Exists(path) && new FileInfo(path).Length >= limit)
                    File.Move(path, Path.ChangeExtension(path, null) + ".old.log", true);
                File.AppendAllText(path, $"{DateTime.Now:O}  {error}{Environment.NewLine}{Environment.NewLine}");
            }
        }
        catch (Exception log) when (log is IOException or UnauthorizedAccessException) { }
    }
}
