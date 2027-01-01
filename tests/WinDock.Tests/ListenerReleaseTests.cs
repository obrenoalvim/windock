using System.Reflection;
using System.Runtime.CompilerServices;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class ListenerReleaseTests
{
    [Fact]
    public void Disposed_system_tile_is_not_kept_alive_by_the_system_events()
    {
        var weak = DisposedSystemTile();
        Assert.False(Alive(weak));
    }

    [Fact]
    public void Disposed_widget_is_not_kept_alive_by_the_shared_cs2_event()
    {
        var weak = DisposedCs2Widget();
        Assert.False(Alive(weak));
    }

    [Fact]
    public void Disposed_monitor_dock_stops_listening_with_its_tiles_and_widgets()
    {
        using var tracker = new WindowTracker();
        var dock = new DockViewModel(MainWithTimer(), new ShellGuard(), "monitor", tracker);
        var timer = dock.Tiles.OfType<TimerWidget>().Single();
        Assert.True(Listens(typeof(Audio), nameof(Audio.Changed), dock.System));
        Assert.True(Listens(typeof(SiteIcons), nameof(SiteIcons.Saved), dock));
        Assert.True(Listens(typeof(TimerWidget).BaseType!, "Shared", timer));

        dock.Dispose();

        Assert.False(Listens(typeof(Audio), nameof(Audio.Changed), dock.System));
        Assert.False(Listens(typeof(SiteIcons), nameof(SiteIcons.Saved), dock));
        Assert.False(Listens(typeof(TimerWidget).BaseType!, "Shared", timer));
    }

    [Fact]
    public void Timer_removed_from_the_environment_stops_listening()
    {
        var main = MainWithTimer();
        using var tracker = new WindowTracker();
        using var dock = new DockViewModel(main, new ShellGuard(), "monitor", tracker);
        var timer = dock.Tiles.OfType<TimerWidget>().Single();

        main.Presets[0].Model.Widgets = [];
        dock.Rebuild();

        Assert.False(Listens(typeof(TimerWidget).BaseType!, "Shared", timer));
    }

    static MainViewModel MainWithTimer()
    {
        var main = new MainViewModel(new PresetStore(), new TaskbarService(), new Settings());
        var preset = new Preset { Id = "release", Name = "Release", Widgets = [new WidgetSpec { Kind = WidgetSpec.Timer }] };
        main.Presets.Add(new PresetViewModel(preset, 1, _ => { }));
        main.Active = main.Presets[0];
        return main;
    }

    static bool Listens(Type source, string name, object target)
    {
        var handlers = (Delegate?)source.GetField(name, BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null);
        return handlers?.GetInvocationList().Any(h => ReferenceEquals(h.Target, target)) == true;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference DisposedSystemTile()
    {
        var tile = new SystemTile();
        var weak = new WeakReference(tile);
        tile.Dispose();
        return weak;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference DisposedCs2Widget()
    {
        var widget = new Cs2Widget("cs2", new WidgetSpec { Kind = WidgetSpec.Cs2 });
        var weak = new WeakReference(widget);
        widget.Dispose();
        return weak;
    }

    static bool Alive(WeakReference weak)
    {
        for (var i = 0; i < 5 && weak.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        return weak.IsAlive;
    }
}
