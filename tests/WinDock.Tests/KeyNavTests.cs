using WinDock.Services;

namespace WinDock.Tests;

public class KeyNavTests
{
    static readonly string?[] Row = ["Chrome", null, "Calc", "", "Discord"];

    [Fact]
    public void Step_from_nothing_goes_to_first_and_last_stop()
    {
        Assert.Equal(0, KeyNav.Step(Row, -1, 1));
        Assert.Equal(4, KeyNav.Step(Row, -1, -1));
    }

    [Fact]
    public void Step_skips_separators()
    {
        Assert.Equal(2, KeyNav.Step(Row, 0, 1));
        Assert.Equal(0, KeyNav.Step(Row, 2, -1));
    }

    [Fact]
    public void Step_keeps_empty_names_as_stops()
    {
        Assert.Equal(3, KeyNav.Step(Row, 2, 1));
    }

    [Fact]
    public void Step_wraps_around_the_ends()
    {
        Assert.Equal(0, KeyNav.Step(Row, 4, 1));
        Assert.Equal(4, KeyNav.Step(Row, 0, -1));
    }

    [Fact]
    public void Single_stop_stays_put()
    {
        string?[] one = [null, "Só", null];
        Assert.Equal(1, KeyNav.Step(one, 1, 1));
        Assert.Equal(1, KeyNav.Step(one, 1, -1));
    }

    [Fact]
    public void No_stops_gives_nothing()
    {
        Assert.Equal(-1, KeyNav.Step([], -1, 1));
        Assert.Equal(-1, KeyNav.Step(new string?[] { null, null }, -1, 1));
        Assert.Equal(-1, KeyNav.Step(new string?[] { null, null }, 0, -1));
    }

    [Fact]
    public void Letter_goes_to_the_next_name_starting_with_it()
    {
        string?[] names = ["Alpha", null, "Beta", "Alfa"];
        Assert.Equal(0, KeyNav.Letter(names, -1, 'a'));
        Assert.Equal(3, KeyNav.Letter(names, 0, 'a'));
        Assert.Equal(0, KeyNav.Letter(names, 3, 'a'));
    }

    [Fact]
    public void Letter_ignores_case_and_accents_and_skips_separators()
    {
        string?[] names = [null, "Área", "bloco", null];
        Assert.Equal(1, KeyNav.Letter(names, -1, 'A'));
        Assert.Equal(2, KeyNav.Letter(names, 1, 'B'));
        Assert.Equal(-1, KeyNav.Letter(names, 1, 'z'));
    }

    [Fact]
    public void Next_window_visits_all_whatever_the_order_on_screen()
    {
        Assert.Equal(20, KeyNav.NextWindow([10, 30, 20], 10));
        Assert.Equal(30, KeyNav.NextWindow([20, 10, 30], 20));
        Assert.Equal(10, KeyNav.NextWindow([30, 20, 10], 30));
        Assert.Equal(0, KeyNav.NextWindow([10, 20], 99));
    }

    [Fact]
    public void Letter_skips_names_that_start_with_an_emoji_without_failing()
    {
        string?[] names = ["😀 Notas", "Notas"];
        Assert.Equal(1, KeyNav.Letter(names, -1, 'n'));
    }

    [Fact]
    public void Letter_on_empty_names_finds_nothing()
    {
        Assert.Equal(-1, KeyNav.Letter([], -1, 'a'));
        Assert.Equal(-1, KeyNav.Letter(new string?[] { "", null }, -1, 'a'));
    }
}
