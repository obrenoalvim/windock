using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WinDock.Models;

namespace WinDock.Services;

public static class SiteIcons
{
    const int MaxPage = 512 * 1024, MaxImage = 1024 * 1024, MinSide = 32, MaxSide = 1024, SavedSide = 256, MaxCandidates = 4;

    static readonly TimeSpan Limit = TimeSpan.FromSeconds(15), Patience = TimeSpan.FromSeconds(1);
    static readonly Regex Tags = new("""<(link|base)(?=[\s/])((?:"[^"]*"|'[^']*'|[^'">])*)>""", RegexOptions.IgnoreCase, Patience);
    static readonly Regex Attributes = new("""([^\s"'=<>/]+)(?:\s*=\s*(?:"([^"]*)"|'([^']*)'|([^\s"'>]+)))?""", RegexOptions.None, Patience);
    static readonly Regex Dimensions = new(@"(\d{1,5})x(\d{1,5})", RegexOptions.IgnoreCase, Patience);
    static readonly HashSet<string> Asked = new(StringComparer.Ordinal);

    static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        MaxAutomaticRedirections = Uptime.MaxRedirects,
        AutomaticDecompression = DecompressionMethods.All,
        UseCookies = false
    })
    {
        DefaultRequestHeaders = { { "User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) WinDock" } }
    };

    public static event Action<string>? Saved;

    public static string PathFor(string appId) => IconFiles.PathFor(appId);

    public static async void Request(PinItem pin)
    {
        if (pin.AppId is not { } id || !id.StartsWith(SiteDrop.AppIdPrefix, StringComparison.Ordinal)
            || !Uri.TryCreate(pin.Args, UriKind.Absolute, out var page) || !IsWeb(page)
            || File.Exists(PathFor(id)) || !Asked.Add(id)) return;
        if (await Task.Run(async () => Store(id, await Fetch(page, Http, Limit, CancellationToken.None)))) Saved?.Invoke(id);
    }

    public static IReadOnlyList<Uri> Candidates(string html, Uri page)
    {
        var links = new List<Dictionary<string, string>>();
        Uri? root = null;
        try
        {
            foreach (Match tag in Tags.Matches(html))
            {
                var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (Match a in Attributes.Matches(tag.Groups[2].Value))
                    attributes.TryAdd(a.Groups[1].Value, WebUtility.HtmlDecode(a.Groups[2].Value + a.Groups[3].Value + a.Groups[4].Value).Trim());
                if (tag.Groups[1].Value.Equals("link", StringComparison.OrdinalIgnoreCase)) links.Add(attributes);
                else if (root is null && attributes.TryGetValue("href", out var href)) Uri.TryCreate(page, href, out root);
            }
        }
        catch (RegexMatchTimeoutException) { }

        var found = new List<(Uri Address, int Size)>();
        foreach (var link in links)
        {
            var rel = link.GetValueOrDefault("rel", "").ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var touch = rel.Contains("apple-touch-icon") || rel.Contains("apple-touch-icon-precomposed");
            if (!touch && !rel.Contains("icon")) continue;
            if (!link.TryGetValue("href", out var href) || href.Length == 0 || !Uri.TryCreate(root ?? page, href, out var address) || !IsWeb(address)) continue;
            if (link.GetValueOrDefault("type", "").Contains("svg", StringComparison.OrdinalIgnoreCase)
                || address.AbsolutePath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)) continue;
            var declared = Dimensions.Matches(link.GetValueOrDefault("sizes", ""))
                .Select(m => Math.Max(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value))).DefaultIfEmpty(0).Max();
            found.Add((address, declared > 0 ? declared : touch ? 180 : 32));
        }

        var favicon = new Uri(page, "/favicon.ico");
        return found.OrderByDescending(f => f.Size).Select(f => f.Address).Distinct()
            .Where(a => a != favicon).Take(MaxCandidates).Append(favicon).ToList();
    }

    public static BitmapSource? Decode(Stream image)
    {
        try
        {
            var decoder = BitmapDecoder.Create(image, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            var frame = decoder.Frames.OrderByDescending(f => f.PixelWidth).ThenByDescending(f => f.Format.BitsPerPixel).First();
            int width = frame.PixelWidth, height = frame.PixelHeight;
            if (Math.Min(width, height) < MinSide || Math.Max(width, height) > MaxSide) return null;
            var pixels = new byte[width * height * 4];
            new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, width * 4, 0);
            var loaded = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
            loaded.Freeze();
            return loaded;
        }
        catch (Exception e) when (IsBadImage(e)) { return null; }
    }

    public static async Task<BitmapSource?> Fetch(Uri page, HttpClient http, TimeSpan limit, CancellationToken cancel)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(limit);
        try
        {
            var (address, html) = await Page(page, http, timeout.Token);
            foreach (var candidate in Candidates(html, address))
                if (await Image(candidate, http, timeout.Token) is { } image) return image;
        }
        catch (OperationCanceledException) { }
        return null;
    }

    static async Task<(Uri Address, string Html)> Page(Uri page, HttpClient http, CancellationToken cancel)
    {
        var address = page;
        try
        {
            using var response = await http.GetAsync(page, HttpCompletionOption.ResponseHeadersRead, cancel);
            address = response.RequestMessage?.RequestUri ?? page;
            if (!response.IsSuccessStatusCode) return (address, "");
            await using var body = await response.Content.ReadAsStreamAsync(cancel);
            var buffer = new byte[MaxPage];
            var read = await body.ReadAtLeastAsync(buffer, buffer.Length, false, cancel);
            return (address, Encoding.UTF8.GetString(buffer, 0, read));
        }
        catch (Exception e) when (IsBadReply(e)) { return (address, ""); }
    }

    static async Task<BitmapSource?> Image(Uri address, HttpClient http, CancellationToken cancel)
    {
        try
        {
            using var response = await http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, cancel);
            if (!response.IsSuccessStatusCode) return null;
            await using var body = await response.Content.ReadAsStreamAsync(cancel);
            using var captured = await Feeds.Capture(body, cancel, MaxImage);
            return captured is null ? null : Decode(captured);
        }
        catch (Exception e) when (IsBadReply(e)) { return null; }
    }

    static bool Store(string appId, BitmapSource? image)
    {
        if (image is null) return false;
        try
        {
            var scale = (double)SavedSide / Math.Max(image.PixelWidth, image.PixelHeight);
            if (scale < 1) image = new TransformedBitmap(image, new ScaleTransform(scale, scale));
            return IconFiles.FromBitmap(appId, image) is not null;
        }
        catch (Exception e) when (IsBadImage(e) || e is UnauthorizedAccessException) { return false; }
    }

    static bool IsWeb(Uri uri) => uri.Scheme is "http" or "https";

    static bool IsBadReply(Exception e) => e is HttpRequestException or IOException or InvalidDataException or InvalidOperationException or NotSupportedException or ArgumentException or UriFormatException;

    static bool IsBadImage(Exception e) => e is IOException or NotSupportedException or FileFormatException or ArgumentException or InvalidOperationException or OverflowException or COMException;
}
