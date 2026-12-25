using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

public class LauncherTests
{
    static readonly string Explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

    [Theory]
    [InlineData("steam://rungameid/1243130", true)]
    [InlineData("com.epicgames.launcher://apps/fn%3Aabc%3AFortnite?action=launch&silent=true", true)]
    [InlineData(@"shell:AppsFolder\5319275A.WhatsAppDesktop_cv1g1gvanyjgm!App", false)]
    public void Only_protocol_links_use_the_protocol_handler(string args, bool expected)
    {
        var item = new PinItem { Name = "x", Target = Explorer, Args = args, AppId = "WinDock.Test" };

        Assert.Equal(expected, item.IsUriLauncher);
    }

    [Fact]
    public void A_pinned_game_shortcut_opens_the_link_through_the_protocol_handler_not_explorer()
    {
        const string uri = "com.epicgames.launcher://apps/fn%3Aabc%3AFortnite?action=launch&silent=true";
        var preset = new Preset { Items = [new PinItem { Name = "Fortnite", Target = Explorer, Args = uri, AppId = "WinDock.Epic.Fortnite" }] };

        var snapshot = PinBuilder.Build(preset, new Snapshot());
        var path = Path.Combine(Path.GetTempPath(), $"windock-test-{Guid.NewGuid():N}.lnk");
        File.WriteAllBytes(path, Convert.FromBase64String(snapshot.Links["Fortnite.lnk"]));
        try
        {
            var shortcut = (dynamic)Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            var link = shortcut.CreateShortcut(path);

            Assert.EndsWith("rundll32.exe", (string)link.TargetPath, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("url.dll,FileProtocolHandler " + uri, (string)link.Arguments);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void An_exe_runs_elevated_with_the_same_arguments_and_folder()
    {
        var info = Launcher.ElevatedStart((Explorer, "/root,C:\\"), null);

        Assert.NotNull(info);
        Assert.Equal("runas", info.Verb);
        Assert.True(info.UseShellExecute);
        Assert.Equal(Explorer, info.FileName);
        Assert.Equal("/root,C:\\", info.Arguments);
        Assert.Equal(Path.GetDirectoryName(Explorer), info.WorkingDirectory);
    }

    [Theory]
    [InlineData("--teste")]
    [InlineData("--processStart app.exe")]
    public void Shortcuts_to_an_exe_run_elevated_through_the_shortcut_so_its_start_folder_and_arguments_apply(string args)
    {
        var dir = Scratch();
        try
        {
            var path = Link(dir, Explorer, args, startIn: dir);
            var pin = new PinItem { Name = "x", Target = path };
            var info = new AppTile("k", "x", null, pin, AppMatch.Empty()).ElevatedStart();

            Assert.NotNull(info);
            Assert.Equal("runas", info.Verb);
            Assert.Equal(path, info.FileName);
            Assert.Equal("", info.Arguments);
            Assert.Equal(dir, info.WorkingDirectory);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Folders_sites_store_apps_and_unknown_items_do_not_run_elevated()
    {
        var dir = Scratch();
        try
        {
            var folder = new AppTile("f", "f", null, new PinItem { Name = "f", Target = dir }, AppMatch.Empty());
            var site = new AppTile("s", "s", null, new PinItem { Name = "s", Target = Link(dir, Explorer, "--app-id=abc") }, AppMatch.Empty());
            var store = new AppTile("w", "w", null, new PinItem { Name = "w", Target = Explorer, AppId = "Microsoft.Calc_8wekyb3d8bbwe!App" }, AppMatch.Empty());
            var storeLink = new AppTile("l", "l", null, new PinItem { Name = "l", Target = Link(dir, Explorer, @"shell:AppsFolder\Microsoft.Calc_8wekyb3d8bbwe!App") }, AppMatch.Empty());
            var game = new AppTile("g", "g", null, new PinItem { Name = "g", Target = Explorer, Args = "steam://rungameid/1", AppId = "WinDock.Steam.1" }, AppMatch.Empty());
            var unknown = new AppTile("u", "u", null, new PinItem { Name = "u" }, AppMatch.Empty());

            Assert.Null(folder.ElevatedStart());
            Assert.Null(site.ElevatedStart());
            Assert.Null(store.ElevatedStart());
            Assert.Null(storeLink.ElevatedStart());
            Assert.Null(game.ElevatedStart());
            Assert.Null(unknown.ElevatedStart());
        }
        finally { Directory.Delete(dir, true); }
    }

    static string Scratch()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"windock-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    static string Link(string dir, string target, string args, string startIn = "")
    {
        var path = Path.Combine(dir, $"{Guid.NewGuid():N}.lnk");
        var shortcut = (dynamic)Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        var link = shortcut.CreateShortcut(path);
        link.TargetPath = target;
        link.Arguments = args;
        link.WorkingDirectory = startIn;
        link.Save();
        return path;
    }

    [Fact]
    public void Store_apps_keep_launching_through_the_shell_namespace()
    {
        const string args = @"shell:AppsFolder\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App";
        var preset = new Preset { Items = [new PinItem { Name = "Calc", Target = Explorer, Args = args, AppId = "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App" }] };

        var snapshot = PinBuilder.Build(preset, new Snapshot());
        var path = Path.Combine(Path.GetTempPath(), $"windock-test-{Guid.NewGuid():N}.lnk");
        File.WriteAllBytes(path, Convert.FromBase64String(snapshot.Links["Calc.lnk"]));
        try
        {
            var shortcut = (dynamic)Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            var link = shortcut.CreateShortcut(path);

            Assert.EndsWith("explorer.exe", (string)link.TargetPath, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(args, (string)link.Arguments);
        }
        finally { File.Delete(path); }
    }
}
