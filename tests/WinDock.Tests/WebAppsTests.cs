using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

public class WebAppsTests
{
    static readonly string Browser = Path.Combine(Environment.SystemDirectory, "notepad.exe");

    static void With(Action<string> run)
    {
        var dir = Directory.CreateTempSubdirectory("windock-webapps").FullName;
        try { run(dir); }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData(@"""C:\Apps\My App\app.exe"" --app-id=abc", @"C:\Apps\My App\app.exe", "--app-id=abc")]
    [InlineData(@"""C:\Apps\app.exe""", @"C:\Apps\app.exe", null)]
    [InlineData(@"C:\Program Files\App\app.exe --app-id=abc", @"C:\Program Files\App\app.exe", "--app-id=abc")]
    [InlineData(@"C:\Apps\app.exe", @"C:\Apps\app.exe", null)]
    public void Command_splits_into_executable_and_arguments(string command, string exe, string? args)
    {
        Assert.Equal((exe, args), WebApps.ParseCommand(command));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(@"""C:\Apps\app.exe")]
    [InlineData("--app-id=abc")]
    public void Command_without_executable_is_rejected(string command)
    {
        Assert.Null(WebApps.ParseCommand(command));
    }

    [Fact]
    public void Command_pointing_to_another_program_is_refused() => With(folder =>
    {
        var other = Path.Combine(Path.GetDirectoryName(Environment.SystemDirectory)!, "explorer.exe");
        var relaunch = new ShellLinks.Relaunch("Chrome._crx_abc", $"\"{other}\" --app-id=abc", null, "Mail");

        Assert.Null(WebApps.Pin(Browser, relaunch, "Mail", folder));
        Assert.Empty(Directory.GetFiles(folder));
    });

    [Fact]
    public void Ordinary_browser_window_is_not_a_web_app() => With(folder =>
    {
        var relaunch = new ShellLinks.Relaunch("Chrome", $"\"{Browser}\" --profile-directory=Default", null, "Chrome");

        Assert.Null(WebApps.Pin(Browser, relaunch, "Chrome", folder));
    });

    [Fact]
    public void Pinned_web_app_is_a_shortcut_with_its_app_id_and_arguments() => With(folder =>
    {
        var relaunch = new ShellLinks.Relaunch("Chrome._crx_abc", $"\"{Browser}\" --profile-directory=Default --app-id=abc", null, "Mail");

        var item = WebApps.Pin(Browser, relaunch, "Mail", folder)!;

        Assert.Equal(Path.Combine(folder, "Chrome._crx_abc.lnk"), item.Target);
        Assert.Equal("Chrome._crx_abc", item.AppId);
        Assert.Equal("Mail", item.Name);
        Assert.Equal("Chrome._crx_abc", ShellLinks.ReadAppId(item.Target));
        Assert.Equal(Browser, ShellLinks.ReadTarget(item.Target), ignoreCase: true);
        Assert.Equal("--profile-directory=Default --app-id=abc", ShellLinks.ReadArguments(item.Target));
    });

    [Fact]
    public void Resource_name_falls_back_to_the_block_name() => With(folder =>
    {
        var relaunch = new ShellLinks.Relaunch("Chrome._crx_abc", $"\"{Browser}\" --app-id=abc", null, "@app.dll,-100");

        Assert.Equal("Mail", WebApps.Pin(Browser, relaunch, "Mail", folder)!.Name);
    });

    [Fact]
    public void Pinning_the_same_web_app_again_reuses_the_file() => With(folder =>
    {
        var relaunch = new ShellLinks.Relaunch("Chrome._crx_abc", $"\"{Browser}\" --app-id=abc", null, "Mail");

        WebApps.Pin(Browser, relaunch, "Mail", folder);
        WebApps.Pin(Browser, relaunch, "Mail", folder);

        Assert.Single(Directory.GetFiles(folder));
    });

    [Fact]
    public void Two_web_apps_of_the_same_browser_get_their_own_shortcuts() => With(folder =>
    {
        var mail = WebApps.Pin(Browser, new ShellLinks.Relaunch("Chrome._crx_aaa", $"\"{Browser}\" --app-id=aaa", null, "Mail"), "Mail", folder)!;
        var notes = WebApps.Pin(Browser, new ShellLinks.Relaunch("Chrome._crx_bbb", $"\"{Browser}\" --app-id=bbb", null, "Notes"), "Notes", folder)!;

        Assert.NotEqual(mail.Target, notes.Target);
        Assert.NotEqual(mail.AppId, notes.AppId);
        Assert.Equal(2, Directory.GetFiles(folder).Length);
    });
}
