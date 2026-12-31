using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace WinDock.Services;

public enum GitHubKind { Review, Others, Failing }

public enum GitHubFailure { None, NoCli, SignedOut, Timeout, NoReply, Broken }

public sealed record GitHubItem(GitHubKind Kind, string Repo, int Number, string Title, string Url, string? Author, DateTimeOffset Updated);

public sealed record GitHubRead(IReadOnlyList<GitHubItem>? Items, IReadOnlyDictionary<GitHubKind, int>? Counts, GitHubFailure Failure)
{
    public int Total => Counts?.Values.Sum() ?? 0;
}

public sealed class GitHubMonitor(Func<Task<GitHubRead>> read)
{
    bool busy;
    DateTime due = DateTime.MinValue;
    DateTime manual = DateTime.MinValue;

    public static GitHubMonitor Shared { get; } = new(() => Task.Run(() => GitHubInbox.Read(DateOnly.FromDateTime(DateTime.Now))));

    public event Action? Updated;

    public IReadOnlyList<GitHubItem> Items { get; private set; } = [];
    public IReadOnlyDictionary<GitHubKind, int> Counts { get; private set; } = new Dictionary<GitHubKind, int>();
    public int Total => Counts.Values.Sum();
    public GitHubFailure Failure { get; private set; }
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
        if (now < manual + GitHubInbox.Cooldown) return false;
        manual = due = now;
        return true;
    }

    async Task Check(DateTime now)
    {
        try
        {
            var result = await read();
            if (result is { Items: { } items, Counts: { } counts })
            {
                (Items, Counts, Failure, Loaded) = (items, counts, GitHubFailure.None, true);
            }
            else
            {
                Failure = result.Failure;
            }
        }
        finally
        {
            due = now + GitHubInbox.Every;
            busy = false;
            Updated?.Invoke();
        }
    }
}

public static class GitHubInbox
{
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(5);
    static readonly TimeSpan Limit = TimeSpan.FromSeconds(15);
    static readonly (GitHubKind Kind, string Alias)[] Sections = [(GitHubKind.Review, "review"), (GitHubKind.Others, "others"), (GitHubKind.Failing, "failing")];
    const string Fields = "number title url updatedAt repository { nameWithOwner } author { login }";

    public static string Query(DateOnly today)
    {
        var since = today.AddDays(-30).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return "query { "
            + Search("review", "is:open is:pr review-requested:@me archived:false sort:updated-desc")
            + Search("others", "is:open user:@me -author:@me -author:app/dependabot -author:app/renovate archived:false sort:updated-desc")
            + Search("failing", $"is:open is:pr author:@me status:failure archived:false updated:>={since} sort:updated-desc")
            + "}";
    }

    static string Search(string alias, string terms) =>
        $"{alias}: search(type: ISSUE, first: 10, query: \"{terms}\") {{ issueCount nodes {{ ... on PullRequest {{ {Fields} }} ... on Issue {{ {Fields} }} }} }} ";

    public static GitHubRead Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object) return new(null, null, GitHubFailure.Broken);
            var items = new List<GitHubItem>();
            var seen = new HashSet<string>();
            var counts = new Dictionary<GitHubKind, int>();
            foreach (var (kind, alias) in Sections)
            {
                if (!data.TryGetProperty(alias, out var section) || section.ValueKind != JsonValueKind.Object) continue;
                if (section.TryGetProperty("issueCount", out var count)) counts[kind] = count.GetInt32();
                if (!section.TryGetProperty("nodes", out var nodes) || nodes.ValueKind != JsonValueKind.Array) continue;
                foreach (var node in nodes.EnumerateArray())
                {
                    if (Item(kind, node) is not { } item) continue;
                    if (seen.Add(item.Url)) items.Add(item);
                    else counts[kind] = counts.GetValueOrDefault(kind) - 1;
                }
            }
            return new(items, counts, GitHubFailure.None);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException)
        {
            return new(null, null, GitHubFailure.Broken);
        }
    }

    static GitHubItem? Item(GitHubKind kind, JsonElement node)
    {
        if (node.ValueKind != JsonValueKind.Object) return null;
        if (!node.TryGetProperty("number", out var number) || !number.TryGetInt32(out var id)) return null;
        var title = Text(node, "title");
        var url = Web(Text(node, "url"));
        var repo = node.TryGetProperty("repository", out var repository) ? Text(repository, "nameWithOwner") : null;
        var author = node.TryGetProperty("author", out var login) ? Text(login, "login") : null;
        if (string.IsNullOrWhiteSpace(title) || url is null || string.IsNullOrWhiteSpace(repo)) return null;
        if (!node.TryGetProperty("updatedAt", out var updated) || !updated.TryGetDateTimeOffset(out var at)) return null;
        return new(kind, repo, id, title, url, author, at);
    }

    static string? Text(JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    static string? Web(string? link) =>
        Uri.TryCreate(link, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host == "github.com" ? uri.AbsoluteUri : null;

    static Process? Start(ProcessStartInfo info)
    {
        try { return Process.Start(info); }
        catch (Win32Exception) { return null; }
    }

    public static async Task<GitHubRead> Read(DateOnly today)
    {
        var info = new ProcessStartInfo("gh")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        info.ArgumentList.Add("api");
        info.ArgumentList.Add("graphql");
        info.ArgumentList.Add("-f");
        info.ArgumentList.Add("query=" + Query(today));
        info.Environment["GH_PROMPT_DISABLED"] = "1";
        info.Environment["NO_COLOR"] = "1";

        using var process = Start(info);
        if (process is null) return new(null, null, GitHubFailure.NoCli);

        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var cancel = new CancellationTokenSource(Limit);
        try { await process.WaitForExitAsync(cancel.Token); }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            return new(null, null, GitHubFailure.Timeout);
        }

        var text = await output;
        await error;
        return process.ExitCode switch
        {
            0 => Parse(text),
            4 => new(null, null, GitHubFailure.SignedOut),
            _ => new(null, null, GitHubFailure.NoReply),
        };
    }
}
