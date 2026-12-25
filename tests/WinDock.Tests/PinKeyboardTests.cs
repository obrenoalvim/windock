using System.IO;
using System.Text.RegularExpressions;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class PinKeyboardTests
{
    static string ConfigXaml => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "WinDock", "Views", "ConfigWindow.xaml"));

    [Theory]
    [InlineData(0, -1, 3, -1)]
    [InlineData(0, 1, 3, 1)]
    [InlineData(1, 1, 3, 2)]
    [InlineData(2, 1, 3, -1)]
    [InlineData(-1, 1, 3, -1)]
    public void Neighbor_stays_inside_the_list(int index, int delta, int count, int expected) =>
        Assert.Equal(expected, PresetViewModel.Neighbor(index, delta, count));

    [Theory]
    [InlineData(0, 1, -1)]
    [InlineData(0, 3, 0)]
    [InlineData(1, 3, 1)]
    [InlineData(2, 3, 1)]
    public void Focus_after_remove_goes_to_the_neighbor_or_nowhere(int index, int count, int expected) =>
        Assert.Equal(expected, PresetViewModel.FocusAfterRemove(index, count));

    [Fact]
    public void Accessible_name_says_the_place_in_the_list_in_both_languages()
    {
        try
        {
            Loc.Instance.Set(Loc.Portuguese);
            var env = new PresetViewModel(new Preset { Items = [new PinItem { Name = "A" }, new PinItem { Separator = true }, new PinItem { Name = "C" }] }, 1, _ => { });
            Assert.Equal("Separador, 2 de 3", env.Pins[1].AutomationName);

            Loc.Instance.Set(Loc.English);
            Assert.Equal("Separator, 2 of 3", env.Pins[1].AutomationName);
        }
        finally
        {
            Loc.Instance.Set(Loc.English);
        }
    }

    [Fact]
    public void Accessible_name_follows_removals_and_moves()
    {
        var env = new PresetViewModel(new Preset { Items = [new PinItem { Name = "A" }, new PinItem { Separator = true }, new PinItem { Name = "C" }] }, 1, _ => { });
        env.Pins[0].RemoveCommand.Execute(null);
        Assert.Equal(2, env.Pins.Count);
        Assert.Equal("Separator, 1 of 2", env.Pins[0].AutomationName);

        env.DropPin(env.Pins[1], 0);
        Assert.EndsWith(", 1 of 2", env.Pins[0].AutomationName);
        Assert.Equal("Separator, 2 of 2", env.Pins[1].AutomationName);
    }

    [Fact]
    public void Pin_cards_take_focus_and_expose_a_named_element_to_the_screen_reader()
    {
        var label = Regex.Match(ConfigXaml, @"<Label x:Name=""Pin""[^>]*>").Value;

        Assert.Contains(@"Focusable=""True""", label);
        Assert.Contains(@"IsTabStop=""True""", label);
        Assert.Contains(@"AutomationProperties.Name=""{Binding AutomationName}""", label);
    }

    [Fact]
    public void Pin_lists_are_a_single_tab_stop_and_the_add_buttons_take_focus()
    {
        var lists = Regex.Matches(ConfigXaml, @"<ItemsControl ItemsSource=""\{Binding Pins\}""[^>]*>").Select(m => m.Value).ToList();

        Assert.Equal(2, lists.Count);
        Assert.All(lists, t => Assert.Contains(@"KeyboardNavigation.TabNavigation=""Once""", t));
        Assert.Equal(2, Regex.Matches(ConfigXaml, @"Tag=""pinAdd"" Focusable=""True""").Count);
    }
}
