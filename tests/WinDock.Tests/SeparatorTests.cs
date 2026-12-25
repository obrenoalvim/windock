using System.Text.Json;
using System.Text.RegularExpressions;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class SeparatorTests
{
    static PinItem App(string name) => new() { Name = name, Target = @"%WINDIR%\notepad.exe" };
    static PinItem Sep() => new() { Separator = true };
    static PinItem Missing() => new() { Name = "Gone", Target = @"C:\nao-existe\gone.exe" };

    static List<PinItem> Shown(List<PinItem> items) => PinBuilder.Shown(items, i => i.Exists);

    static Preset Env(params PinItem[] items) => new() { Id = "env", Name = "Trabalho", Items = [.. items] };

    [Fact]
    public void Separator_round_trips_through_json_and_plain_pins_stay_unchanged()
    {
        var json = JsonSerializer.Serialize(Env(App("Notepad"), Sep(), App("Paint")), Json.Options);
        var back = JsonSerializer.Deserialize<Preset>(json, Json.Options)!;

        Assert.Equal([false, true, false], back.Items.Select(i => i.Separator));
        Assert.Single(Regex.Matches(json, "separator", RegexOptions.IgnoreCase));
    }

    [Fact]
    public void Old_file_without_separator_key_reads_as_plain_pins()
    {
        const string text = """{"Id":"x","Name":"Antigo","Items":[{"Name":"Notepad","Target":"C:\\notepad.exe"}]}""";
        var preset = JsonSerializer.Deserialize<Preset>(text, Json.Options)!;

        Assert.Single(preset.Items);
        Assert.False(preset.Items[0].Separator);
        Assert.Equal("Notepad", preset.Items[0].Name);
    }

    [Fact]
    public void Repeated_and_edge_separators_are_hidden_while_inner_ones_stay()
    {
        var a = App("A");
        var b = App("B");
        var c = App("C");

        Assert.Equal([a, b], Shown([a, Sep(), Sep(), b]));
        Assert.Equal([b], Shown([Sep(), b]));
        Assert.Equal([a], Shown([a, Sep()]));
        Assert.Empty(Shown([Sep(), Sep(), Sep()]));

        var separator = Sep();
        Assert.Equal([a, separator, b, c], Shown([a, separator, b, c]));
    }

    [Fact]
    public void Missing_programs_do_not_keep_an_edge_separator_alive()
    {
        var b = App("B");

        Assert.Equal([b], Shown([Missing(), Sep(), b]));
    }

    [Fact]
    public void Nth_app_skips_separators()
    {
        var first = new AppTile("a", "A", null, null, AppMatch.Empty());
        var second = new AppTile("b", "B", null, null, AppMatch.Empty());
        var tiles = new List<DockTile> { new SeparatorTile("s1"), first, new SeparatorTile("s2"), second };

        Assert.Same(first, DockViewModel.NthApp(tiles, 1));
        Assert.Same(second, DockViewModel.NthApp(tiles, 2));
        Assert.Null(DockViewModel.NthApp(tiles, 3));
    }

    [Fact]
    public void Program_count_ignores_separators()
    {
        var vm = new PresetViewModel(Env(App("A"), Sep(), App("B"), Sep()), 1, _ => { });

        Assert.Equal(Loc.F("countMany", 2), vm.Count);
        Assert.True(vm.HasItems);
        Assert.False(new PresetViewModel(Env(Sep()), 1, _ => { }).HasItems);
    }

    [Fact]
    public void Separator_never_matches_a_window()
    {
        var window = new AppWindow(1, "Notepad", @"C:\Apps\notepad.exe", null, false);

        Assert.False(AppMatch.For(Sep()).Matches(window));
    }

    [Fact]
    public void Export_and_import_keep_separators_in_place()
    {
        var text = PresetShare.Export(Env(App("A"), Sep(), App("B")));
        var back = PresetShare.Parse(text);

        Assert.Equal([false, true, false], back.Items.Select(i => i.Separator));
        Assert.Equal("B", back.Items[2].Name);
    }

    [Fact]
    public void Remove_duplicates_keeps_separators()
    {
        var vm = new PresetViewModel(Env(new PinItem { Name = "Notes" }, Sep(), new PinItem { Name = "Notes" }), 1, _ => { });

        vm.RemoveDuplicates();

        Assert.Equal([false, true], vm.Model.Items.Select(i => i.Separator));
    }

    [Fact]
    public void Only_a_pinned_separator_is_spoken()
    {
        Assert.Equal(Loc.T("separator"), new SeparatorTile("s", Sep()).Spoken);
        Assert.Equal("", new SeparatorTile("s").Spoken);
    }
}
