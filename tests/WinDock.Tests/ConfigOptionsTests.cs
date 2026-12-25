using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Media;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class ConfigOptionsTests
{
    static string View(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "WinDock", "Views", name));

    [Fact]
    public void Null_lists_in_settings_file_load_as_empty()
    {
        var settings = Settings.Parse("""{ "alwaysPinned": null, "favoriteOutputs": null, "folderSeen": null, "dock": { "screenEnvironments": null } }""");

        Assert.NotNull(settings.AlwaysPinned);
        Assert.NotNull(settings.FavoriteOutputs);
        Assert.NotNull(settings.FolderSeen);
        Assert.NotNull(settings.Dock.ScreenEnvironments);
    }

    [Fact]
    public void Option_typed_beyond_the_range_is_clamped_not_reverted()
    {
        var spec = new WidgetSpec { Kind = WidgetSpec.Timer };
        var option = WidgetOptions.All.First(o => o.Kind == WidgetSpec.Timer && o.Key == WidgetSpec.MinutesKey);
        var row = new OptionRow(option, spec, () => { });

        row.Value = "99999999999";
        Assert.Equal(180, spec.Minutes);

        row.Value = "-99999999999";
        Assert.Equal(1, spec.Minutes);

        row.Value = "abc";
        Assert.Equal(1, spec.Minutes);
    }

    [Fact]
    public void Toggling_a_widget_keeps_kinds_this_version_does_not_know()
    {
        var preset = new Preset { Widgets = [new WidgetSpec { Kind = "future" }, new WidgetSpec { Kind = WidgetSpec.Clock }] };
        var env = new PresetViewModel(preset, 1, _ => { });

        env.Widgets.Single(w => w.Kind == WidgetSpec.Water).IsOn = true;

        Assert.Contains(preset.Widgets!, s => s.Kind == "future");
    }

    [Fact]
    public void Unknown_day_names_are_skipped_instead_of_throwing()
    {
        Assert.True(DaySet.Parse("Mon-Fri,Segunda").SetEquals([DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday]));

        var slot = new SlotViewModel(new Slot { Days = "Segunda" }, new SolidColorBrush(Colors.Orange), () => { }, _ => { });
        Assert.All(slot.Days, d => Assert.False(d.IsOn));
    }

    [Fact]
    public void Preset_file_with_null_lists_and_elements_loads_into_the_config_screen()
    {
        var store = new PresetStore();
        Directory.CreateDirectory(store.Dir);
        var bare = Path.Combine(store.Dir, "90-null-lists.json");
        var fields = Path.Combine(store.Dir, "92-null-fields.json");
        var holes = Path.Combine(store.Dir, "91-null-elements.json");
        try
        {
            File.WriteAllText(bare, """{ "id": "null-lists", "items": null, "schedule": null, "widgets": null }""");
            File.WriteAllText(holes, """{ "id": "null-elements", "items": [null], "schedule": [null], "widgets": [null, { "kind": null }] }""");
            File.WriteAllText(fields, """{ "id": null, "name": null, "glyph": null, "accent": "orangeish", "triggers": [null], "items": [{ "name": null, "target": null }] }""");

            var loaded = store.Load().Where(p => p.Id is "null-lists" or "null-elements" or "92-null-fields").ToList();

            Assert.Equal(3, loaded.Count);
            foreach (var preset in loaded)
            {
                var env = new PresetViewModel(preset, 1, _ => { });
                Assert.Equal(preset.Id == "92-null-fields" ? 1 : 0, env.Pins.Count);
                Assert.Equal(new Preset().Accent, preset.Accent);
                Assert.Empty(env.Slots);
                Assert.DoesNotContain(preset.ShownWidgets, w => w is null);
            }
        }
        finally
        {
            File.Delete(bare);
            File.Delete(holes);
            File.Delete(fields);
        }
    }

    [Fact]
    public void Slot_that_starts_and_ends_at_the_same_time_lasts_the_whole_day()
    {
        var midnight = new Slot { Days = "Mon", Start = "00:00", End = "00:00" };
        Assert.True(midnight.Contains(new DateTime(2026, 1, 5, 0, 0, 0)));
        Assert.True(midnight.Contains(new DateTime(2026, 1, 5, 23, 59, 0)));
        Assert.False(midnight.Contains(new DateTime(2026, 1, 6, 0, 0, 0)));

        var morning = new Slot { Days = "Mon", Start = "08:00", End = "08:00" };
        Assert.False(morning.Contains(new DateTime(2026, 1, 5, 7, 59, 0)));
        Assert.True(morning.Contains(new DateTime(2026, 1, 6, 7, 59, 0)));
        Assert.False(morning.Contains(new DateTime(2026, 1, 6, 8, 0, 0)));
    }

    [Theory]
    [InlineData("""{ "days": null }""")]
    [InlineData("""{ "start": null }""")]
    [InlineData("""{ "end": null }""")]
    [InlineData("""{ "start": "9am" }""")]
    [InlineData("""{ "end": "soon:later" }""")]
    public void Unreadable_saved_slot_never_matches_instead_of_throwing(string json)
    {
        var slot = System.Text.Json.JsonSerializer.Deserialize<Slot>(json, Json.Options)!;

        Assert.False(slot.Contains(new DateTime(2026, 1, 5, 12, 0, 0)));
        var row = new SlotViewModel(slot, new SolidColorBrush(Colors.Orange), () => { }, _ => { });
        Assert.NotNull(row.Start);
        Assert.NotNull(row.End);
    }

    [Fact]
    public void Config_sliders_and_combo_boxes_have_accessible_names()
    {
        var tags = Regex.Matches(View("ConfigWindow.xaml"), @"<(Slider|ComboBox)(\s[^>]*)?>").Select(m => m.Value).ToList();

        Assert.NotEmpty(tags);
        Assert.All(tags, t => Assert.Contains("AutomationProperties.Name=", t));
    }

    [Fact]
    public void Widget_option_text_boxes_and_combo_boxes_have_accessible_names()
    {
        var tags = Regex.Matches(View("WidgetSettingsView.xaml"), @"<(TextBox|ComboBox)(\s[^>]*)?>").Select(m => m.Value).ToList();

        Assert.NotEmpty(tags);
        Assert.All(tags, t => Assert.Contains("AutomationProperties.Name=", t));
    }
}
