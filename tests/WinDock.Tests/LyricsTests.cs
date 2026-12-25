using System.Net;
using System.Text;
using WinDock.Services;

namespace WinDock.Tests;

public class LyricsTests
{
    const string Api = "https://lrclib.net/api";

    sealed class Routes(Func<string, Task<HttpResponseMessage>> answer) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];
        public string? Agent { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.PathAndQuery;
            Asked.Add(path);
            Agent = request.Headers.UserAgent.ToString();
            return answer(path);
        }
    }

    static Routes Serve(Func<string, HttpResponseMessage> answer) => new(path => Task.FromResult(answer(path)));

    static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    static HttpResponseMessage Missing() => new(HttpStatusCode.NotFound);

    [Fact]
    public void Lrc_reads_several_tags_fractions_and_metadata_and_sorts_by_time()
    {
        var lines = Lyrics.Parse("[ar:Artista]\n[00:12.34][00:40.5]Refrão\n[00:01.345]Início\n[00:05.00]Meio");

        Assert.Equal(new[] { 1.345, 5.0, 12.34, 40.5 }, lines.Select(l => Math.Round(l.Seconds!.Value, 3)));
        Assert.Equal(new[] { "Início", "Meio", "Refrão", "Refrão" }, lines.Select(l => l.Text));
    }

    [Fact]
    public void Offset_moves_every_line_earlier_and_never_below_zero()
    {
        var lines = Lyrics.Parse("[offset:500]\n[00:00.20]Cedo\n[00:10.00]Depois");

        Assert.Equal(new[] { 0.0, 9.5 }, lines.Select(l => Math.Round(l.Seconds!.Value, 3)));
    }

    [Fact]
    public void Empty_timed_line_becomes_a_music_note_and_broken_lines_are_dropped()
    {
        var lines = Lyrics.Parse("lixo\n[00:1x]Quebrada\n[00:20.00]\n[00:02.00]Ok");

        Assert.Equal(new[] { "Ok", "♪" }, lines.Select(l => l.Text));
        Assert.Equal(new[] { 2.0, 20.0 }, lines.Select(l => l.Seconds!.Value));
    }

    [Fact]
    public void Text_without_tags_is_plain_lyrics_and_keeps_its_lines()
    {
        var lines = Lyrics.Parse("Linha um\n\nLinha dois");

        Assert.Equal(2, lines.Count);
        Assert.All(lines, l => Assert.Null(l.Seconds));
    }

    [Fact]
    public void Line_at_returns_the_last_line_already_sung()
    {
        var lines = Lyrics.Parse("[00:01.00]a\n[00:03.00]b\n[00:05.00]c");

        Assert.Equal(-1, Lyrics.LineAt(lines, 0.5));
        Assert.Equal(1, Lyrics.LineAt(lines, 4.9));
        Assert.Equal(2, Lyrics.LineAt(lines, 99));
    }

    [Theory]
    [InlineData(0, 200, true)]
    [InlineData(320, 200, true)]
    [InlineData(200, 203, false)]
    [InlineData(200, 0, false)]
    public void A_length_that_arrives_late_asks_again(double asked, double now, bool again) =>
        Assert.Equal(again, Lyrics.LengthArrived(asked, now));

    [Fact]
    public async Task Without_an_artist_only_a_close_duration_is_accepted()
    {
        var routes = Serve(_ => Json("""[{"duration":300,"plainLyrics":"Outra música com o mesmo nome"}]"""));

        var result = await new Lyrics(routes).Get("Música", "", 200);

        Assert.Equal(LyricsState.NotFound, result.State);
        Assert.DoesNotContain("artist_name", routes.Asked.Single());
        Assert.Equal(LyricsState.NotFound, (await new Lyrics(routes).Get("", "", 200)).State);
        Assert.Single(routes.Asked);
    }

    [Fact]
    public async Task Exact_match_on_get_keeps_the_times_and_sends_the_user_agent()
    {
        var routes = Serve(path => path.StartsWith("/api/get?")
            ? Json("""{"duration":200,"syncedLyrics":"[00:01.00]Oi\n[00:03.50]Tchau"}""")
            : Missing());

        var result = await new Lyrics(routes).Get("Song", "A", 200);

        Assert.Equal(LyricsState.Ok, result.State);
        Assert.True(result.Synced);
        Assert.Equal(1.0, result.Lines[0].Seconds);
        Assert.Single(routes.Asked);
        Assert.Equal("WinDock", routes.Agent);
    }

    [Fact]
    public async Task Search_uses_the_cleaned_title_when_get_finds_nothing()
    {
        var routes = Serve(path => path.StartsWith("/api/search?track_name=Song&")
            ? Json("""[{"duration":200,"syncedLyrics":"[00:01.00]Oi"}]""")
            : Missing());

        var result = await new Lyrics(routes).Get("Song (Official Video) feat. X", "A", 200);

        Assert.Equal("Oi", result.Lines.Single().Text);
        Assert.Equal(2, routes.Asked.Count);
    }

    [Fact]
    public async Task Another_version_more_than_five_seconds_off_keeps_the_words_but_loses_the_times()
    {
        var routes = Serve(path => path.StartsWith("/api/search?")
            ? Json("""[{"duration":260,"syncedLyrics":"[00:01.00]Oi"}]""")
            : Missing());

        var result = await new Lyrics(routes).Get("Song", "A", 200);

        Assert.Equal(LyricsState.Ok, result.State);
        Assert.False(result.Synced);
        Assert.Equal("Oi", result.Lines.Single().Text);
    }

    [Fact]
    public async Task Loose_search_takes_the_close_duration_and_ignores_the_far_one()
    {
        var routes = Serve(path => path.StartsWith("/api/search?q=")
            ? Json("""[{"duration":300,"syncedLyrics":"[00:01.00]Longe"},{"duration":201,"syncedLyrics":"[00:01.00]Perto"}]""")
            : Json("[]"));

        var result = await new Lyrics(routes).Get("Artista - Música", "", 200);

        Assert.Equal("Perto", result.Lines.Single().Text);
        Assert.True(result.Synced);
    }

    [Theory]
    [InlineData(0, """[{"duration":201,"syncedLyrics":"[00:01.00]Oi"}]""")]
    [InlineData(200, """[{"syncedLyrics":"[00:01.00]Oi"}]""")]
    public async Task Loose_search_rejects_a_duration_it_cannot_compare(double seconds, string body)
    {
        var routes = Serve(path => path.StartsWith("/api/search?q=") ? Json(body) : Json("[]"));

        var result = await new Lyrics(routes).Get("Artista - Música", "", seconds);

        Assert.Equal(LyricsState.NotFound, result.State);
    }

    sealed class EndlessBody : MemoryStream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
    }

    [Fact]
    public async Task Body_that_never_ends_is_cut_off_and_treated_as_offline()
    {
        var routes = Serve(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new EndlessBody()) });
        var lyrics = new Lyrics(routes, TimeSpan.FromMilliseconds(200));

        var result = await lyrics.Get("Song", "A", 200).WaitAsync(TimeSpan.FromSeconds(30));

        Assert.Equal(LyricsState.Offline, result.State);
    }

    [Fact]
    public async Task Failed_request_is_reported_as_offline_and_tried_again_next_time()
    {
        var routes = Serve(_ => throw new HttpRequestException("sem rede"));
        var lyrics = new Lyrics(routes);

        Assert.Equal(LyricsState.Offline, (await lyrics.Get("Song", "A", 200)).State);
        Assert.Equal(LyricsState.Offline, (await lyrics.Get("Song", "A", 200)).State);
        Assert.Equal(2, routes.Asked.Count);
    }

    [Fact]
    public async Task Found_lyrics_are_remembered_and_a_missing_song_is_not_searched_again()
    {
        var found = Serve(path => path.StartsWith("/api/get?")
            ? Json("""{"duration":200,"plainLyrics":"Oi"}""")
            : Missing());
        var lyrics = new Lyrics(found);
        await lyrics.Get("Song", "A", 200);
        await lyrics.Get("Song", "A", 200);
        Assert.Single(found.Asked);

        var none = Serve(_ => Json("[]"));
        var empty = new Lyrics(none);
        Assert.Equal(LyricsState.NotFound, (await empty.Get("Outra", "B", 200)).State);
        var asked = none.Asked.Count;
        Assert.Equal(LyricsState.NotFound, (await empty.Get("Outra", "B", 200)).State);
        Assert.Equal(asked, none.Asked.Count);
    }

    [Fact]
    public async Task Simultaneous_requests_for_the_same_song_share_one_fetch()
    {
        var gate = new TaskCompletionSource<HttpResponseMessage>();
        var routes = new Routes(_ => gate.Task);
        var lyrics = new Lyrics(routes);

        var first = lyrics.Get("Song", "A", 200);
        var second = lyrics.Get("Song", "A", 200);
        gate.SetResult(Json("""{"duration":200,"plainLyrics":"Oi"}"""));

        Assert.Equal(LyricsState.Ok, (await first).State);
        Assert.Equal(LyricsState.Ok, (await second).State);
        Assert.Single(routes.Asked);
    }

    [Fact]
    public async Task Body_over_the_limit_is_treated_as_offline()
    {
        var huge = "{\"duration\":200,\"plainLyrics\":\"" + new string('a', 520 * 1024) + "\"}";
        var lyrics = new Lyrics(Serve(_ => Json(huge)));

        Assert.Equal(LyricsState.Offline, (await lyrics.Get("Song", "A", 200)).State);
    }
}
