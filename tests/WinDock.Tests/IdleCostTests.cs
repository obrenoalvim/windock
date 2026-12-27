using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;
using WinDock.Views;

namespace WinDock.Tests;

[Collection("Language")]
public class IdleCostTests
{
    static readonly DateTime Noon = new(2026, 3, 10, 12, 0, 0);

    [Fact]
    public void Two_monitors_share_one_machine_reading_per_second()
    {
        var reads = 0;
        var source = new SharedReading<MachineLoad>(_ => new(++reads, 50, null));
        var first = new ActivityWidget("a", Spec(WidgetSpec.Activity), source);
        var second = new ActivityWidget("b", Spec(WidgetSpec.Activity), source);

        first.Tick(Noon);
        second.Tick(Noon.AddMilliseconds(400));
        Assert.Equal(1, reads);
        Assert.Equal(first.CpuText, second.CpuText);

        first.Tick(Noon.AddSeconds(1));
        second.Tick(Noon.AddSeconds(1.4));
        Assert.Equal(2, reads);
    }

    [Fact]
    public void Two_monitors_share_one_network_reading_per_second()
    {
        var reads = 0;
        var source = new SharedReading<(double Down, double Up)>(_ => (++reads, 0));

        new NetworkWidget("a", Spec(WidgetSpec.Network), source).Tick(Noon);
        new NetworkWidget("b", Spec(WidgetSpec.Network), source).Tick(Noon.AddMilliseconds(400));

        Assert.Equal(1, reads);
    }

    [Fact]
    public void Gpu_query_closes_only_when_the_last_activity_widget_is_disposed()
    {
        var closed = 0;
        var source = new SharedReading<MachineLoad>(_ => new(0, 0, null), () => closed++);
        var first = new ActivityWidget("a", Spec(WidgetSpec.Activity), source);
        var second = new ActivityWidget("b", Spec(WidgetSpec.Activity), source);
        first.Tick(Noon);
        second.Tick(Noon);

        first.Dispose();
        first.Dispose();
        Assert.Equal(0, closed);
        second.Dispose();
        Assert.Equal(1, closed);
    }

    [Fact]
    public void Disposed_gpu_meter_holds_no_query()
    {
        var gpu = new GpuMeter();
        gpu.Sample();

        gpu.Dispose();

        Assert.False(gpu.IsOpen);
    }

    [Fact]
    public void Weather_and_currency_of_one_environment_are_fetched_once_for_every_monitor()
    {
        var weather = Spec(WidgetSpec.Weather);
        var currency = Spec(WidgetSpec.Currency);

        Assert.Same(new WeatherWidget("a", weather).Service, new WeatherWidget("b", weather).Service);
        Assert.Same(new CurrencyWidget("a", currency).Service, new CurrencyWidget("b", currency).Service);
        Assert.NotSame(new WeatherWidget("a", weather).Service, new WeatherWidget("c", Spec(WidgetSpec.Weather)).Service);
    }

    [Fact]
    public void Locked_session_stops_screen_readings_keeps_the_clocks_and_catches_up_on_unlock()
    {
        var main = new MainViewModel(new PresetStore(), new TaskbarService(), new Settings());
        var running = Spec(WidgetSpec.Timer);
        running.Text = TimerWidget.Format(new TimerState(true, true, DateTime.UtcNow.AddMinutes(5), TimeSpan.Zero, 10));
        var preset = new Preset { Id = "lock", Name = "Lock", Widgets = [Spec(WidgetSpec.Activity), running] };
        main.Presets.Add(new PresetViewModel(preset, 1, _ => { }));
        main.Active = main.Presets[0];
        using var dock = new DockViewModel(main, new ShellGuard());
        var activity = dock.Tiles.OfType<ActivityWidget>().Single();
        var timer = dock.Tiles.OfType<TimerWidget>().Single();
        Assert.True(timer.KeepsTime);
        var window = new object();

        dock.SetLocked(true);
        activity.DueAt = timer.DueAt = DateTime.MinValue;
        dock.SetOffScreen(window, true);
        dock.SetOffScreen(window, false);

        Assert.Equal(DateTime.MinValue, activity.DueAt);
        Assert.NotEqual(DateTime.MinValue, timer.DueAt);
        Assert.True(Badges.Paused);

        dock.SetLocked(false);

        Assert.NotEqual(DateTime.MinValue, activity.DueAt);
        Assert.False(Badges.Paused);
    }

    [Fact]
    public async Task Disabled_dock_stops_reading_the_badges()
    {
        var main = new MainViewModel(new PresetStore(), new TaskbarService(), new Settings());
        using var dock = new DockViewModel(main, new ShellGuard());
        var reads = 0;

        main.Dock.Enabled = false;
        await Badges.Refresh(() => { reads++; return null; });
        main.Dock.Enabled = true;

        Assert.Equal(0, reads);
        Assert.False(Badges.Paused);
    }

    [Theory]
    [InlineData(true, false, false, true)]
    [InlineData(true, false, true, false)]
    [InlineData(false, false, false, false)]
    [InlineData(false, true, true, true)]
    public void Pointer_is_polled_only_when_it_can_change_the_dock(bool autoHide, bool peeking, bool fullscreen, bool polls) =>
        Assert.Equal(polls, DockWindow.Polls(autoHide, peeking, fullscreen));

    static WidgetSpec Spec(string kind) => new() { Kind = kind };
}
