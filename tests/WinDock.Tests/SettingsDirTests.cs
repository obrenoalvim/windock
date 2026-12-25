using WinDock.Models;
using WinDock.Services;

namespace WinDock.Tests;

public class SettingsDirTests
{
    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void Empty_home_falls_back_to_appdata(string? home)
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        Assert.Equal(Path.Combine(appData, "WinDock"), Settings.ResolveDir(home));
    }

    [Fact]
    public void Home_path_is_used_as_given()
    {
        var home = Path.Combine(Path.GetTempPath(), "windock-home");
        Assert.Equal(Path.GetFullPath(home), Settings.ResolveDir(home));
    }

    [Fact]
    public void Library_dir_lives_inside_the_temporary_test_home()
    {
        Assert.StartsWith(Path.GetFullPath(Path.GetTempPath()), Settings.Dir);
        Assert.StartsWith(Settings.Dir, PinBuilder.LibraryDir);
    }
}
