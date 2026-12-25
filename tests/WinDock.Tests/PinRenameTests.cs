using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

public class PinRenameTests
{
    const string Png1x1 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=";

    static PinItem Launcher(string name = "Calc") => new() { Name = name, Target = "C:\\calc.exe", Args = "--x", AppId = "Calc.App" };

    static PinViewModel Pin(PinItem item, List<PinViewModel> saves) => new(item, _ => { }, (_, _) => { }, saves.Add);

    static void InScratch(Action<string> test)
    {
        var dir = Path.Combine(Path.GetTempPath(), "windock-pin-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try { test(dir); }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Rename_trims_and_saves()
    {
        var saves = new List<PinViewModel>();
        var pin = Pin(Launcher(), saves);
        pin.BeginRename();
        pin.Rename("  Planilha  ");
        Assert.Equal("Planilha", pin.Name);
        Assert.Equal("P", pin.Initial);
        Assert.False(pin.Editing);
        Assert.Single(saves);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_rename_keeps_the_old_name(string text)
    {
        var saves = new List<PinViewModel>();
        var pin = Pin(Launcher("Calc"), saves);
        pin.BeginRename();
        pin.Rename(text);
        Assert.Equal("Calc", pin.Name);
        Assert.False(pin.Editing);
        Assert.Empty(saves);
    }

    [Fact]
    public void Long_rename_is_cut_to_sixty_letters()
    {
        var pin = Pin(Launcher(), []);
        pin.Rename(new string('x', 80));
        Assert.Equal(PinViewModel.MaxNameLength, pin.Name.Length);
    }

    [Fact]
    public void Cancel_rename_leaves_the_name_alone()
    {
        var pin = Pin(Launcher("Calc"), []);
        pin.BeginRename();
        pin.CancelRename();
        Assert.False(pin.Editing);
        Assert.Equal("Calc", pin.Name);
    }

    [Fact]
    public void Rename_and_icon_change_keep_the_identity()
    {
        InScratch(dir =>
        {
            var item = Launcher();
            var before = new HashSet<string>();
            PinBuilder.TryAdd(before, item);

            var pin = Pin(item, []);
            pin.Rename("Outro nome");
            var icon = Path.Combine(dir, "icon.png");
            File.WriteAllBytes(icon, Convert.FromBase64String(Png1x1));
            Assert.True(pin.TrySetIcon(icon));

            var after = new HashSet<string>();
            Assert.True(PinBuilder.TryAdd(after, item));
            Assert.Equal(before, after);
        });
    }

    [Fact]
    public void Custom_icon_is_copied_into_the_data_folder()
    {
        InScratch(dir =>
        {
            var source = Path.Combine(dir, "icon.png");
            File.WriteAllBytes(source, Convert.FromBase64String(Png1x1));
            var saves = new List<PinViewModel>();
            var pin = Pin(Launcher(), saves);

            Assert.True(pin.TrySetIcon(source));
            File.Delete(source);

            Assert.StartsWith(IconFiles.Dir, pin.Model.CustomIcon);
            Assert.True(File.Exists(pin.Model.CustomIcon));
            Assert.True(pin.CanRestoreIcon);
            Assert.Single(saves);
        });
    }

    [Fact]
    public void Unreadable_image_changes_nothing()
    {
        InScratch(dir =>
        {
            var source = Path.Combine(dir, "broken.png");
            File.WriteAllText(source, "isto não é uma imagem");
            var copies = Directory.Exists(IconFiles.Dir) ? Directory.GetFiles(IconFiles.Dir).Length : 0;
            var saves = new List<PinViewModel>();
            var pin = Pin(Launcher(), saves);

            Assert.False(pin.TrySetIcon(source));
            Assert.Null(pin.Model.CustomIcon);
            Assert.Empty(saves);
            Assert.Equal(copies, Directory.Exists(IconFiles.Dir) ? Directory.GetFiles(IconFiles.Dir).Length : 0);
        });
    }

    [Theory]
    [InlineData("")]
    [InlineData("isto não é o cabeçalho de um PNG")]
    public void Corrupted_png_with_a_valid_signature_is_refused(string body)
    {
        InScratch(dir =>
        {
            var source = Path.Combine(dir, "corrupted.png");
            File.WriteAllBytes(source, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. System.Text.Encoding.UTF8.GetBytes(body)]);
            var pin = Pin(Launcher(), []);

            Assert.False(pin.TrySetIcon(source));
            Assert.Null(pin.Model.CustomIcon);
        });
    }

    [Fact]
    public void Restore_icon_clears_the_custom_one()
    {
        InScratch(dir =>
        {
            var source = Path.Combine(dir, "icon.png");
            File.WriteAllBytes(source, Convert.FromBase64String(Png1x1));
            var saves = new List<PinViewModel>();
            var item = Launcher();
            item.Icon = "C:\\jogo.ico";
            var pin = Pin(item, saves);
            Assert.False(pin.CanRestoreIcon);
            pin.TrySetIcon(source);

            pin.RestoreIcon();

            Assert.Null(pin.Model.CustomIcon);
            Assert.Equal("C:\\jogo.ico", item.Icon);
            Assert.False(pin.CanRestoreIcon);
            Assert.Equal(2, saves.Count);
        });
    }

    [Fact]
    public void Separator_cannot_be_renamed_or_reiconed()
    {
        var pin = Pin(new PinItem { Separator = true }, []);
        Assert.False(pin.CanEdit);
        Assert.False(pin.CanRestoreIcon);
    }

    [Fact]
    public void Export_leaves_out_the_data_folder_icon_but_keeps_the_name()
    {
        Directory.CreateDirectory(IconFiles.Dir);
        var stored = Path.Combine(IconFiles.Dir, "custom-teste.png");
        File.WriteAllBytes(stored, Convert.FromBase64String(Png1x1));
        var preset = new Preset
        {
            Name = "Trabalho",
            Items = [new PinItem { Name = "Planilha", Target = "C:\\planilha.exe", CustomIcon = stored }]
        };

        var json = PresetShare.Export(preset);

        Assert.Contains("Planilha", json);
        Assert.DoesNotContain("custom-teste", json);
        Assert.DoesNotContain(IconFiles.Dir.Replace("\\", "\\\\"), json);
    }
}
