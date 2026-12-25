using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class DockPinOrderTests
{
    static PinItem App(string dir, string name)
    {
        var path = Path.Combine(dir, name + ".exe");
        File.WriteAllText(path, "");
        return new PinItem { Name = name, Target = path };
    }

    static PinItem Sep() => new() { Separator = true };

    static string Label(PinItem item) => item.Separator ? "|" : item.Name;

    static void InScratch(Action<string> test)
    {
        var dir = Path.Combine(Path.GetTempPath(), "windock-order-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try { test(dir); }
        finally { Directory.Delete(dir, true); }
    }

    static MainViewModel Env(PinItem[] always, PinItem[] active)
    {
        var main = new MainViewModel(new PresetStore(), new TaskbarService(), new Settings());
        main.Always.AddItems(always);
        var preset = new Preset { Id = "work", Name = "Trabalho", Items = [.. active], Widgets = [] };
        main.Presets.Add(new PresetViewModel(preset, 1, _ => { }));
        main.Active = main.Presets[0];
        return main;
    }

    static AppTile Tile(DockViewModel dock, string name) => dock.Tiles.OfType<AppTile>().First(t => t.Name == name);

    [Fact]
    public void Drop_before_a_tile_of_the_always_group_puts_the_program_first_in_the_environment()
    {
        InScratch(dir =>
        {
            var x = App(dir, "X");
            var main = Env([x], [App(dir, "A"), new PinItem { Name = "X", Target = x.Target }, App(dir, "Z")]);
            using var tracker = new WindowTracker();
            using var dock = new DockViewModel(main, new ShellGuard(), "monitor", tracker);

            dock.Move(Tile(dock, "Z"), Tile(dock, "X"));

            Assert.Equal(["Z", "A", "X"], main.Active!.Model.Items.Select(Label));
        });
    }

    [Fact]
    public void Undo_of_unpin_does_not_duplicate_a_program_pinned_again_meanwhile()
    {
        InScratch(dir =>
        {
            var main = Env([], [App(dir, "X"), App(dir, "Y")]);
            using var tracker = new WindowTracker();
            using var dock = new DockViewModel(main, new ShellGuard(), "monitor", tracker);
            var undo = dock.Unpin(Tile(dock, "X"), false)!;

            main.AddPrograms(main.Active!, [App(dir, "X")]);
            undo();

            Assert.Single(main.Active!.Model.Items, i => i.Name == "X");
        });
    }

    [Fact]
    public void Undo_of_unpin_returns_the_program_before_the_item_that_followed_it()
    {
        InScratch(dir =>
        {
            var main = Env([], [App(dir, "A"), App(dir, "B"), App(dir, "C")]);
            using var tracker = new WindowTracker();
            using var dock = new DockViewModel(main, new ShellGuard(), "monitor", tracker);
            var undo = dock.Unpin(Tile(dock, "B"), false)!;
            main.Active!.DropPin(main.Active.Pins[1], 0);

            undo();

            Assert.Equal(["B", "C", "A"], main.Active!.Model.Items.Select(Label));
        });
    }

    [Fact]
    public void Undo_of_unpinning_the_last_program_keeps_it_ahead_of_one_pinned_meanwhile()
    {
        InScratch(dir =>
        {
            var main = Env([], [App(dir, "A"), App(dir, "B")]);
            using var tracker = new WindowTracker();
            using var dock = new DockViewModel(main, new ShellGuard(), "monitor", tracker);
            var undo = dock.Unpin(Tile(dock, "B"), false)!;
            main.AddPrograms(main.Active!, [App(dir, "C")]);

            undo();

            Assert.Equal(["A", "B", "C"], main.Active!.Model.Items.Select(Label));
        });
    }

    [Fact]
    public void Undo_of_separator_removal_returns_it_before_the_item_that_followed_it()
    {
        InScratch(dir =>
        {
            var separator = Sep();
            var main = Env([], [App(dir, "A"), separator, App(dir, "B"), App(dir, "C")]);
            using var tracker = new WindowTracker();
            using var dock = new DockViewModel(main, new ShellGuard(), "monitor", tracker);
            var undo = dock.RemoveSeparator(separator)!;
            main.Active!.DropPin(main.Active.Pins[2], 0);

            undo();

            Assert.Equal(["C", "A", "|", "B"], main.Active!.Model.Items.Select(Label));
        });
    }
}
