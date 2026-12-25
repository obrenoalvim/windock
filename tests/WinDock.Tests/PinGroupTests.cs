using System.Text.Json;
using System.Text.Json.Nodes;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class PinGroupTests
{
    static PinItem App(string dir, string name)
    {
        var path = Path.Combine(dir, name + ".exe");
        File.WriteAllText(path, "");
        return new PinItem { Name = name, Target = path };
    }

    static void InDock(Func<string, (PinItem[] Always, PinItem[] Active)> items, Action<MainViewModel, DockViewModel, WindowTracker> test)
    {
        var dir = Path.Combine(Path.GetTempPath(), "windock-group-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var (always, active) = items(dir);
            var main = new MainViewModel(new PresetStore(), new TaskbarService(), new Settings());
            main.Always.AddItems(always);
            var preset = new Preset { Id = "work", Name = "Trabalho", Items = [.. active], Widgets = [] };
            main.Presets.Add(new PresetViewModel(preset, 1, _ => { }));
            main.Active = main.Presets[0];
            using var tracker = new WindowTracker();
            using var dock = new DockViewModel(main, new ShellGuard(), "monitor", tracker);
            test(main, dock, tracker);
        }
        finally { Directory.Delete(dir, true); }
    }

    static List<Preset> LoadFile(string json)
    {
        var store = new PresetStore();
        Directory.CreateDirectory(store.Dir);
        var file = Path.Combine(store.Dir, "group-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(file, json);
        try { return store.Load().Where(p => p.FilePath == file).ToList(); }
        finally { File.Delete(file); }
    }

    static Preset Environment(params PinItem[] items) => new() { Id = "g", Name = "Trabalho", Items = [.. items] };

    [Fact]
    public void File_saved_before_groups_loads_as_it_was()
    {
        var preset = Assert.Single(LoadFile("""{"name":"Antigo","items":[{"name":"a","target":"C:\\a.exe"},{"separator":true},{"name":"b","target":"C:\\b.exe"}]}"""));
        Assert.Equal(["a", "", "b"], Names(preset.Items));
        Assert.All(preset.Items, i => Assert.Null(i.Group));
    }

    [Fact]
    public void Loading_drops_null_group_members()
    {
        var json = JsonSerializer.Serialize(Environment(Grouped("g", null!, Pin("a"), Pin("b")), new PinItem { Separator = true, Group = [null!] }), Json.Options);
        var preset = Assert.Single(LoadFile(json));
        Assert.Equal(["a", "b"], Names(preset.Items[0].Group!));
        Assert.Null(preset.Items[1].Group);
    }

    [Fact]
    public void Exporting_and_importing_keeps_the_group()
    {
        var copy = PresetShare.Parse(PresetShare.Export(Environment(Grouped("Jogos", Pin("a"), Pin("b")), Pin("c"))));
        Assert.Equal(["Jogos", "c"], Names(copy.Items));
        Assert.Equal(["a", "b"], Names(copy.Items[0].Group!));
        Assert.Equal("C:\\a.exe", copy.Items[0].Group![0].Target);
    }

    [Fact]
    public void Importing_drops_null_group_members()
    {
        var json = JsonNode.Parse(PresetShare.Export(Environment(Grouped("g", Pin("a"), Pin("b")))))!;
        json["items"]![0]!["group"]!.AsArray().Add(null);
        var copy = PresetShare.Parse(json.ToJsonString());
        Assert.Equal(["a", "b"], Names(copy.Items[0].Group!));
    }

    [Fact]
    public void Window_of_a_grouped_program_does_not_show_up_loose_in_the_dock()
    {
        PinItem a = null!;
        InDock(dir => ([], [Grouped("g", a = App(dir, "A"), App(dir, "B"))]), (_, dock, tracker) =>
        {
            IReadOnlyList<AppWindow> windows = [new AppWindow(1, "A", a.Target, null, false)];
            typeof(WindowTracker).GetProperty(nameof(WindowTracker.Windows))!.SetValue(tracker, windows);

            dock.Rebuild();

            Assert.DoesNotContain(dock.Tiles, t => t.Key.StartsWith("run:"));
            var group = Assert.Single(dock.Tiles.OfType<GroupTile>());
            Assert.True(group.IsOpen);
            Assert.Single(group.Members[0].Windows);
        });
    }

    [Fact]
    public void Grouped_programs_are_opened_together_and_numbered_but_shared_ones_are_not_opened()
    {
        InDock(dir => ([Grouped("s", App(dir, "S1"), App(dir, "S2"))], [Grouped("g", App(dir, "A"), App(dir, "B")), App(dir, "C")]), (_, dock, _) =>
        {
            Assert.Equal(["A", "B", "C"], EnvironmentOpener.Pending(dock.Tiles, dock.IsAlwaysPinned).Select(t => t.Name));
            var third = DockViewModel.NthApp(dock.Tiles, 3)!;
            Assert.Equal("A", third.Name);
            Assert.IsType<GroupTile>(DockViewModel.Holder(dock.Tiles, third));
        });
    }

    [Fact]
    public void Unpinning_a_group_member_removes_only_it_and_can_be_undone()
    {
        InDock(dir => ([], [Grouped("g", App(dir, "A"), App(dir, "B"))]), (main, dock, _) =>
        {
            var member = DockViewModel.Apps(dock.Tiles).First(t => t.Name == "A");

            var undo = dock.Unpin(member, false)!;
            Assert.Equal(["B"], Names(main.Active!.Model.Items));

            undo();
            Assert.Equal(["g"], Names(main.Active!.Model.Items));
            Assert.Equal(["A", "B"], Names(main.Active!.Model.Items[0].Group!));
        });
    }

    [Fact]
    public void Separator_after_a_group_member_goes_after_the_group()
    {
        InDock(dir => ([], [Grouped("g", App(dir, "A"), App(dir, "B")), App(dir, "C")]), (main, dock, _) =>
        {
            dock.SeparatorAfter(DockViewModel.Apps(dock.Tiles).First(t => t.Name == "A"));
            Assert.Equal(["g", "", "C"], Names(main.Active!.Model.Items));
        });
    }

    [Fact]
    public void A_program_already_in_a_group_is_not_pinned_again()
    {
        var main = new MainViewModel(new PresetStore(), new TaskbarService(), new Settings());
        main.Always.AddItems([Grouped("g", Pin("a"), Pin("b"))]);
        main.AddPrograms(main.Always, [Pin("a")]);
        Assert.Equal(["g"], Names(main.Always.Model.Items));
    }

    [Fact]
    public void Removing_duplicates_looks_inside_groups()
    {
        var vm = new PresetViewModel(Environment(Pin("a"), Grouped("g", Pin("a"), Pin("b")), Pin("b")), 1, _ => { });
        vm.RemoveDuplicates();
        Assert.Equal(["a", "b"], Names(vm.Model.Items));
        Assert.All(vm.Model.Items, i => Assert.Null(i.Group));
    }

    [Fact]
    public void Settings_list_groups_with_the_next_program_and_ungroups()
    {
        var vm = new PresetViewModel(Environment(Pin("a"), Pin("b")), 1, _ => { });
        Assert.True(vm.Pins[0].CanGroupWithNext);

        vm.Pins[0].GroupWithNextCommand.Execute(null);

        var group = Assert.Single(vm.Pins);
        Assert.True(group.IsGroup);
        Assert.False(group.CanChangeIcon);
        Assert.Equal(Loc.F("countMany", 2), vm.Count);

        group.UngroupCommand.Execute(null);
        Assert.Equal(["a", "b"], Names(vm.Model.Items));
    }

    [Fact]
    public void Dragging_goes_around_a_group_and_a_group_can_be_dragged()
    {
        InDock(dir => ([], [App(dir, "C"), Grouped("g", App(dir, "A"), App(dir, "B")), App(dir, "D")]), (main, dock, _) =>
        {
            var group = dock.Tiles.OfType<GroupTile>().Single();

            dock.Move(DockViewModel.Apps(dock.Tiles).First(t => t.Name == "D"), group);
            Assert.Equal(["C", "D", "g"], Names(main.Active!.Model.Items));

            dock.Move(dock.Tiles.OfType<GroupTile>().Single(), DockViewModel.Apps(dock.Tiles).First(t => t.Name == "C"));
            Assert.Equal(["g", "C", "D"], Names(main.Active!.Model.Items));
        });
    }

    [Fact]
    public void A_folder_does_not_join_a_group()
    {
        var folder = new PinItem { Name = "Temp", Target = Path.GetTempPath() };

        Assert.False(PinGroups.CanJoin([Pin("a"), folder], 0));
        Assert.False(PinGroups.CanJoin([folder, Pin("a")], 0));
        Assert.False(PinGroups.CanJoin([Grouped("g", Pin("a"), Pin("b")), folder], 0));
    }

    [Fact]
    public void Saving_window_places_again_keeps_the_closed_programs_of_a_group()
    {
        var box = new Box(0, 0, 100, 100);
        var a = Pin("a");
        var old = new WindowPlace { Pin = a.Identity, Window = box, Monitor = box, Dpi = 96 };

        Assert.Same(old, Assert.Single(WindowPlaces.Merge([old], [], [Grouped("g", a, Pin("b"))])));
    }

    static PinItem Pin(string name) => new() { Name = name, Target = "C:\\" + name + ".exe" };

    static PinItem Sep() => new() { Separator = true };

    static PinItem Grouped(string name, params PinItem[] members) => new() { Name = name, Group = [.. members] };

    static string[] Names(IEnumerable<PinItem> items) => items.Select(i => i.Name).ToArray();

    [Fact]
    public void Plain_pin_writes_no_group_key()
    {
        var json = JsonSerializer.Serialize(Pin("a"), Json.Options);
        Assert.DoesNotContain("group", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Group_round_trips_through_json()
    {
        var json = JsonSerializer.Serialize(Grouped("Jogos", Pin("a"), Pin("b")), Json.Options);
        var back = JsonSerializer.Deserialize<PinItem>(json, Json.Options)!;
        Assert.Equal(["a", "b"], Names(back.Group!));
    }

    [Fact]
    public void Group_counts_as_existing_container()
    {
        Assert.True(Grouped("g", Pin("a")).Exists);
    }

    [Fact]
    public void Flatten_expands_groups_in_order()
    {
        var items = new List<PinItem> { Pin("x"), Grouped("g", Pin("a"), Pin("b")), Pin("y") };
        Assert.Equal(["x", "a", "b", "y"], Names(PinGroups.Flatten(items)));
    }

    [Fact]
    public void Clean_unwraps_a_group_left_with_one_member()
    {
        var clean = PinGroups.Clean([Grouped("g", Pin("a"), Sep())]);
        Assert.Equal(["a"], Names(clean));
        Assert.Null(clean[0].Group);
    }

    [Fact]
    public void Clean_drops_a_group_without_members()
    {
        Assert.Empty(PinGroups.Clean([Grouped("g", Sep())]));
    }

    [Fact]
    public void Clean_removes_nested_groups_and_separators_inside_a_group()
    {
        var clean = PinGroups.Clean([Grouped("g", Pin("a"), Grouped("n", Pin("x"), Pin("y")), Sep(), Pin("b"))]);
        Assert.Equal(["a", "b"], Names(clean[0].Group!));
    }

    [Fact]
    public void Clean_keeps_at_most_twelve_members()
    {
        var members = Enumerable.Range(1, 15).Select(i => Pin("p" + i)).ToArray();
        Assert.Equal(PinGroups.Max, PinGroups.Clean([Grouped("g", members)])[0].Group!.Count);
    }

    [Fact]
    public void Join_makes_a_group_named_by_default_from_two_programs()
    {
        var top = PinGroups.Join([Pin("a"), Pin("b")], 0);
        Assert.Single(top);
        Assert.Equal(Loc.T("groupName"), top[0].Name);
        Assert.Equal(["a", "b"], Names(top[0].Group!));
    }

    [Fact]
    public void Join_adds_the_next_program_to_a_group_already_there()
    {
        var top = PinGroups.Join([Grouped("g", Pin("a"), Pin("b")), Pin("c")], 0);
        Assert.Equal(["a", "b", "c"], Names(top[0].Group!));
    }

    [Fact]
    public void Join_refuses_a_separator_or_a_group_as_the_next_item()
    {
        Assert.False(PinGroups.CanJoin([Pin("a"), Sep()], 0));
        Assert.False(PinGroups.CanJoin([Pin("a"), Grouped("g", Pin("b"), Pin("c"))], 0));
        Assert.False(PinGroups.CanJoin([Sep(), Pin("a")], 0));
    }

    [Fact]
    public void Join_stops_at_twelve_members()
    {
        var full = Grouped("g", Enumerable.Range(1, 12).Select(i => Pin("p" + i)).ToArray());
        Assert.False(PinGroups.CanJoin([full, Pin("x")], 0));
        var almost = Grouped("g", Enumerable.Range(1, 11).Select(i => Pin("p" + i)).ToArray());
        Assert.True(PinGroups.CanJoin([almost, Pin("x")], 0));
    }

    [Fact]
    public void Leave_down_to_one_member_dissolves_the_group()
    {
        var a = Pin("a");
        var b = Pin("b");
        var top = PinGroups.Join([a, b], 0);
        var after = PinGroups.Leave(top, top[0], b)!;
        Assert.Equal(["a", "b"], Names(after));
        Assert.All(after, i => Assert.Null(i.Group));
    }

    [Fact]
    public void Leave_from_three_keeps_the_group()
    {
        var a = Pin("a");
        var group = Grouped("g", a, Pin("b"), Pin("c"));
        var after = PinGroups.Leave([group], group, a)!;
        Assert.Equal(["g", "a"], Names(after));
        Assert.Equal(["b", "c"], Names(group.Group!));
    }

    [Fact]
    public void Ungroup_puts_the_members_in_place_in_order()
    {
        var group = Grouped("g", Pin("a"), Pin("b"));
        var top = PinGroups.Ungroup([Pin("x"), group, Pin("y")], group)!;
        Assert.Equal(["x", "a", "b", "y"], Names(top));
    }

    [Fact]
    public void Snapshot_restores_the_top_list_and_the_group_members()
    {
        var a = Pin("a");
        var group = Grouped("g", a, Pin("b"), Pin("c"));
        var items = new List<PinItem> { Pin("x"), group };
        List<PinItem>? restored = null;
        var back = PinGroups.Snapshot(items, list => restored = list);

        PinGroups.Leave(items, group, a);
        back();

        Assert.Equal(["x", "g"], Names(restored!));
        Assert.Same(group, restored![1]);
        Assert.Equal(["a", "b", "c"], Names(group.Group!));
    }

    [Fact]
    public void Undo_after_grouping_keeps_a_program_pinned_meanwhile()
    {
        var items = new List<PinItem> { Pin("x"), Pin("y") };
        var back = PinGroups.Snapshot(items, list => { items.Clear(); items.AddRange(list); });

        var joined = PinGroups.Join(items, 0);
        items.Clear();
        items.AddRange(joined);
        items.Add(Pin("n"));

        back();

        Assert.Equal(["x", "y", "n"], Names(items));
        Assert.All(items, i => Assert.Null(i.Group));
    }

    [Fact]
    public void Undo_keeps_a_program_pinned_meanwhile_and_put_into_a_group_already_there()
    {
        var group = Grouped("g", Pin("a"), Pin("b"));
        var items = new List<PinItem> { group, Pin("c") };
        var back = PinGroups.Snapshot(items, list => { items.Clear(); items.AddRange(list); });

        items.Insert(1, Pin("n"));
        var joined = PinGroups.Join(items, 0);
        items.Clear();
        items.AddRange(joined);

        back();

        Assert.Equal(["g", "c", "n"], Names(items));
        Assert.Equal(["a", "b"], Names(group.Group!));
    }
}
