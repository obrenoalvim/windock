using System.Text.Json;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class WindowPlacesTests
{
    static readonly Box Primary = new(0, 0, 1920, 1040);
    static readonly Box Right = new(1920, 0, 1920, 1080);
    static readonly Box Left = new(-1920, 0, 1920, 1080);
    static readonly Box Screen = new(0, 0, 1920, 1080);

    static MonitorSpot At(Box bounds, int dpi = 96) => new(bounds, dpi);

    static List<MonitorSpot> Spots(params Box[] bounds) => bounds.Select(b => At(b)).ToList();

    static PinItem Raw(string appId) => new() { Name = appId, Favorites = "f", Resolve = "r", AppId = appId };

    static WindowPlace Place(string pin, Box window, Box monitor, bool maximized = false) =>
        new() { Pin = pin, Window = window, Monitor = monitor, Dpi = 96, Maximized = maximized };

    static AppWindow Window(nint handle, bool minimized = false, string appId = "contoso.app") =>
        new(handle, "title", "c.exe", appId, minimized);

    [Fact]
    public void Keeps_the_place_when_its_monitor_is_still_there()
    {
        var target = WindowPlaces.Fit(new Box(2000, 100, 800, 600), At(Right), Spots(Primary, Right), Primary);
        Assert.Equal(new Box(2000, 100, 800, 600), target);
    }

    [Fact]
    public void Brings_the_window_to_the_primary_work_area_when_its_monitor_is_gone()
    {
        var target = WindowPlaces.Fit(new Box(2000, 100, 800, 600), At(Right), Spots(Primary), Primary);
        Assert.Equal(new Box(1120, 100, 800, 600), target);
    }

    [Fact]
    public void Limits_the_size_to_the_primary_work_area()
    {
        var target = WindowPlaces.Fit(new Box(0, 0, 2560, 1440), At(Right), Spots(Primary), Primary);
        Assert.Equal(Primary, target);
    }

    [Fact]
    public void Keeps_negative_coordinates_of_a_monitor_left_of_the_primary()
    {
        var target = WindowPlaces.Fit(new Box(-1800, 50, 800, 600), At(Left), Spots(Screen, Left), Screen);
        Assert.Equal(new Box(-1800, 50, 800, 600), target);
    }

    [Fact]
    public void Pulls_the_window_inside_when_the_resolution_changed()
    {
        var target = WindowPlaces.Fit(new Box(2000, 1000, 800, 600), At(new Box(0, 0, 2560, 1440)), Spots(Screen), Primary);
        Assert.Equal(new Box(1120, 440, 800, 600), target);
    }

    [Fact]
    public void A_scale_change_with_the_same_resolution_goes_to_the_primary()
    {
        var target = WindowPlaces.Fit(new Box(2000, 100, 800, 600), At(Right), [At(Screen), At(Right, 144)], Primary);
        Assert.Equal(new Box(1120, 100, 800, 600), target);
    }

    [Fact]
    public void Pairs_windows_with_places_in_order_and_leaves_extra_windows_alone()
    {
        var places = new[] { Place("contoso.app", new Box(0, 0, 100, 100), Screen), Place("contoso.app", new Box(200, 0, 100, 100), Screen) };
        var windows = new[] { Window(1), Window(2, minimized: true), Window(3), Window(4), Window(5, appId: "other.app") };

        var plan = WindowPlaces.Plan([Raw("contoso.app")], places, windows, Spots(Screen), Primary);

        Assert.Equal([1L, 3L], plan.Select(p => (long)p.Handle));
        Assert.Equal(new Box(200, 0, 100, 100), plan[1].Target);
    }

    [Fact]
    public void Ignores_places_of_other_pins()
    {
        var places = new[] { Place("other.app", new Box(0, 0, 100, 100), Screen) };

        Assert.Empty(WindowPlaces.Plan([Raw("contoso.app")], places, [Window(1)], Spots(Screen), Primary));
    }

    [Theory]
    [InlineData(true, false, 1, true)]
    [InlineData(false, false, 1, false)]
    [InlineData(true, true, 1, false)]
    [InlineData(true, false, 0, false)]
    public void Arranges_only_when_wanted_with_places_and_nothing_fullscreen(bool wanted, bool fullscreen, int places, bool expected) =>
        Assert.Equal(expected, WindowPlaces.ShouldArrange(wanted, fullscreen, places));

    [Fact]
    public void A_launched_program_is_placed_once_when_its_window_appears()
    {
        var now = new DateTime(2026, 1, 1);
        var queue = new ArrivalQueue();
        var pin = Raw("contoso.app");
        queue.Expect(pin, [Place("contoso.app", Screen, Screen)], now.AddMinutes(1));

        Assert.Empty(queue.Arrived([pin], [], now));
        Assert.Equal((nint)1, Assert.Single(queue.Arrived([pin], [Window(1)], now)).Window.Handle);
        Assert.Empty(queue.Arrived([pin], [Window(1)], now));
        Assert.Empty(queue.Arrived([pin], [Window(1), Window(2)], now));
    }

    [Fact]
    public void The_main_window_takes_the_place_of_a_splash_screen_that_closed()
    {
        var now = new DateTime(2026, 1, 1);
        var queue = new ArrivalQueue();
        var pin = Raw("contoso.app");
        var place = Place("contoso.app", new Box(10, 20, 300, 400), Screen);
        queue.Expect(pin, [place], now.AddMinutes(1));

        queue.Arrived([pin], [Window(1)], now);
        var main = Assert.Single(queue.Arrived([pin], [Window(2)], now.AddSeconds(5)));

        Assert.Equal((nint)2, main.Window.Handle);
        Assert.Same(place, main.Place);
    }

    [Fact]
    public void Saving_again_keeps_the_places_of_programs_that_are_closed()
    {
        var old = new[] { Place("a", Screen, Screen), Place("b", Screen, Screen), Place("removed", Screen, Screen) };
        var fresh = new[] { Place("a", new Box(5, 5, 100, 100), Screen) };

        var merged = WindowPlaces.Merge(old, fresh, [Raw("a"), Raw("b")]);

        Assert.Equal([("a", 5), ("b", 0)], merged.Select(p => (p.Pin, p.Window.X)));
    }

    [Fact]
    public void A_program_that_takes_too_long_is_forgotten()
    {
        var now = new DateTime(2026, 1, 1);
        var queue = new ArrivalQueue();
        queue.Expect(Raw("contoso.app"), [Place("contoso.app", Screen, Screen)], now.AddMinutes(1));

        Assert.Empty(queue.Arrived([Raw("contoso.app")], [Window(1)], now.AddMinutes(2)));
        Assert.True(queue.Empty);
    }

    [Theory]
    [InlineData(-7, 0, 974, 1047)]
    [InlineData(1500, 500, 800, 600)]
    [InlineData(-700, 100, 800, 600)]
    public void Leaves_a_snapped_or_partly_off_screen_window_where_it_was(int x, int y, int width, int height)
    {
        var saved = new Box(x, y, width, height);

        Assert.Equal(saved, WindowPlaces.Fit(saved, At(Screen), Spots(Screen), Primary));
    }

    [Theory]
    [InlineData(100, 2000)]
    [InlineData(100, -300)]
    [InlineData(1900, 100)]
    public void Pulls_back_a_window_whose_title_bar_cannot_be_reached(int x, int y)
    {
        var target = WindowPlaces.Fit(new Box(x, y, 800, 600), At(Screen), Spots(Screen), Primary);

        Assert.Equal(new Box(Math.Clamp(x, 0, 1120), Math.Clamp(y, 0, 480), 800, 600), target);
    }

    [Fact]
    public void Each_window_belongs_to_the_first_pin_that_matches_it()
    {
        var browser = new PinItem { Name = "Browser", Target = "C:\\Apps\\chrome.exe" };
        var site = new PinItem { Name = "Site", Target = "C:\\Apps\\chrome.exe", Args = "--app-id=x", AppId = "chrome.site" };
        var windows = new[]
        {
            new AppWindow(1, "site", "C:\\Apps\\chrome.exe", "chrome.site", false),
            new AppWindow(2, "browser", "C:\\Apps\\chrome.exe", null, false)
        };
        var places = new[]
        {
            Place(browser.Identity, new Box(0, 0, 100, 100), Screen),
            Place(browser.Identity, new Box(100, 0, 100, 100), Screen),
            Place(site.Identity, new Box(200, 0, 100, 100), Screen)
        };

        var plan = WindowPlaces.Plan([site, browser], places, windows, Spots(Screen), Primary);
        var owned = WindowPlaces.Assign([browser, site], windows);

        Assert.Equal([(1L, 200), (2L, 0)], plan.Select(p => ((long)p.Handle, p.Target.X)));
        Assert.Equal(2, owned[browser.Identity].Count());
        Assert.Empty(owned[site.Identity]);
    }

    [Fact]
    public void Undo_keeps_the_restore_rectangle_of_a_maximized_window_unless_it_left_the_monitor()
    {
        var inside = new Box(50, 60, 800, 600);

        Assert.Equal(inside, WindowPlaces.Restored(Place("a", inside, Screen, maximized: true)));
        Assert.Equal(new Box(560, 240, 800, 600), WindowPlaces.Restored(Place("a", new Box(3000, 60, 800, 600), Screen, maximized: true)));
    }

    [Fact]
    public void Places_and_the_option_survive_a_save_and_load()
    {
        var preset = new Preset
        {
            Id = "work",
            Name = "Work",
            Places = [Place("contoso.app", new Box(10, 20, 300, 400), Screen, maximized: true)],
            PlaceOnEnter = true
        };

        var loaded = JsonSerializer.Deserialize<Preset>(JsonSerializer.Serialize(preset, Json.Options), Json.Options)!;

        Assert.True(loaded.PlaceOnEnter);
        var place = Assert.Single(loaded.Places!);
        Assert.Equal(new Box(10, 20, 300, 400), place.Window);
        Assert.True(place.Maximized);
        Assert.Equal(Screen, place.Monitor);
        Assert.Equal(96, place.Dpi);
    }

    [Fact]
    public void Old_files_without_places_load_unchanged()
    {
        var loaded = JsonSerializer.Deserialize<Preset>("""{"Id":"work","Name":"Work"}""", Json.Options)!;

        Assert.Null(loaded.Places);
        Assert.False(loaded.PlaceOnEnter);
    }

    [Fact]
    public void A_preset_without_places_does_not_write_them()
    {
        var json = JsonSerializer.Serialize(new Preset { Id = "work", Name = "Work" }, Json.Options);

        Assert.DoesNotContain("Places", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("PlaceOnEnter", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Loading_drops_null_and_invalid_places_and_the_excess()
    {
        var store = new PresetStore();
        Directory.CreateDirectory(store.Dir);
        var id = "places-" + Guid.NewGuid().ToString("N");
        var good = JsonSerializer.Serialize(Place("contoso.app", Screen, Screen), Json.Options);
        var many = string.Join(",", Enumerable.Repeat(good, WindowPlaces.MaxPlaces + 5));
        var path = store.NewPath(id);
        File.WriteAllText(path, "{\"Id\":\"" + id + "\",\"Name\":\"x\",\"Places\":[null,{\"Pin\":\"a\",\"Window\":null}," + many + "]}");

        var loaded = store.Load().Single(p => p.Id == id);
        File.Delete(path);

        Assert.Equal(WindowPlaces.MaxPlaces, loaded.Places!.Count);
        Assert.All(loaded.Places, p => Assert.Equal("contoso.app", p.Pin));
    }

    [Fact]
    public void Export_leaves_the_places_out()
    {
        var preset = new Preset { Name = "Work", Places = [Place("contoso.app", Screen, Screen)], PlaceOnEnter = true };

        var json = PresetShare.Export(preset);

        Assert.DoesNotContain("contoso.app", json);
        Assert.Null(PresetShare.Parse(json).Places);
    }

    [Fact]
    public void Duplicate_takes_the_places_along()
    {
        var store = new PresetStore();
        Directory.CreateDirectory(store.Dir);
        var vm = new MainViewModel(store, new TaskbarService(), Settings.Parse("{}"));
        var source = new Preset { Id = "dup", Name = "Work", Places = [Place("contoso.app", Screen, Screen)], PlaceOnEnter = true };
        vm.Presets.Add(new PresetViewModel(source, 1, _ => { }));

        vm.DuplicateCommand.Execute(vm.Presets[0]);

        var copy = vm.Presets[1].Model;
        File.Delete(copy.FilePath);
        Assert.Equal("contoso.app", Assert.Single(copy.Places!).Pin);
        Assert.True(copy.PlaceOnEnter);
    }
}
