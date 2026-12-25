using WinDock.Models;
using WinDock.Services;

namespace WinDock.Tests;

public class SharedLauncherPinTests
{
    static readonly string Exe = Path.Combine(Environment.SystemDirectory, "notepad.exe");

    static void With(Action<Func<string, byte[], PinItem>> run)
    {
        var dir = Directory.CreateTempSubdirectory("windock-pins").FullName;
        try
        {
            run((name, link) =>
            {
                var path = Path.Combine(dir, name + ".lnk");
                File.WriteAllBytes(path, link);
                return new PinItem { Name = name, Target = path };
            });
        }
        finally { Directory.Delete(dir, true); }
    }

    static byte[] App(string id) => ShellLinks.CreateLauncher(Exe, $"--profile-directory=Default --app-id={id}", null, $"Chrome._crx_{id}");

    [Fact]
    public void Two_apps_that_share_a_launcher_are_both_added() => With(pin =>
    {
        var seen = new HashSet<string>();
        Assert.True(PinBuilder.TryAdd(seen, pin("Mail", App("aaa"))));
        Assert.True(PinBuilder.TryAdd(seen, pin("Notes", App("bbb"))));
        Assert.False(PinBuilder.TryAdd(seen, pin("Mail copy", App("aaa"))));
    });

    [Fact]
    public void An_app_does_not_block_the_program_that_opens_it() => With(pin =>
    {
        var seen = new HashSet<string>();
        Assert.True(PinBuilder.TryAdd(seen, pin("Mail", App("aaa"))));
        Assert.True(PinBuilder.TryAdd(seen, new PinItem { Name = "Browser", Target = Exe }));
    });

    [Fact]
    public void A_plain_shortcut_still_repeats_its_program() => With(pin =>
    {
        var seen = new HashSet<string>();
        Assert.True(PinBuilder.TryAdd(seen, new PinItem { Name = "Notepad", Target = Exe }));
        Assert.False(PinBuilder.TryAdd(seen, pin("Notepad", ShellLinks.CreateForExe(Exe))));
    });
}
