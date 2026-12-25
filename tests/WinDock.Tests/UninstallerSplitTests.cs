using System.IO;
using WinDock.Services;

namespace WinDock.Tests;

public class UninstallerSplitTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), "WinDockSplit-" + Guid.NewGuid().ToString("N"));

    public UninstallerSplitTests() => Directory.CreateDirectory(Path.Combine(root, "My App"));

    public void Dispose() => Directory.Delete(root, true);

    [Fact]
    public void An_unquoted_uninstaller_with_spaces_and_no_exe_extension_keeps_its_whole_path()
    {
        var file = Path.Combine(root, "My App", "uninstall.bat");
        File.WriteAllText(file, "");
        Assert.Equal((file, "/S"), Uninstaller.Split(file + " /S"));
        Assert.Equal((file, ""), Uninstaller.Split(file));
    }
}
