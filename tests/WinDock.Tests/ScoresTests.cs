using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

public class ScoresTests
{
    static string Label(int number) => $"Jogador {number}";

    static ScoreItem P(string name, int points) => new(name, points);

    static ScoreWidget Widget(params ScoreItem[] items) => new("s", new WidgetSpec { Kind = WidgetSpec.Score, Text = Scores.Format(items) });

    [Fact]
    public void Points_move_by_the_step_and_stop_at_the_limit()
    {
        var items = Scores.Shift(Scores.Start(Label), 0, 5);
        Assert.Equal(5, items[0].Points);
        Assert.Equal(Scores.Limit, Scores.Shift(items, 0, 100_000)[0].Points);
        Assert.Equal(-Scores.Limit, Scores.Shift(items, 0, -100_000)[0].Points);
    }

    [Fact]
    public void Steps_cycle_one_five_ten_and_unknown_values_fall_back_to_one()
    {
        Assert.Equal(new[] { 5, 10, 1 }, new[] { Scores.Next(1), Scores.Next(5), Scores.Next(10) });
        Assert.Equal(1, Scores.Stepped(7));
    }

    [Fact]
    public void Undo_brings_back_the_points_after_zeroing_and_keeps_the_names()
    {
        var widget = Widget(P("Ana", 7), P("Bia", 3));
        widget.Zero();
        Assert.Equal(new[] { 0, 0 }, widget.Items.Select(p => p.Points));
        widget.Undo();
        Assert.Equal(new[] { 7, 3 }, widget.Items.Select(p => p.Points));
        Assert.Equal(new[] { "Ana", "Bia" }, widget.Items.Select(p => p.Name));
        Assert.False(widget.CanUndo);
    }

    [Fact]
    public void A_rename_keeps_the_undo_and_the_new_name()
    {
        var widget = Widget(P("Ana", 7), P("Bia", 3));
        widget.Nudge(0, 1);
        widget.Rename(1, "Beatriz");
        widget.Undo();
        Assert.Equal(new[] { P("Ana", 7), P("Beatriz", 3) }, widget.Items);
    }

    [Fact]
    public void Undo_in_one_screen_does_not_erase_a_change_made_in_the_other()
    {
        var spec = new WidgetSpec { Kind = WidgetSpec.Score, Text = Scores.Format([P("Ana", 0), P("Bia", 0)]) };
        var first = new ScoreWidget("s1", spec);
        var second = new ScoreWidget("s2", spec);
        first.Nudge(0, 1);
        second.Nudge(1, 1);
        first.Undo();
        Assert.Equal(new[] { 0, 1 }, first.Items.Select(p => p.Points));
    }

    [Fact]
    public void Undo_after_a_rename_keeps_the_points_given_in_the_other_screen()
    {
        var spec = new WidgetSpec { Kind = WidgetSpec.Score, Text = Scores.Format([P("Ana", 0), P("Bia", 0)]) };
        var first = new ScoreWidget("s1", spec);
        var second = new ScoreWidget("s2", spec);
        first.Nudge(0, 1);
        second.Nudge(1, 1);
        first.Rename(0, "Lia");
        first.Undo();
        Assert.Equal(new[] { P("Lia", 0), P("Bia", 1) }, first.Items);
    }

    [Fact]
    public void A_name_cut_inside_an_emoji_keeps_only_whole_characters()
    {
        Assert.Equal(new string('a', 19), Scores.Clean(new string('a', 19) + "😀"));
    }

    [Fact]
    public void Leader_is_the_only_top_score_and_a_tie_marks_nobody()
    {
        Assert.Equal<int?>(0, Scores.Leader([P("A", 5), P("B", 3)]));
        Assert.Equal<int?>(2, Scores.Leader([P("A", 0), P("B", 0), P("C", 7)]));
        Assert.Null(Scores.Leader([P("A", 5), P("B", 5)]));
        Assert.Null(Scores.Leader([P("A", 0), P("B", 0)]));
    }

    [Fact]
    public void Best_takes_the_two_highest_even_with_three_digits_and_negatives()
    {
        Assert.Equal((120, 95), Scores.Best([P("A", 7), P("B", 120), P("C", 95)]));
        Assert.Equal((-5, -9), Scores.Best([P("A", -9), P("B", -5)]));
    }

    [Fact]
    public void Dock_face_shows_the_two_highest_scores()
    {
        var widget = Widget(P("Ana", 120), P("Bia", 95), P("Caio", 7));
        widget.Tick(DateTime.Now);
        Assert.Equal("120", widget.Face!.Value);
        Assert.Equal("95", widget.Face.Caption);
    }

    [Fact]
    public void Add_stops_at_six_and_default_names_never_repeat()
    {
        var items = Scores.Start(Label);
        for (var i = 0; i < 6; i++) items = Scores.Add(items, Label);
        Assert.Equal(Scores.MaxPlayers, items.Count);
        Assert.Equal(items.Count, items.Select(p => p.Name).Distinct().Count());
        Assert.Equal("Jogador 3", Scores.Add(Scores.Start(Label), Label)[2].Name);
    }

    [Fact]
    public void Remove_keeps_two_players_and_a_blank_name_takes_a_free_default()
    {
        var two = Scores.Start(Label);
        Assert.Equal(two, Scores.Remove(two, 0));
        Assert.Equal(2, Scores.Remove(Scores.Add(two, Label), 2).Count);
        var renamed = Scores.Rename([P("Ana", 0), P("Bia", 0)], 0, "   ", Label);
        Assert.Equal(new[] { "Jogador 1", "Bia" }, renamed.Select(p => p.Name));
    }

    [Theory]
    [InlineData("não é json")]
    [InlineData("[1, 2]")]
    [InlineData("{\"x\":1}")]
    [InlineData(null)]
    public void Unreadable_or_missing_text_starts_with_two_players(string? text)
    {
        List<ScoreItem> expected = [P("Jogador 1", 0), P("Jogador 2", 0)];
        Assert.Equal(expected, Scores.Parse(text, Label));
    }

    [Fact]
    public void Names_and_points_survive_a_save_and_load_and_blank_names_come_back_as_defaults()
    {
        var back = Scores.Parse(Scores.Format([P("Ana", 12), P("", 99_999)]), Label);
        List<ScoreItem> expected = [P("Ana", 12), P("Jogador 1", Scores.Limit)];
        Assert.Equal(expected, back);
    }
}
