using System.Text.RegularExpressions;
using WinDock.Models;
using WinDock.Services;

namespace WinDock.Tests;

[CollectionDefinition("Language", DisableParallelization = true)]
public class LanguageCollection;

[Collection("Language")]
public class LocTests
{
    [Fact]
    public void English_is_the_default_language()
    {
        Assert.Equal(Loc.English, Loc.Instance.Language);
        Assert.Equal("Apply", Loc.T("apply"));
    }

    [Fact]
    public void Switching_language_changes_the_text_and_notifies_bindings()
    {
        var notified = 0;
        void Handler(object? s, System.ComponentModel.PropertyChangedEventArgs e) => notified++;
        Loc.Instance.PropertyChanged += Handler;
        try
        {
            Loc.Instance.Set(Loc.Portuguese);
            Assert.Equal("Aplicar", Loc.T("apply"));
            Assert.Equal("pt-BR", Loc.Instance.Culture.Name);
            Assert.Equal(1, notified);

            Loc.Instance.Set(Loc.Portuguese);
            Assert.Equal(1, notified);
        }
        finally
        {
            Loc.Instance.PropertyChanged -= Handler;
            Loc.Instance.Set(Loc.English);
        }
    }

    [Fact]
    public void Every_key_has_both_languages_with_the_same_placeholders()
    {
        foreach (var key in Loc.Keys)
        {
            Loc.Instance.Set(Loc.English);
            var en = Loc.T(key);
            Loc.Instance.Set(Loc.Portuguese);
            var pt = Loc.T(key);
            Loc.Instance.Set(Loc.English);

            Assert.False(string.IsNullOrWhiteSpace(en), key);
            Assert.False(string.IsNullOrWhiteSpace(pt), key);
            Assert.Equal(Placeholders(en), Placeholders(pt));
        }
    }

    [Fact]
    public void Crash_notice_names_the_report_action_in_both_languages()
    {
        try
        {
            foreach (var language in new[] { Loc.English, Loc.Portuguese })
            {
                Loc.Instance.Set(language);
                Assert.Contains(Loc.T("reportProblem"), Loc.F("crashNotice", Loc.T("reportProblem")));
            }
        }
        finally
        {
            Loc.Instance.Set(Loc.English);
        }
    }

    [Fact]
    public void Every_dock_theme_has_an_english_and_a_portuguese_name()
    {
        try
        {
            foreach (var language in new[] { Loc.English, Loc.Portuguese })
            {
                Loc.Instance.Set(language);
                foreach (var theme in DockTheme.All)
                {
                    var key = "theme" + char.ToUpperInvariant(theme.Id[0]) + theme.Id[1..];
                    Assert.NotEqual(key, Loc.T(key));
                }
            }
        }
        finally
        {
            Loc.Instance.Set(Loc.English);
        }
    }

    [Fact]
    public void Unknown_key_falls_back_to_the_key_itself()
    {
        Assert.Equal("missing.key", Loc.T("missing.key"));
    }

    static string Placeholders(string text) =>
        string.Join(',', Regex.Matches(text, @"\{\d+\}").Select(m => m.Value).Order());
}
