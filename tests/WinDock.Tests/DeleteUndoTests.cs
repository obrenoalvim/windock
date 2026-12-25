using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class DeleteUndoTests
{
    static PresetStore Store()
    {
        var store = new PresetStore();
        Directory.CreateDirectory(store.Dir);
        return store;
    }

    static Preset Env(PresetStore store, string name)
    {
        var id = name.ToLowerInvariant() + "-" + Guid.NewGuid().ToString("N");
        var preset = new Preset
        {
            Id = id,
            Name = name,
            Items = [new PinItem { Name = "Notepad", Target = "C:\\notepad.exe" }],
            Widgets = [],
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

    [Fact]
    public async Task Undo_reactivates_the_deleted_environment_when_nothing_else_was_chosen()
    {
        Loc.Instance.Set(Loc.English);
        var store = Store();
        var a = Env(store, "Deleted");
        var b = Env(store, "Other");
        var vm = Vm(a, b);
        await vm.ApplyAsync(vm.Presets[0], auto: false);

        vm.DeleteCommand.Execute(vm.Presets[0]);
        vm.UndoDeleteCommand.Execute(null);

        Assert.Equal(a.Id, vm.Settings.ActiveId);
    }

    [Fact]
    public async Task Undo_does_not_leave_the_environment_the_user_chose_after_the_delete()
    {
        Loc.Instance.Set(Loc.English);
        var store = Store();
        var a = Env(store, "Deleted");
        var b = Env(store, "Second");
        var c = Env(store, "Third");
        var vm = Vm(a, b, c);
        await vm.ApplyAsync(vm.Presets[0], auto: false);

        vm.DeleteCommand.Execute(vm.Presets[0]);
        var chosen = vm.Presets.First(p => p.Id != vm.Settings.ActiveId);
        await vm.ApplyAsync(chosen, auto: false);
        vm.UndoDeleteCommand.Execute(null);

        Assert.Equal(chosen.Id, vm.Settings.ActiveId);
    }
}
