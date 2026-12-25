using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class WidgetSearchTests
{
    [Fact]
    public void Every_widget_kind_has_a_short_description_in_both_languages()
    {
        try
        {
            foreach (var language in new[] { Loc.English, Loc.Portuguese })
            {
                Loc.Instance.Set(language);
                foreach (var kind in WidgetSpec.Kinds)
                {
                    var key = "widgetDesc_" + kind;
                    var text = Loc.T(key);
                    Assert.NotEqual(key, text);
                    Assert.True(text.Length <= 90, key);
                }
            }
        }
        finally
        {
            Loc.Instance.Set(Loc.English);
        }
    }

    [Fact]
    public void Search_ignores_case_and_accents()
    {
        Assert.True(PresetViewModel.Matches("AGUA", "Água"));
        Assert.True(PresetViewModel.Matches("agua", "Água"));
        Assert.True(PresetViewModel.Matches("", "Água"));
        Assert.False(PresetViewModel.Matches("lua", "Água"));
    }

    [Fact]
    public void Search_finds_a_widget_by_its_description()
    {
        try
        {
            Loc.Instance.Set(Loc.Portuguese);
            var env = new PresetViewModel(new Preset(), 1, _ => { });
            env.WidgetQuery = "copos";

            Assert.True(Visible(env, WidgetSpec.Water));
            Assert.False(Visible(env, WidgetSpec.Clock));
        }
        finally
        {
            Loc.Instance.Set(Loc.English);
        }
    }

    [Fact]
    public void Group_without_matches_is_hidden_and_clearing_brings_everything_back()
    {
        var env = new PresetViewModel(new Preset(), 1, _ => { });
        var time = env.WidgetGroups.Single(g => g.Items.Any(w => w.Kind == WidgetSpec.Clock));

        env.WidgetQuery = "zzzz";
        Assert.False(time.Visible);
        Assert.True(env.NoWidgetFound);

        env.WidgetQuery = "";
        Assert.True(time.Visible);
        Assert.True(Visible(env, WidgetSpec.Clock));
        Assert.False(env.NoWidgetFound);
        Assert.True(env.NoWidgetQuery);
    }

    [Fact]
    public void Filtering_does_not_change_which_widgets_are_on()
    {
        var env = new PresetViewModel(new Preset { Widgets = [new WidgetSpec { Kind = WidgetSpec.Water }] }, 1, _ => { });
        var on = env.Widgets.Where(w => w.IsOn).Select(w => w.Kind).ToList();

        env.WidgetQuery = "zzzz";

        Assert.Equal(on, env.Widgets.Where(w => w.IsOn).Select(w => w.Kind));
        Assert.Contains(WidgetSpec.Water, on);
    }

    static bool Visible(PresetViewModel env, string kind) => env.Widgets.Single(w => w.Kind == kind).Visible;
}
