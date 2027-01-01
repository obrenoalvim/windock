using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WinDock.Services;

namespace WinDock.Tests;

public class SiteIconsTests
{
    static readonly Uri Site = new("https://example.com/docs/page");

    sealed class Fake(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> answer) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked.Add(request.RequestUri!.AbsoluteUri);
            return answer(request, cancellationToken);
        }
    }

    static Fake Serve(Dictionary<string, byte[]> files) => new((request, _) => Task.FromResult(
        files.TryGetValue(request.RequestUri!.AbsoluteUri, out var body) ? Ok(body) : new HttpResponseMessage(HttpStatusCode.NotFound)));

    static HttpResponseMessage Ok(byte[] body) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(body) };

    static Task<BitmapSource?> Fetch(Fake fake, double seconds = 10) =>
        SiteIcons.Fetch(Site, new HttpClient(fake), TimeSpan.FromSeconds(seconds), CancellationToken.None);

    static byte[] Html(string text) => Encoding.UTF8.GetBytes(text);

    static BitmapSource Bitmap(int side, bool noise = false)
    {
        var pixels = new byte[side * side * 4];
        if (noise) new Random(1).NextBytes(pixels);
        else Array.Fill(pixels, (byte)255);
        return BitmapSource.Create(side, side, 96, 96, PixelFormats.Bgra32, null, pixels, side * 4);
    }

    static byte[] Png(int side, bool noise = false)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(Bitmap(side, noise)));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    static byte[] Ico(params int[] sides)
    {
        var images = sides.Select(s => Png(s)).ToList();
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write((ushort)0);
        w.Write((ushort)1);
        w.Write((ushort)sides.Length);
        var offset = 6 + 16 * sides.Length;
        for (var i = 0; i < sides.Length; i++)
        {
            w.Write((byte)sides[i]);
            w.Write((byte)sides[i]);
            w.Write((ushort)0);
            w.Write((ushort)1);
            w.Write((ushort)32);
            w.Write(images[i].Length);
            w.Write(offset);
            offset += images[i].Length;
        }
        foreach (var image in images) w.Write(image);
        w.Flush();
        return stream.ToArray();
    }

    static BitmapSource? Decode(byte[] bytes) => SiteIcons.Decode(new MemoryStream(bytes));

    static string[] Addresses(string html) => SiteIcons.Candidates(html, Site).Select(u => u.AbsoluteUri).ToArray();

    [Fact]
    public void Candidates_go_from_the_largest_declared_size_to_the_smallest()
    {
        var found = Addresses("""
            <LINK href='/small.png' REL='Shortcut Icon' sizes='16x16'>
            <link sizes=192x192 href=big.png rel=icon>
            <link rel="apple-touch-icon" href="//cdn.example.com/x.png">
            <link rel="icon" href="/plain.png?a=1&amp;b=2">
            """);

        Assert.Equal(new[]
        {
            "https://example.com/docs/big.png",
            "https://cdn.example.com/x.png",
            "https://example.com/plain.png?a=1&b=2",
            "https://example.com/small.png",
            "https://example.com/favicon.ico"
        }, found);
    }

    [Fact]
    public void Candidates_skip_svg_data_mask_icon_other_rels_and_repeats()
    {
        var found = Addresses("""
            <link rel="icon" href="/a.svg">
            <link rel="icon" type="image/svg+xml" href="/b">
            <link rel="icon" href="data:image/png;base64,AAAA">
            <link rel="mask-icon" href="/mask.png">
            <link rel="stylesheet" href="/s.css">
            <link rel="apple-touch-icon-precomposed" href="/touch.png">
            <link rel="icon" href="/touch.png">
            """);

        Assert.Equal(new[] { "https://example.com/touch.png", "https://example.com/favicon.ico" }, found);
    }

    [Fact]
    public void Candidates_keep_four_plus_the_root_favicon_and_resolve_against_base()
    {
        var links = string.Concat(Enumerable.Range(1, 6).Select(i => $"<link rel=icon sizes={i * 10}x{i * 10} href={i}.png>"));

        var found = Addresses("<base href='https://static.example.com/assets/'>" + links);

        Assert.Equal(new[]
        {
            "https://static.example.com/assets/6.png",
            "https://static.example.com/assets/5.png",
            "https://static.example.com/assets/4.png",
            "https://static.example.com/assets/3.png",
            "https://example.com/favicon.ico"
        }, found);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task Page_without_links_or_with_an_error_uses_the_root_favicon(HttpStatusCode status)
    {
        var icon = Png(64);
        var fake = new Fake((request, _) => Task.FromResult(request.RequestUri!.AbsolutePath == "/favicon.ico"
            ? Ok(icon)
            : new HttpResponseMessage(status) { Content = new StringContent("<html></html>") }));

        var image = await Fetch(fake);

        Assert.Equal(64, image!.PixelWidth);
        Assert.True(image.IsFrozen);
        Assert.Equal(new[] { Site.AbsoluteUri, "https://example.com/favicon.ico" }, fake.Asked);
    }

    [Fact]
    public async Task A_broken_or_tiny_candidate_gives_way_to_the_next()
    {
        var fake = Serve(new()
        {
            [Site.AbsoluteUri] = Html("<link rel=icon sizes=96x96 href=/broken.png><link rel=icon sizes=64x64 href=/tiny.png><link rel=icon href=/good.png>"),
            ["https://example.com/broken.png"] = Html("not an image"),
            ["https://example.com/tiny.png"] = Png(16),
            ["https://example.com/good.png"] = Png(48)
        });

        var image = await Fetch(fake);

        Assert.Equal(48, image!.PixelWidth);
        Assert.Equal(4, fake.Asked.Count);
    }

    [Fact]
    public void Decode_limits_the_side_and_picks_the_largest_frame()
    {
        Assert.Null(Decode(Png(16)));
        Assert.Null(Decode(Png(1025)));
        Assert.Null(Decode(Html("<html></html>")));
        Assert.NotNull(Decode(Png(32)));
        Assert.NotNull(Decode(Png(1024)));
        Assert.Equal(48, Decode(Ico(16, 48))!.PixelWidth);
    }

    [Fact]
    public async Task An_image_above_one_megabyte_is_refused()
    {
        var huge = Png(600, noise: true);
        Assert.True(huge.Length > 1024 * 1024);
        Assert.NotNull(Decode(huge));

        Assert.Null(await Fetch(Serve(new() { ["https://example.com/favicon.ico"] = huge })));
    }

    [Fact]
    public async Task A_page_above_512_kilobytes_still_gives_its_first_links()
    {
        var fake = Serve(new()
        {
            [Site.AbsoluteUri] = Html("<link rel=icon href=/good.png>" + new string(' ', 600 * 1024)),
            ["https://example.com/good.png"] = Png(48)
        });

        Assert.NotNull(await Fetch(fake));
        Assert.Equal("https://example.com/good.png", fake.Asked[^1]);
    }

    [Fact]
    public async Task Relative_links_resolve_against_the_address_after_redirects()
    {
        var icon = Png(48);
        var fake = new Fake((request, _) =>
        {
            if (request.RequestUri != Site)
                return Task.FromResult(request.RequestUri!.AbsoluteUri == "https://other.test/new/icon.png" ? Ok(icon) : new HttpResponseMessage(HttpStatusCode.NotFound));
            var page = Ok(Html("<link rel=icon href=icon.png>"));
            page.RequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://other.test/new/home");
            return Task.FromResult(page);
        });

        Assert.NotNull(await Fetch(fake));
    }

    [Fact]
    public async Task A_corrupted_compressed_reply_gives_null()
    {
        var fake = new Fake((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new System.IO.Compression.GZipStream(new MemoryStream(Html("not gzip")), System.IO.Compression.CompressionMode.Decompress))
        }));

        Assert.Null(await Fetch(fake));
    }

    [Fact]
    public async Task A_server_that_never_answers_gives_null_within_the_limit()
    {
        var fake = new Fake(async (_, cancel) =>
        {
            await Task.Delay(Timeout.Infinite, cancel);
            return Ok([]);
        });
        var watch = Stopwatch.StartNew();

        Assert.Null(await Fetch(fake, 0.2));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void A_site_pin_shows_the_saved_icon_and_none_without_it()
    {
        var pin = SiteDrop.Pin("https://example.com/" + Guid.NewGuid().ToString("N"), null)!;
        Assert.Null(ShellIcons.ForPin(pin));

        Assert.Equal(SiteIcons.PathFor(pin.AppId!), IconFiles.FromBitmap(pin.AppId!, Bitmap(64)));

        Assert.NotNull(ShellIcons.ForPin(pin));
    }
}
