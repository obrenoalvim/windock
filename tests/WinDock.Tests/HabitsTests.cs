using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class HabitsTests
{
    static readonly DateOnly Today = new(2026, 12, 23);

    static HashSet<DateOnly> On(DateOnly today, params int[] back) => back.Select(d => today.AddDays(-d)).ToHashSet();

    [Fact]
    public void Saved_habits_come_back_with_their_days_and_names_with_separators_survive()
    {
        var items = new List<Habit> { new("Ler | livros", On(Today, 0, 1)), new("Água\nfria", On(Today, 3)) };
        var back = Habits.Parse(Habits.Format(items), Today);
        Assert.Equal(2, back.Count);
        Assert.Equal("Ler | livros", back[0].Name);
        Assert.True(back[0].Done.SetEquals(items[0].Done));
        Assert.Equal("Água fria", back[1].Name);
        Assert.True(back[1].Done.SetEquals(items[1].Done));
    }

    [Fact]
    public void A_broken_line_or_a_broken_day_is_skipped_and_the_rest_still_loads()
    {
        var back = Habits.Parse("sem separador\n|2026-12-22\nLer|2026-13-40,2026-12-22,lixo\nBeber|2026-12-23", Today);
        Assert.Equal(new[] { "Ler", "Beber" }, back.Select(h => h.Name));
        Assert.Equal(new DateOnly(2026, 12, 22), Assert.Single(back[0].Done));
    }

    [Fact]
    public void Days_older_than_the_60_before_today_are_dropped()
    {
        var back = Habits.Parse("Ler|2026-10-23,2026-10-24", Today);
        Assert.Equal(new DateOnly(2026, 10, 24), Assert.Single(back[0].Done));
    }

    [Fact]
    public void Days_marked_ahead_of_a_clock_set_back_survive_a_save()
    {
        const string saved = "Ler|2026-12-23,2026-12-24,2026-12-25";
        Assert.Equal(saved, Habits.Format(Habits.Parse(saved, Today)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void A_long_saved_streak_does_not_shrink_while_today_is_still_open(int newest)
    {
        var done = On(Today, Enumerable.Range(newest, 70).ToArray());
        var back = Habits.Parse(Habits.Format([new Habit("Ler", done)]), Today);
        Assert.Equal(Habits.Window, Habits.Streak(back[0].Done, Today));
    }

    [Fact]
    public void Names_are_cut_to_40_characters_and_there_are_at_most_10_habits()
    {
        var lines = Enumerable.Range(0, 12).Select(i => $"{new string('x', 50)}{i}|");
        var back = Habits.Parse(string.Join('\n', lines), Today);
        Assert.Equal(Habits.Max, back.Count);
        Assert.All(back, h => Assert.Equal(Habits.MaxName, h.Name.Length));
    }

    [Fact]
    public void Streak_counts_back_from_today_or_from_yesterday_while_today_is_still_open()
    {
        Assert.Equal(3, Habits.Streak(On(Today, 0, 1, 2), Today));
        Assert.Equal(2, Habits.Streak(On(Today, 1, 2), Today));
        Assert.Equal(1, Habits.Streak(On(Today, 0, 2), Today));
        Assert.Equal(0, Habits.Streak(On(Today, 3), Today));
    }

    [Fact]
    public void Streak_crosses_month_and_year()
    {
        var day = new DateOnly(2027, 1, 2);
        Assert.Equal(3, Habits.Streak(On(day, 0, 1, 2), day));
    }

    [Fact]
    public void Streak_stops_at_the_window_limit()
    {
        Assert.Equal(Habits.Window, Habits.Streak(On(Today, Enumerable.Range(0, 70).ToArray()), Today));
    }

    [Fact]
    public void Toggle_marks_a_day_and_unmarks_it_again()
    {
        var habit = new Habit("Água", []);
        Habits.Toggle(habit, Today);
        Assert.Contains(Today, habit.Done);
        Habits.Toggle(habit, Today);
        Assert.Empty(habit.Done);
    }

    [Fact]
    public void The_tile_turns_the_day_at_midnight_and_tells_the_open_panel()
    {
        var text = Habits.Format([new Habit("Água", On(Today, 1))]);
        var tile = new HabitWidget("h", new WidgetSpec { Kind = WidgetSpec.Habits, Text = text });
        tile.Tick(Today.ToDateTime(new TimeOnly(23, 59)));
        var turned = 0;
        tile.Changed += () => turned++;
        tile.Tick(Today.AddDays(1).ToDateTime(TimeOnly.MinValue));
        Assert.Equal(1, turned);
        Assert.Equal("0/1", tile.Face!.Value);
        Assert.Equal(Loc.F("habitsMissing", "Água"), tile.Tip);
    }

    [Fact]
    public void The_tip_names_three_missing_habits_and_counts_the_rest()
    {
        var text = Habits.Format(new[] { "A", "B", "C", "D", "E" }.Select(n => new Habit(n, [])));
        var tile = new HabitWidget("h", new WidgetSpec { Kind = WidgetSpec.Habits, Text = text });
        tile.Tick(Today.ToDateTime(new TimeOnly(10, 0)));
        Assert.Equal(Loc.F("habitsMissing", $"A, B, C {Loc.F("habitsMore", 2)}"), tile.Tip);
    }
}
