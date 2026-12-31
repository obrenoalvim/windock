using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Xml;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

public class FeedsTests
{
    static readonly Uri Source = new("https://exemplo.test/feed.xml");
    static readonly DateTime T0 = new(2026, 12, 24, 9, 0, 0);

    static IReadOnlyList<FeedItem> Parse(string xml) => Feeds.Parse(new MemoryStream(Encoding.UTF8.GetBytes(xml)), Source);

    static FeedItem Item(string title) => new(title, null, null);

    static FeedMonitor Monitor(params FeedRead[] reads)
    {
        var queue = new Queue<FeedRead>(reads);
        return new FeedMonitor("https://exemplo.test/feed.xml", _ => Task.FromResult(queue.Dequeue()));
    }

    [Fact]
    public void Age_turns_into_days_after_the_first_one()
    {
        var now = new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.Zero);

        Assert.Equal(Loc.F("feedAgo", "23 h 59 min"), Feeds.Ago(now.AddMinutes(-1439), now));
        Assert.Equal(Loc.F("feedAgo", Loc.T("habitDay")), Feeds.Ago(now.AddDays(-1), now));
        Assert.Equal(Loc.F("feedAgo", Loc.F("habitDays", 1708)), Feeds.Ago(now.AddDays(-1708), now));
        Assert.Equal(Loc.F("feedAgo", "0 min"), Feeds.Ago(now.AddMinutes(5), now));
    }

    [Fact]
    public void Rss_items_give_title_link_and_date_and_an_item_without_link_has_none()
    {
        var items = Parse("""
            <rss version="2.0"><channel><title>Canal</title>
            <item><title>Primeira</title><link>https://exemplo.test/1</link><pubDate>Thu, 24 Dec 2026 09:30:00 GMT</pubDate></item>
            <item><title>Sem link</title></item>
            </channel></rss>
            """);

        Assert.Equal("Primeira", items[0].Title);
        Assert.Equal("https://exemplo.test/1", items[0].Link);
        Assert.Equal(new DateTimeOffset(2026, 12, 24, 9, 30, 0, TimeSpan.Zero), items[0].Published);
        Assert.Null(items[1].Link);
    }

    [Fact]
    public void Atom_uses_the_alternate_link_resolved_against_the_feed_and_keeps_the_offset()
    {
        var items = Parse("""
            <feed xmlns="http://www.w3.org/2005/Atom"><title>Canal</title>
            <entry><title>Atômica</title><link rel="self" href="/feed.xml"/><link rel="alternate" href="/noticia/2"/><updated>2026-12-24T10:00:00-03:00</updated></entry>
            </feed>
            """);

        Assert.Equal("https://exemplo.test/noticia/2", items.Single().Link);
        Assert.Equal(new DateTimeOffset(2026, 12, 24, 13, 0, 0, TimeSpan.Zero), items.Single().Published);
    }

    [Fact]
    public void A_declared_encoding_other_than_utf8_is_read_correctly()
    {
        var xml = "<?xml version=\"1.0\" encoding=\"ISO-8859-1\"?><rss version=\"2.0\"><channel><item><title>Notícia</title></item></channel></rss>";

        var items = Feeds.Parse(new MemoryStream(Encoding.Latin1.GetBytes(xml)), Source);

        Assert.Equal("Notícia", items.Single().Title);
    }

    [Fact]
    public void A_windows_1252_feed_is_read_correctly()
    {
        var head = Encoding.ASCII.GetBytes("<?xml version=\"1.0\" encoding=\"windows-1252\"?><rss version=\"2.0\"><channel><item><title>");
        var tail = Encoding.ASCII.GetBytes("</title></item></channel></rss>");
        byte[] bytes = [.. head, 0x93, 0x4F, 0x69, 0x94, .. tail];

        var items = Feeds.Parse(new MemoryStream(bytes), Source);

        Assert.Equal("\u201COi\u201D", items.Single().Title);
    }

    [Fact]
    public async Task A_body_that_never_ends_times_out()
    {
        using var http = Server(new StreamContent(new Stalled()), Source);

        var result = await Feeds.Read(Source.AbsoluteUri, http, TimeSpan.FromMilliseconds(200)).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(FeedFailure.Timeout, result.Failure);
    }

    [Fact]
    public async Task Relative_links_follow_the_address_reached_after_a_redirect()
    {
        using var http = Server(new StringContent("<rss version=\"2.0\"><channel><item><title>A</title><link>1</link></item></channel></rss>"),
            new Uri("https://outro.test/novo/feed.xml"));

        var result = await Feeds.Read(Source.AbsoluteUri, http, TimeSpan.FromSeconds(10));

        Assert.Equal("https://outro.test/novo/1", result.Items!.Single().Link);
    }

    static HttpClient Server(HttpContent content, Uri reached) =>
        new(new Answer(new HttpResponseMessage { Content = content, RequestMessage = new HttpRequestMessage(HttpMethod.Get, reached) }));

    sealed class Answer(HttpResponseMessage response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel) => Task.FromResult(response);
    }

    sealed class Stalled : MemoryStream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancel = default)
        {
            await Task.Delay(Timeout.Infinite, cancel);
            return 0;
        }
    }

    [Fact]
    public void Titles_lose_markup_and_entities_and_an_item_without_title_is_left_out()
    {
        var items = Parse("""
            <rss version="2.0"><channel>
            <item><title><![CDATA[Caf&eacute; <b>novo</b> &amp; p&#227;o]]></title><pubDate>Thu, 24 Dec 2026 09:30:00 -0300</pubDate></item>
            <item><title> </title><link>https://exemplo.test/1</link></item>
            </channel></rss>
            """);

        var item = Assert.Single(items);
        Assert.Equal("Café novo & pão", item.Title);
        Assert.Equal(new DateTimeOffset(2026, 12, 24, 9, 30, 0, TimeSpan.FromHours(-3)), item.Published);
    }

    [Fact]
    public void An_invalid_date_leaves_the_item_without_date()
    {
        var items = Parse("<rss version=\"2.0\"><channel><item><title>A</title><pubDate>ontem</pubDate></item></channel></rss>");

        Assert.Null(items.Single().Published);
    }

    [Fact]
    public void A_broken_file_is_refused()
    {
        Assert.ThrowsAny<XmlException>(() => Parse("<rss><channel><item>"));
    }

    [Fact]
    public void A_document_that_is_not_a_feed_is_refused()
    {
        Assert.Throws<InvalidDataException>(() => Parse("<html><body>oi</body></html>"));
    }

    [Fact]
    public void An_external_entity_is_refused_and_never_read()
    {
        var xml = """
            <?xml version="1.0"?><!DOCTYPE rss [<!ENTITY ext SYSTEM "https://exemplo.test/segredo.txt">]>
            <rss version="2.0"><channel><item><title>&ext;</title></item></channel></rss>
            """;

        Assert.ThrowsAny<XmlException>(() => Parse(xml));
    }

    [Fact]
    public async Task A_file_over_two_megabytes_is_refused_and_exactly_two_is_kept()
    {
        Assert.Null(await Feeds.Capture(new MemoryStream(new byte[Feeds.MaxBytes + 1])));
        Assert.Equal(Feeds.MaxBytes, (await Feeds.Capture(new MemoryStream(new byte[Feeds.MaxBytes])))!.Length);
    }

    [Fact]
    public void Markup_is_removed_from_titles()
    {
        var items = Parse("<rss version=\"2.0\"><channel><item><title>&lt;b&gt;Chuva&lt;/b&gt;   forte</title></item><item><title><![CDATA[<i>Oi</i>]]></title></item></channel></rss>");

        Assert.Equal("Chuva forte", items[0].Title);
        Assert.Equal("Oi", items[1].Title);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///C:/x.html")]
    [InlineData("")]
    public void Only_http_and_https_links_are_opened(string link)
    {
        var items = Parse($"<rss version=\"2.0\"><channel><item><title>A</title><link>{link}</link></item></channel></rss>");

        Assert.Null(items.Single().Link);
    }

    [Fact]
    public void Only_the_first_fifteen_items_are_read()
    {
        var entries = string.Concat(Enumerable.Range(0, 20).Select(i => $"<item><title>{i}</title></item>"));

        Assert.Equal(Feeds.Shown, Parse($"<rss version=\"2.0\"><channel>{entries}</channel></rss>").Count);
    }

    [Fact]
    public void Fresh_counts_only_items_published_after_the_last_look()
    {
        var seen = new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);
        var now = seen.AddHours(1);
        var items = new[]
        {
            new FeedItem("novo", null, seen.AddMinutes(5)),
            new FeedItem("antigo", null, seen.AddMinutes(-5)),
            new FeedItem("sem data", null, null),
            new FeedItem("igual", null, seen),
            new FeedItem("data no futuro", null, now.AddDays(1))
        };

        Assert.Equal(1, Feeds.Fresh(items, seen, now));
    }

    [Fact]
    public void A_future_dated_item_already_read_does_not_come_back_as_new_after_its_date()
    {
        var at = DateTimeOffset.Now.AddDays(1);
        var monitor = Monitor(new FeedRead([new FeedItem("futuro", null, at)], FeedFailure.None));
        var spec = new WidgetSpec { Kind = WidgetSpec.Feed, Text = monitor.Address };
        var widget = new FeedWidget("f", spec, _ => monitor);

        widget.Tick(DateTime.Now);
        widget.MarkRead();

        var seen = DateTimeOffset.Parse(spec.Date!, CultureInfo.InvariantCulture);
        Assert.Equal(0, Feeds.Fresh(monitor.Items, seen, at.AddHours(1), spec.Read));
    }

    [Theory]
    [InlineData("UT", 9)]
    [InlineData("EST", 14)]
    [InlineData("EDT", 13)]
    [InlineData("CST", 15)]
    [InlineData("CDT", 14)]
    [InlineData("MST", 16)]
    [InlineData("MDT", 15)]
    [InlineData("PST", 17)]
    [InlineData("PDT", 16)]
    public void Rfc_822_zone_names_give_the_right_instant(string zone, int hour)
    {
        var items = Parse($"<rss version=\"2.0\"><channel><item><title>A</title><pubDate>Thu, 24 Dec 2026 09:30:00 {zone}</pubDate></item></channel></rss>");

        Assert.Equal(new DateTimeOffset(2026, 12, 24, hour, 30, 0, TimeSpan.Zero), items.Single().Published);
    }

    [Fact]
    public void Widgets_with_the_same_address_share_one_monitor()
    {
        Assert.Same(Feeds.For("https://exemplo.test/rss"), Feeds.For("https://exemplo.test/rss"));
    }

    [Fact]
    public void A_failed_read_keeps_the_headlines_already_shown()
    {
        var monitor = Monitor(new FeedRead([Item("A")], FeedFailure.None), new FeedRead(null, FeedFailure.Timeout));

        monitor.Tick(T0);
        monitor.Tick(T0 + Feeds.Every);

        Assert.Equal(FeedFailure.Timeout, monitor.Failure);
        Assert.Equal("A", monitor.Items.Single().Title);
    }

    [Fact]
    public void The_feed_is_read_at_most_every_ten_minutes()
    {
        var monitor = Monitor(new FeedRead([Item("A")], FeedFailure.None), new FeedRead([Item("B")], FeedFailure.None));

        monitor.Tick(T0);
        Assert.Equal(T0 + Feeds.Every, monitor.Due);
        monitor.Tick(T0 + TimeSpan.FromMinutes(5));
        Assert.Equal("A", monitor.Items.Single().Title);
        monitor.Tick(T0 + Feeds.Every);
        Assert.Equal("B", monitor.Items.Single().Title);
    }
}
