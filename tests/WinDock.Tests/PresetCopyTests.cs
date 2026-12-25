using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class PresetCopyTests
{
    static PresetStore Store()
    {
        var store = new PresetStore();
        Directory.CreateDirectory(store.Dir);
        return store;
    }

    static Preset Env(PresetStore store, string id, string name, params WidgetSpec[] widgets)
    {
        var preset = new Preset
        {
            Id = id,
            Name = name,
            Items = [new PinItem { Name = "Notepad", Target = "C:\\notepad.exe" }],
            Schedule = [new Slot { Days = "Mon-Fri", Start = "09:00", End = "18:00" }],
            Widgets = [.. widgets],
            FilePath = store.NewPath(id)
        };
        store.Save(preset);
        return preset;
    }

    static MainViewModel Vm(params Preset[] presets)
    {
        var vm = new MainViewModel(new PresetStore(), new TaskbarService(), Settings.Parse("{}"));
        foreach (var p in presets) vm.Presets.Add(new PresetViewModel(p, vm.Presets.Count + 1, _ => { }));
        return vm;
    }

    static PresetViewModel Last(MainViewModel vm) => vm.Presets[^1];

    [Fact]
    public void Duplicate_copies_programs_and_widgets_but_not_the_schedule()
    {
        Loc.Instance.Set(Loc.English);
        var store = Store();
        var source = Env(store, "work-" + Guid.NewGuid().ToString("N"), "Work", new WidgetSpec { Kind = WidgetSpec.Note, Text = "todo", Size = WidgetSpec.WideSize });
        var vm = Vm(source);

        vm.DuplicateCommand.Execute(vm.Presets[0]);

        var copy = Last(vm).Model;
        Assert.Equal("Work (copy)", copy.Name);
        Assert.Single(copy.Items);
        Assert.Equal("Notepad", copy.Items[0].Name);
        Assert.Empty(copy.Schedule);
        var note = Assert.Single(copy.Widgets!);
        Assert.Equal(WidgetSpec.Note, note.Kind);
        Assert.Equal("todo", note.Text);
        Assert.Equal(WidgetSpec.WideSize, note.Size);
    }

    [Fact]
    public void Duplicate_does_not_copy_the_program_triggers()
    {
        var store = Store();
        var source = Env(store, "trig-" + Guid.NewGuid().ToString("N"), "Trig");
        source.Triggers = ["game.exe"];
        var vm = Vm(source);

        vm.DuplicateCommand.Execute(vm.Presets[0]);

        Assert.Null(Last(vm).Model.Triggers);
    }

    [Fact]
    public void Copy_is_independent_of_the_original()
    {
        var store = Store();
        var source = Env(store, "indep-" + Guid.NewGuid().ToString("N"), "Indep", new WidgetSpec { Kind = WidgetSpec.Note, Text = "a" });
        var vm = Vm(source);

        vm.DuplicateCommand.Execute(vm.Presets[0]);
        var copy = Last(vm).Model;
        copy.Items.Clear();
        copy.Widgets![0].Text = "changed";

        Assert.Single(source.Items);
        Assert.Equal("a", source.Widgets![0].Text);
    }

    [Fact]
    public void What_would_warn_twice_is_not_copied()
    {
        var store = Store();
        var source = Env(store, "timers-" + Guid.NewGuid().ToString("N"), "Timers",
            new WidgetSpec { Kind = WidgetSpec.Stopwatch, Text = "12:00" },
            new WidgetSpec { Kind = WidgetSpec.Timer, Text = "1700000000", Minutes = 25 },
            new WidgetSpec { Kind = WidgetSpec.Reminders, Text = "x" });
        var vm = Vm(source);

        vm.DuplicateCommand.Execute(vm.Presets[0]);

        var copy = Last(vm).Model.Widgets!;
        Assert.All(copy, w => Assert.Null(w.Text));
        Assert.Equal(25, copy[1].Minutes);
    }

    [Fact]
    public void Repeated_names_get_a_number()
    {
        Loc.Instance.Set(Loc.English);
        var store = Store();
        var source = Env(store, "names-" + Guid.NewGuid().ToString("N"), "Names");
        var vm = Vm(source);

        vm.DuplicateCommand.Execute(vm.Presets[0]);
        vm.DuplicateCommand.Execute(vm.Presets[0]);

        Assert.Equal("Names (copy)", vm.Presets[1].Model.Name);
        Assert.Equal("Names (copy 2)", vm.Presets[2].Model.Name);
    }

    [Fact]
    public void Ids_stay_unique_across_quick_adds_and_copies()
    {
        var store = Store();
        var source = Env(store, "ids-" + Guid.NewGuid().ToString("N"), "Ids");
        var vm = Vm(source);

        vm.AddCommand.Execute(null);
        vm.AddCommand.Execute(null);
        vm.DuplicateCommand.Execute(vm.Presets[0]);
        vm.DuplicateCommand.Execute(vm.Presets[0]);

        var ids = vm.Presets.Select(p => p.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void Copy_stays_last_after_reopening()
    {
        var store = Store();
        var source = Env(store, "reopen-" + Guid.NewGuid().ToString("N"), "Reopen");
        var vm = Vm(source);

        vm.DuplicateCommand.Execute(vm.Presets[0]);
        var copyId = Last(vm).Id;

        var reloaded = store.Load();
        Assert.Equal(copyId, reloaded[^1].Id);
    }

    [Fact]
    public void Undo_delete_puts_the_environment_back_in_place_with_its_file_and_active_state()
    {
        var store = Store();
        var a = Env(store, "a-" + Guid.NewGuid().ToString("N"), "A");
        var b = Env(store, "b-" + Guid.NewGuid().ToString("N"), "B");
        var c = Env(store, "c-" + Guid.NewGuid().ToString("N"), "C");
        var vm = Vm(a, b, c);
        vm.Settings.ActiveId = b.Id;

        vm.DeleteCommand.Execute(vm.Presets[1]);
        Assert.False(File.Exists(b.FilePath));
        Assert.Equal(2, vm.Presets.Count);
        Assert.NotEqual(b.Id, vm.Settings.ActiveId);

        vm.UndoDeleteCommand.Execute(null);

        Assert.True(File.Exists(b.FilePath));
        Assert.Equal(3, vm.Presets.Count);
        Assert.Equal(b.Id, vm.Presets[1].Id);
        Assert.Equal(b.Id, vm.Settings.ActiveId);
        Assert.True(vm.Presets[1].IsActive);
    }

    [Fact]
    public void Undo_twice_does_not_duplicate()
    {
        var store = Store();
        var a = Env(store, "twice-" + Guid.NewGuid().ToString("N"), "Twice");
        var vm = Vm(a);

        vm.DeleteCommand.Execute(vm.Presets[0]);
        vm.UndoDeleteCommand.Execute(null);
        vm.UndoDeleteCommand.Execute(null);

        Assert.Single(vm.Presets);
        Assert.False(vm.CanUndoDelete);
    }

    [Fact]
    public void Undo_only_brings_back_the_last_deleted_environment()
    {
        var store = Store();
        var a = Env(store, "last-a-" + Guid.NewGuid().ToString("N"), "LastA");
        var b = Env(store, "last-b-" + Guid.NewGuid().ToString("N"), "LastB");
        var vm = Vm(a, b);

        vm.DeleteCommand.Execute(vm.Presets[0]);
        vm.DeleteCommand.Execute(vm.Presets[0]);
        vm.UndoDeleteCommand.Execute(null);

        Assert.Equal([b.Id], vm.Presets.Select(p => p.Id).ToList());
        Assert.False(File.Exists(a.FilePath));
    }

    [Fact]
    public void Forgetting_the_delete_disables_undo()
    {
        var store = Store();
        var a = Env(store, "forget-" + Guid.NewGuid().ToString("N"), "Forget");
        var vm = Vm(a);

        vm.DeleteCommand.Execute(vm.Presets[0]);
        vm.ForgetDeleted();
        vm.UndoDeleteCommand.Execute(null);

        Assert.False(vm.CanUndoDelete);
        Assert.Empty(vm.Presets);
    }
}
