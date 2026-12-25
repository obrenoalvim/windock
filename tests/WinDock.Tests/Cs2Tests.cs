using WinDock.Services;

namespace WinDock.Tests;

public class Cs2Tests
{
    static readonly DateTime Now = new(2026, 11, 24, 20, 0, 0);

    static string Payload(string bomb, string phase, string ends, string team = "CT", bool kit = true, string token = Cs2Gsi.Token) => $$$"""
        {"auth":{"token":"{{{token}}}"},"round":{"phase":"live","bomb":"{{{bomb}}}"},
         "phase_countdowns":{"phase":"{{{phase}}}","phase_ends_in":"{{{ends}}}"},
         "player":{"team":"{{{team}}}","state":{"defusekit":{{{kit.ToString().ToLowerInvariant()}}} } } }
        """;

    static Cs2Bomb Planted(string ends, string team = "CT", bool kit = true) =>
        Cs2Gsi.Read(Payload("planted", "bomb", ends, team, kit), Now, null, out _)!;

    [Theory]
    [InlineData("38.5", 0, Cs2Verdict.Free)]
    [InlineData("38.5", 28, Cs2Verdict.Free)]
    [InlineData("38.5", 29, Cs2Verdict.KitOnly)]
    [InlineData("38.5", 33, Cs2Verdict.KitOnly)]
    [InlineData("38.5", 34, Cs2Verdict.Late)]
    [InlineData("38.5", 39, Cs2Verdict.Late)]
    public void The_bomb_time_alone_picks_the_tier(string ends, int elapsed, Cs2Verdict expected)
    {
        Assert.Equal(expected, Planted(ends).Verdict(Now.AddSeconds(elapsed)));
    }

    [Fact]
    public void The_tier_does_not_depend_on_who_is_playing()
    {
        Assert.Equal(Cs2Verdict.Free, Planted("30", team: "T").Verdict(Now));
        Assert.Equal(Cs2Verdict.KitOnly, Planted("8", kit: false).Verdict(Now));
        Assert.True(Planted("8", kit: false).WithoutKit);
        Assert.False(Planted("8", team: "T", kit: false).WithoutKit);
        Assert.False(Planted("8", kit: true).WithoutKit);
    }

    [Fact]
    public void The_deadline_counts_down_to_the_next_tier()
    {
        var bomb = Planted("30");
        Assert.Equal(20, bomb.Deadline(Now), 6);
        Assert.Equal(5, bomb.Deadline(Now.AddSeconds(25)), 6);
        Assert.Equal(3, bomb.Deadline(Now.AddSeconds(27)), 6);
        Assert.Equal(2, bomb.Deadline(Now.AddSeconds(28)), 6);
    }

    [Fact]
    public void Defusing_keeps_the_fuse_and_says_whether_it_finishes_first()
    {
        var planted = Planted("20");
        var later = Now.AddSeconds(10);
        var wins = Cs2Gsi.Read(Payload("planted", "defuse", "4"), later, planted, out _)!;
        Assert.Equal(planted.BlowAt, wins.BlowAt);
        Assert.Equal(Cs2Verdict.Defusing, wins.Verdict(later));
        Assert.Equal(6, wins.Margin, 6);
        var loses = Cs2Gsi.Read(Payload("planted", "defuse", "12"), later, planted, out _)!;
        Assert.Equal(Cs2Verdict.Lost, loses.Verdict(later));
        Assert.Equal(-2, loses.Margin, 6);
    }

    [Fact]
    public void The_slack_is_written_with_a_sign()
    {
        Assert.Equal("+2s", Cs2Bomb.Signed(2.9));
        Assert.Equal("−3s", Cs2Bomb.Signed(-2.1));
    }

    [Fact]
    public void The_match_line_reads_map_round_and_score()
    {
        var match = Cs2Gsi.ReadMatch("""{"map":{"name":"de_mirage","round":7,"team_ct":{"score":4},"team_t":{"score":3}}}""");
        Assert.Equal(new Cs2Match("de_mirage", 7, 4, 3), match);
        Assert.Null(Cs2Gsi.ReadMatch("""{"player":{"activity":"menu"}}"""));
    }

    [Theory]
    [InlineData("exploded")]
    [InlineData("defused")]
    [InlineData("")]
    public void The_bomb_goes_away_when_it_is_not_planted(string state)
    {
        var planted = Planted("20");
        Assert.Null(Cs2Gsi.Read(Payload(state, "over", "0"), Now, planted, out _));
    }

    [Fact]
    public void A_payload_without_the_token_or_with_broken_json_changes_nothing()
    {
        var planted = Planted("20");
        Assert.Same(planted, Cs2Gsi.Read(Payload("exploded", "over", "0", token: "other"), Now, planted, out _));
        Assert.Same(planted, Cs2Gsi.Read("{not json", Now, planted, out _));
    }

    [Fact]
    public void The_widget_stays_while_the_game_keeps_talking_and_goes_after_silence()
    {
        var gsi = new Cs2Gsi();
        gsi.Apply(Payload("", "freezetime", "15"), Now);
        Assert.True(gsi.Present);
        Assert.Null(gsi.Bomb);
        gsi.Expire(Now.AddSeconds(29));
        Assert.True(gsi.Present);
        gsi.Apply(Payload("", "live", "100", token: "other"), Now.AddSeconds(31));
        Assert.False(gsi.Present);
        gsi.Apply(Payload("planted", "bomb", "40"), Now.AddSeconds(40));
        Assert.NotNull(gsi.Bomb);
        Assert.True(gsi.Present);
    }

    [Fact]
    public void A_planted_bomb_is_dropped_when_the_game_goes_silent()
    {
        var gsi = new Cs2Gsi();
        gsi.Apply(Payload("planted", "bomb", "30"), Now);
        gsi.Expire(Now.AddSeconds(10));
        Assert.NotNull(gsi.Bomb);
        gsi.Expire(Now.AddSeconds(31));
        Assert.Null(gsi.Bomb);
        Assert.False(gsi.Present);
    }

    [Fact]
    public void The_cfg_points_at_the_local_port_with_the_token()
    {
        Assert.Contains($"http://127.0.0.1:{Cs2Gsi.Port}", Cs2Gsi.Config);
        Assert.Contains(Cs2Gsi.Token, Cs2Gsi.Config);
    }
}
