using System.Runtime.CompilerServices;

namespace WinDock.Tests;

static class TestHome
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        var dir = Path.Combine(Path.GetTempPath(), "windock-tests-" + Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("WINDOCK_HOME", dir);
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { Directory.Delete(dir, true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        };
    }
}
