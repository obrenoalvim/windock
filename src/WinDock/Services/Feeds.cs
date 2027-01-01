using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace WinDock.Services;

public enum FeedFailure { None, Timeout, NoReply, Status, TooLarge, Broken }

public sealed record FeedItem(string Title, string? Link, DateTimeOffset? Published);

public sealed record FeedRead(IReadOnlyList<FeedItem>? Items, FeedFailure Failure);

public sealed class FeedMonitor(string address, Func<string, Task<FeedRead>> read)
{
    bool busy;
    DateTime due = DateTime.MinValue;
    DateTime manual = DateTime.MinValue;

    public event Action? Updated;

    public string Address { get; } = address;
    public IReadOnlyList<FeedItem> Items { get; private set; } = [];
    public FeedFailure Failure { get; private set; }
    public bool Loaded { get; private set; }
    public DateTime Due => busy ? DateTime.MaxValue : due;

    public void Tick(DateTime now)
    {
        if (busy || now < due) return;
        busy = true;
        _ = Check(now);
    }

    public bool Refresh(DateTime now)
    {
        if (now < manual + Feeds.Cooldown) return false;
        manual = due = now;
        return true;
    }

    async Task Check(DateTime now)
    {
        try
        {
            var result = await read(Address);
            if (result.Items is { } items)
            {
                (Items, Failure, Loaded) = (items, FeedFailure.None, true);
            }
            else
            {
                Failure = result.Failure;
            }
        }
        finally
        {
            due = now + Feeds.Every;
            busy = false;
            Updated?.Invoke();
        }
    }
}

public static class Feeds
{
    public const int MaxBytes = 2 * 1024 * 1024;
    public const int Shown = 15;
    const int MaxTitle = 2000;
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(5);
    static readonly TimeSpan Limit = TimeSpan.FromSeconds(8);
    static readonly Regex Tags = new("<[^>]*>", RegexOptions.Compiled);
    static readonly Regex Spaces = new(@"\s+", RegexOptions.Compiled);
    static readonly Regex Zone = new(@"\s(UT|[ECMP][SD]T)\s*$", RegexOptions.Compiled);

    static readonly Dictionary<string, FeedMonitor> Monitors = [];
    static readonly HttpClient Http = new(new SocketsHttpHandler { MaxAutomaticRedirections = Uptime.MaxRedirects });

    static Feeds() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static FeedMonitor For(string address)
    {
        if (!Monitors.TryGetValue(address, out var monitor)) Monitors[address] = monitor = new FeedMonitor(address, a => Task.Run(() => Read(a, Http, Limit)));
        return monitor;
    }

    public static string? Web(string? link) =>
        Uri.TryCreate(link, UriKind.Absolute, out var uri) && uri.Scheme is ("http" or "https") ? uri.AbsoluteUri : null;

    public static string Ago(DateTimeOffset at, DateTimeOffset now)
    {
        var age = now - at;
        return Loc.F("feedAgo", age.Days switch
        {
            < 1 => AppUsage.Long(Math.Max(0, age.TotalSeconds)),
            1 => Loc.T("habitDay"),
            _ => Loc.F("habitDays", age.Days)
        });
    }

    public static string Key(FeedItem item) => item.Link ?? item.Title;

    public static int Fresh(IEnumerable<FeedItem> items, DateTimeOffset seen, DateTimeOffset now, IReadOnlyCollection<string>? read = null) =>
        items.Count(item => item.Published is { } at && at > seen && at <= now && read?.Contains(Key(item)) != true);

    public static IReadOnlyList<FeedItem> Parse(Stream xml, Uri source)
    {
        using var reader = XmlReader.Create(xml, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        var root = XDocument.Load(reader).Root ?? throw new InvalidDataException();
        if (root.Name.LocalName is not ("rss" or "feed")) throw new InvalidDataException();
        return root.Descendants().Where(e => e.Name.LocalName is "item" or "entry").Select(e => Item(e, source)).Where(item => item.Title.Length > 0).Take(Shown).ToList();
    }

    public static async Task<MemoryStream?> Capture(Stream body, CancellationToken cancel = default, int max = MaxBytes)
    {
        var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await body.ReadAsync(chunk, cancel)) > 0)
        {
            if (buffer.Length + read > max)
            {
                buffer.Dispose();
                return null;
            }
            buffer.Write(chunk, 0, read);
        }
        buffer.Position = 0;
        return buffer;
    }

    public static async Task<FeedRead> Read(string address, HttpClient http, TimeSpan limit)
    {
        try
        {
            using var cancel = new CancellationTokenSource(limit);
            using var response = await http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, cancel.Token);
            if (!response.IsSuccessStatusCode) return new FeedRead(null, FeedFailure.Status);
            await using var body = await response.Content.ReadAsStreamAsync(cancel.Token);
            using var captured = await Capture(body, cancel.Token);
            if (captured is null) return new FeedRead(null, FeedFailure.TooLarge);
            return new FeedRead(Parse(captured, response.RequestMessage?.RequestUri ?? new Uri(address)), FeedFailure.None);
        }
        catch (OperationCanceledException) { return new FeedRead(null, FeedFailure.Timeout); }
        catch (Exception e) when (e is HttpRequestException or IOException) { return new FeedRead(null, FeedFailure.NoReply); }
        catch (Exception e) when (e is XmlException or InvalidDataException) { return new FeedRead(null, FeedFailure.Broken); }
    }

    static FeedItem Item(XElement entry, Uri source) => new(
        Title(Text(entry, "title")),
        Link(entry, source),
        Date(Text(entry, "pubDate") ?? Text(entry, "published") ?? Text(entry, "updated")));

    static string? Text(XElement entry, string name) => entry.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value;

    static string Title(string? raw)
    {
        var text = raw is { Length: > MaxTitle } ? raw[..MaxTitle] : raw ?? "";
        return Spaces.Replace(WebUtility.HtmlDecode(Tags.Replace(text, "")), " ").Trim();
    }

    static string? Link(XElement entry, Uri source)
    {
        foreach (var link in entry.Elements().Where(e => e.Name.LocalName == "link"))
        {
            if (link.Attribute("rel") is { } rel && rel.Value != "alternate") continue;
            var target = (link.Attribute("href")?.Value ?? link.Value).Trim();
            if (target.Length > 0 && Uri.TryCreate(source, target, out var uri) && Web(uri.AbsoluteUri) is { } web) return web;
        }
        return null;
    }

    static DateTimeOffset? Date(string? text) =>
        DateTimeOffset.TryParse(Zone.Replace(text ?? "", m => Offset(m.Groups[1].Value)), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date) ? date : null;

    static string Offset(string zone) => zone switch
    {
        "EDT" => " -0400",
        "EST" or "CDT" => " -0500",
        "CST" or "MDT" => " -0600",
        "MST" or "PDT" => " -0700",
        "PST" => " -0800",
        _ => " +0000"
    };
}
