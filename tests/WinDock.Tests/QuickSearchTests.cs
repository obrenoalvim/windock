using WinDock.Services;

namespace WinDock.Tests;

public class QuickSearchTests
{
    static QuickSearch.Candidate<string> C(string name, string kind = "App") =>
        new(name, name, QuickSearch.KeyOf(kind, name));

    [Fact]
    public void Fold_drops_accents_and_case()
    {
        Assert.Equal("musica c", QuickSearch.Fold("  Música Ç"));
    }

    [Fact]
    public void Score_orders_start_then_word_then_initials_then_middle()
    {
        const string name = "Visual Studio Code";
        Assert.Equal(0, QuickSearch.Score(name, "vis"));
        Assert.Equal(1, QuickSearch.Score(name, "studio"));
        Assert.Equal(2, QuickSearch.Score(name, "vsc"));
        Assert.Equal(3, QuickSearch.Score(name, "ual"));
        Assert.Null(QuickSearch.Score(name, "xyz"));
    }

    [Theory]
    [InlineData("2+2", true)]
    [InlineData("10% * 3", true)]
    [InlineData("7", false)]
    [InlineData("2 048", false)]
    [InlineData("1.000,5", false)]
    [InlineData("", false)]
    public void A_lone_number_is_a_name_and_not_a_sum(string query, bool expected)
    {
        Assert.Equal(expected, QuickSearch.IsSum(query));
    }

    [Fact]
    public void Accent_and_case_do_not_matter()
    {
        var found = QuickSearch.Rank([C("Música")], new Dictionary<string, int>(), "MUSICA");
        Assert.Single(found);
    }

    [Fact]
    public void Initials_find_the_program()
    {
        var found = QuickSearch.Rank([C("Visual Studio Code"), C("Calculadora")], new Dictionary<string, int>(), "vsc");
        Assert.Equal("Visual Studio Code", Assert.Single(found).Name);
    }

    [Fact]
    public void Within_the_same_score_the_most_opened_comes_first()
    {
        var uses = new Dictionary<string, int> { [QuickSearch.KeyOf("App", "Zeta")] = 5 };
        var found = QuickSearch.Rank([C("Alfa"), C("Zeta")], uses, "");
        Assert.Equal(["Zeta", "Alfa"], found.Select(c => c.Name));
    }

    [Fact]
    public void A_better_score_beats_more_uses()
    {
        var uses = new Dictionary<string, int> { [QuickSearch.KeyOf("App", "Visual Studio Code")] = 99 };
        var found = QuickSearch.Rank([C("Visual Studio Code"), C("Meio do nome vsc")], uses, "vsc");
        Assert.Equal("Meio do nome vsc", found[0].Name);
    }

    [Fact]
    public void At_most_eight_results()
    {
        var many = Enumerable.Range(0, 20).Select(i => C("App " + i)).ToList();
        Assert.Equal(QuickSearch.Max, QuickSearch.Rank(many, new Dictionary<string, int>(), "app").Count);
    }

    [Fact]
    public void A_missing_usage_file_is_empty_and_is_not_logged()
    {
        var name = Guid.NewGuid().ToString("N");

        Assert.Empty(QuickSearchUsage.Load(Path.Combine(Path.GetTempPath(), name, "quick-search.json")));

        var log = Path.Combine(WinDock.Models.Settings.Dir, "error.log");
        Assert.False(File.Exists(log) && File.ReadAllText(log).Contains(name));
    }

    [Fact]
    public void Usage_is_counted_and_read_back()
    {
        var key = QuickSearch.KeyOf("Teste", Guid.NewGuid().ToString("N"));
        QuickSearchUsage.Count(key);
        QuickSearchUsage.Count(key);
        Assert.Equal(2, QuickSearchUsage.Load()[key]);
    }

    [Fact]
    public void Texts_are_never_counted_so_their_content_stays_out_of_the_file()
    {
        var secret = "segredo-" + Guid.NewGuid().ToString("N");
        var key = QuickSearch.KeyOf(QuickSearch.TextKind, secret);
        QuickSearchUsage.Count(key);
        Assert.False(QuickSearchUsage.Load().ContainsKey(key));
        var file = Path.Combine(WinDock.Models.Settings.Dir, "quick-search.json");
        Assert.False(File.Exists(file) && File.ReadAllText(file).Contains(secret));
    }

    [Fact]
    public void A_window_that_closed_before_enter_is_not_focused()
    {
        var focused = new List<nint>();
        WindowTracker.Activate(1, _ => false, focused.Add);
        Assert.Empty(focused);
        WindowTracker.Activate(2, _ => true, focused.Add);
        Assert.Equal([(nint)2], focused);
    }
}
