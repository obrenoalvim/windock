using System.Text.Json;
using WinDock.Models;
using WinDock.Services;

namespace WinDock.Tests;

public sealed class EnvironmentLookTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "windock-look-" + Guid.NewGuid().ToString("N"));
    readonly List<string> calls = [];
    readonly List<AudioDevice> devices = [new("fone", "Fone", false), new("caixa", "Caixa", true)];
    readonly Dictionary<string, string> screens = new() { ["tela1"] = Mine, ["tela2"] = Other };
    bool wallpaperOk = true;
    const string Mine = @"C:\Fundos\meu.jpg", Other = @"C:\Fundos\outro.jpg";

    public EnvironmentLookTests() => Directory.CreateDirectory(dir);

    public void Dispose() => Directory.Delete(dir, true);

    DesktopHooks Hooks => new(
        () => new Dictionary<string, string>(screens),
        path =>
        {
            calls.Add("wallpaper:" + path);
            if (wallpaperOk) foreach (var monitor in screens.Keys.ToList()) screens[monitor] = path;
            return wallpaperOk;
        },
        original =>
        {
            calls.Add("restore:" + string.Join("|", original.Values));
            return wallpaperOk;
        },
        () => devices,
        id =>
        {
            calls.Add("output:" + id);
            return true;
        });

    string Image(string name = "jogo.png")
    {
        var path = Path.Combine(dir, name);
        File.WriteAllBytes(path, [1, 2, 3]);
        return path;
    }

    static Preset Env(string? wallpaper = null, string? outputId = null) => new()
    {
        Wallpaper = wallpaper,
        Output = outputId is null ? null : new SoundOutput { Id = outputId, Name = "Fone" }
    };

    [Fact]
    public void The_first_change_keeps_the_original_wallpaper()
    {
        var settings = new Settings();
        EnvironmentLook.Apply(Env(Image("a.jpg")), settings, Hooks);
        EnvironmentLook.Apply(Env(Image("b.png")), settings, Hooks);
        Assert.Equal(new[] { Mine, Other }, settings.OriginalWallpaper!.Values);
        Assert.Equal(2, calls.Count);
    }

    [Fact]
    public void Wallpaper_the_person_picks_later_becomes_the_original()
    {
        var settings = new Settings();
        EnvironmentLook.Apply(Env(Image("a.jpg")), settings, Hooks);
        screens["tela1"] = @"C:\Fundos\novo.jpg";
        EnvironmentLook.Apply(Env(Image("b.png")), settings, Hooks);
        Assert.Equal(new[] { @"C:\Fundos\novo.jpg", Other }, settings.OriginalWallpaper!.Values);
    }

    [Fact]
    public void Refused_change_keeps_no_original()
    {
        var settings = new Settings();
        wallpaperOk = false;
        Assert.Single(EnvironmentLook.Apply(Env(Image()), settings, Hooks));
        Assert.Null(settings.OriginalWallpaper);
        Assert.Null(settings.AppliedWallpaper);
    }

    [Fact]
    public void Same_wallpaper_does_not_call_windows()
    {
        var settings = new Settings();
        var path = screens["tela1"] = screens["tela2"] = Image();
        Assert.Empty(EnvironmentLook.Apply(Env(path), settings, Hooks));
        Assert.Empty(calls);
        Assert.Null(settings.OriginalWallpaper);
    }

    [Fact]
    public void Missing_image_changes_nothing_and_warns()
    {
        var settings = new Settings();
        var notes = EnvironmentLook.Apply(Env(Path.Combine(dir, "sumiu.jpg")), settings, Hooks);
        Assert.Single(notes);
        Assert.Empty(calls);
        Assert.Null(settings.OriginalWallpaper);
    }

    [Fact]
    public void Output_that_is_off_is_reported_and_not_changed()
    {
        var notes = EnvironmentLook.Apply(Env(outputId: "headset-desligado"), new Settings(), Hooks);
        Assert.Single(notes);
        Assert.Empty(calls);
    }

    [Fact]
    public void Output_already_default_does_not_call_windows()
    {
        Assert.Empty(EnvironmentLook.Apply(Env(outputId: "caixa"), new Settings(), Hooks));
        Assert.Empty(calls);
    }

    [Fact]
    public void Output_change_calls_windows_once()
    {
        Assert.Empty(EnvironmentLook.Apply(Env(outputId: "fone"), new Settings(), Hooks));
        Assert.Equal(new[] { "output:fone" }, calls);
    }

    [Fact]
    public void Restore_puts_the_original_back_and_clears_it()
    {
        var settings = new Settings { OriginalWallpaper = new() { ["tela1"] = Mine }, AppliedWallpaper = @"C:\a.png" };
        Assert.Single(EnvironmentLook.RestoreWallpaper(settings, Hooks));
        Assert.Equal(new[] { "restore:" + Mine }, calls);
        Assert.Null(settings.AppliedWallpaper);
        Assert.Null(settings.OriginalWallpaper);
    }

    [Fact]
    public void Restore_keeps_the_backup_when_windows_refuses()
    {
        var settings = new Settings { OriginalWallpaper = new() { ["tela1"] = Mine } };
        wallpaperOk = false;
        EnvironmentLook.RestoreWallpaper(settings, Hooks);
        Assert.Equal(Mine, settings.OriginalWallpaper?["tela1"]);
    }

    [Fact]
    public void Restore_without_backup_calls_nothing()
    {
        var settings = new Settings();
        Assert.Single(EnvironmentLook.RestoreWallpaper(settings, Hooks));
        Assert.Empty(calls);
    }

    [Theory]
    [InlineData(@"\\servidor\fundos\a.png")]
    [InlineData("https://exemplo.com/a.png")]
    [InlineData(@"C:\pasta")]
    [InlineData(@"C:\naoexiste\a.gif")]
    public void Only_existing_local_jpg_png_or_bmp_are_usable(string path) =>
        Assert.False(EnvironmentLook.UsableImage(path));

    [Fact]
    public void Look_is_left_out_of_saved_json_when_unused()
    {
        var text = JsonSerializer.Serialize(new Preset { Id = "trabalho", Name = "Trabalho" }, Json.Options);
        Assert.DoesNotContain("wallpaper", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("output", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Look_survives_a_save_and_load()
    {
        var text = JsonSerializer.Serialize(new Preset { Id = "jogos", Name = "Jogos", Wallpaper = @"C:\a.png", Output = new SoundOutput { Id = "fone", Name = "Fone" } }, Json.Options);
        var back = JsonSerializer.Deserialize<Preset>(text, Json.Options)!;
        Assert.Equal(@"C:\a.png", back.Wallpaper);
        Assert.Equal("fone", back.Output?.Id);
        Assert.Equal("Fone", back.Output?.Name);
    }

    [Fact]
    public void Old_preset_file_loads_without_look()
    {
        var old = JsonSerializer.Deserialize<Preset>("""{ "id": "trabalho", "name": "Trabalho" }""", Json.Options)!;
        Assert.Null(old.Wallpaper);
        Assert.Null(old.Output);
    }

    [Fact]
    public void Export_and_import_leave_the_look_out()
    {
        var text = PresetShare.Export(new Preset { Name = "Jogos", Wallpaper = @"C:\Users\pessoa\a.png", Output = new SoundOutput { Id = "fone", Name = "Fone" } });
        Assert.DoesNotContain("pessoa", text);
        Assert.DoesNotContain("fone", text);
        var back = PresetShare.Parse(text);
        Assert.Null(back.Wallpaper);
        Assert.Null(back.Output);
    }
}
