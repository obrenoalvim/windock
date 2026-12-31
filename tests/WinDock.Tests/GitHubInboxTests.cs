using System.Text.Json;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

public class GitHubInboxTests
{
    static readonly DateTime T0 = new(2026, 12, 30, 9, 0, 0);

    static object Node(int number, string url, string? author = "ana", string repo = "acme/app") => new
    {
        number,
        title = $"Título {number}",
        url,
        updatedAt = "2026-12-29T10:00:00Z",
        repository = new { nameWithOwner = repo },
        author = author is null ? null : new { login = author },
    };

    static Dictionary<GitHubKind, int> Counts(int review, int others = 0, int failing = 0) =>
        new() { [GitHubKind.Review] = review, [GitHubKind.Others] = others, [GitHubKind.Failing] = failing };

    static string Tip(int review, int others = 0, int failing = 0) =>
        $"{Loc.T("githubReview")}: {review} · {Loc.T("githubOthers")}: {others} · {Loc.T("githubFailing")}: {failing}";

    static object Section(int count, params object[] nodes) => new { issueCount = count, nodes };

    static string Reply(object review, object others, object failing) =>
        JsonSerializer.Serialize(new { data = new { review, others, failing } });

    static async Task Settle(GitHubMonitor monitor, DateTime now)
    {
        var done = new TaskCompletionSource();
        void Done() => done.TrySetResult();
        monitor.Updated += Done;
        monitor.Tick(now);
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5));
        monitor.Updated -= Done;
    }

    [Fact]
    public void Query_searches_failing_pull_requests_from_thirty_days_back()
    {
        var query = GitHubInbox.Query(new DateOnly(2026, 12, 30));

        Assert.Contains("updated:>=2026-11-30", query);
    }

    [Fact]
    public void Parse_joins_review_others_and_failing_in_order()
    {
        var read = GitHubInbox.Parse(Reply(
            Section(1, Node(1, "https://github.com/acme/app/pull/1")),
            Section(1, Node(2, "https://github.com/acme/site/issues/2", repo: "acme/site")),
            Section(1, Node(3, "https://github.com/acme/api/pull/3", repo: "acme/api"))));

        Assert.Equal(GitHubFailure.None, read.Failure);
        Assert.Equal(3, read.Total);
        Assert.Equal([GitHubKind.Review, GitHubKind.Others, GitHubKind.Failing], read.Items!.Select(i => i.Kind));
        Assert.Equal("acme/site", read.Items![1].Repo);
        Assert.Equal(new DateTimeOffset(2026, 12, 29, 10, 0, 0, TimeSpan.Zero), read.Items![0].Updated);
    }

    [Fact]
    public void Repeated_url_stays_in_the_first_list_and_takes_one_off_the_total()
    {
        var read = GitHubInbox.Parse(Reply(
            Section(1, Node(1, "https://github.com/acme/app/pull/1")),
            Section(2, Node(1, "https://github.com/acme/app/pull/1"), Node(2, "https://github.com/acme/app/pull/2")),
            Section(0)));

        Assert.Equal(2, read.Total);
        Assert.Equal(1, read.Counts![GitHubKind.Review]);
        Assert.Equal(1, read.Counts[GitHubKind.Others]);
        Assert.Equal([GitHubKind.Review, GitHubKind.Others], read.Items!.Select(i => i.Kind));
    }

    [Fact]
    public void Null_author_is_accepted()
    {
        var read = GitHubInbox.Parse(Reply(Section(1, Node(1, "https://github.com/acme/app/pull/1", author: null)), Section(0), Section(0)));

        Assert.Null(Assert.Single(read.Items!).Author);
    }

    [Theory]
    [InlineData("http://github.com/acme/app/pull/1")]
    [InlineData("https://github.com.exemplo.com/acme/app/pull/1")]
    public void Url_outside_https_github_com_is_skipped(string url)
    {
        var read = GitHubInbox.Parse(Reply(Section(1, Node(1, url)), Section(0), Section(0)));

        Assert.Equal(GitHubFailure.None, read.Failure);
        Assert.Empty(read.Items!);
    }

    [Fact]
    public void Total_uses_issue_count_even_when_nodes_are_fewer()
    {
        var read = GitHubInbox.Parse(Reply(
            Section(5, new { }, Node(1, "https://github.com/acme/app/pull/1")),
            Section(0),
            Section(0)));

        Assert.Equal(5, read.Total);
        Assert.Single(read.Items!);
    }

    [Theory]
    [InlineData("""{"errors":[{"message":"x"}]}""")]
    [InlineData("""{"data":{"review":{"issueCount":1,"nodes":[{"number":1,"tit""")]
    public void Response_without_data_or_cut_short_is_broken(string json)
    {
        var read = GitHubInbox.Parse(json);

        Assert.Equal(GitHubFailure.Broken, read.Failure);
        Assert.Null(read.Items);
    }

    [Fact]
    public async Task Monitor_keeps_old_items_after_a_failed_read()
    {
        var first = new GitHubItem(GitHubKind.Review, "acme/app", 1, "Título 1", "https://github.com/acme/app/pull/1", "ana", DateTimeOffset.UnixEpoch);
        var reads = new Queue<GitHubRead>([new([first], Counts(1), GitHubFailure.None), new(null, null, GitHubFailure.Timeout)]);
        var monitor = new GitHubMonitor(() => Task.FromResult(reads.Dequeue()));

        await Settle(monitor, T0);
        await Settle(monitor, T0 + GitHubInbox.Every);

        Assert.True(monitor.Loaded);
        Assert.Equal(GitHubFailure.Timeout, monitor.Failure);
        Assert.Equal([first], monitor.Items);
        Assert.Equal(1, monitor.Total);
    }

    [Fact]
    public void Monitor_does_not_read_twice_at_the_same_time()
    {
        var calls = 0;
        var gate = new TaskCompletionSource<GitHubRead>();
        var monitor = new GitHubMonitor(() => { calls++; return gate.Task; });

        monitor.Tick(T0);
        monitor.Refresh(T0 + GitHubInbox.Every);
        monitor.Tick(T0 + GitHubInbox.Every);

        Assert.Equal(1, calls);
    }

    [Fact]
    public void Refresh_waits_five_seconds_between_manual_reads()
    {
        var monitor = new GitHubMonitor(() => Task.FromResult(new GitHubRead([], Counts(0), GitHubFailure.None)));

        Assert.True(monitor.Refresh(T0));
        Assert.False(monitor.Refresh(T0.AddSeconds(4)));
        Assert.True(monitor.Refresh(T0.AddSeconds(5)));
    }

    static GitHubItem Pending(int number, GitHubKind kind = GitHubKind.Review) =>
        new(kind, "acme/app", number, $"Título {number}", $"https://github.com/acme/app/pull/{number}", "ana", DateTimeOffset.UnixEpoch);

    static GitHubWidget Widget(GitHubMonitor monitor) => new("github", new WidgetSpec { Kind = WidgetSpec.GitHub }, monitor);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(6)]
    public async Task Number_and_legend_follow_the_total(int count)
    {
        var items = Enumerable.Range(1, count).Select(n => Pending(n)).ToList();
        var monitor = new GitHubMonitor(() => Task.FromResult(new GitHubRead(items, Counts(count), GitHubFailure.None)));
        var widget = Widget(monitor);

        await Settle(monitor, T0);
        widget.Tick(T0);

        Assert.Equal(count.ToString(), widget.Value);
        Assert.Equal(Loc.T(count == 0 ? "githubNothing" : "githubWaiting"), widget.Change);
        Assert.Equal(Tip(count), widget.Tip);
        Assert.False(widget.Stale);
    }

    [Fact]
    public async Task Tip_counts_each_kind()
    {
        var items = new List<GitHubItem> { Pending(1), Pending(2), Pending(3, GitHubKind.Failing) };
        var monitor = new GitHubMonitor(() => Task.FromResult(new GitHubRead(items, Counts(2, failing: 1), GitHubFailure.None)));
        var widget = Widget(monitor);

        await Settle(monitor, T0);
        widget.Tick(T0);

        Assert.Equal(Tip(2, failing: 1), widget.Tip);
    }

    [Fact]
    public async Task Number_and_tip_use_the_totals_beyond_the_listed_items()
    {
        var items = Enumerable.Range(1, 10).Select(n => Pending(n)).ToList();
        var monitor = new GitHubMonitor(() => Task.FromResult(new GitHubRead(items, Counts(25, 12), GitHubFailure.None)));
        var widget = Widget(monitor);

        await Settle(monitor, T0);
        widget.Tick(T0);

        Assert.Equal("37", widget.Value);
        Assert.Equal(Tip(25, 12), widget.Tip);
    }

    [Fact]
    public void Before_the_first_read_the_number_is_a_dash_and_the_face_is_dim()
    {
        var monitor = new GitHubMonitor(() => new TaskCompletionSource<GitHubRead>().Task);
        var widget = Widget(monitor);

        widget.Tick(T0);

        Assert.Equal("—", widget.Value);
        Assert.Equal("", widget.Change);
        Assert.True(widget.Stale);
        Assert.True(widget.Face!.Dim);
        Assert.Equal(Loc.T("githubReading"), widget.Status);
    }

    [Theory]
    [InlineData(GitHubFailure.NoCli, "githubNoCli")]
    [InlineData(GitHubFailure.SignedOut, "githubSignedOut")]
    [InlineData(GitHubFailure.Timeout, "githubTimeout")]
    [InlineData(GitHubFailure.NoReply, "githubNoReply")]
    [InlineData(GitHubFailure.Broken, "githubBroken")]
    public async Task Each_failure_without_a_previous_read_says_what_happened(GitHubFailure failure, string key)
    {
        var monitor = new GitHubMonitor(() => Task.FromResult(new GitHubRead(null, null, failure)));
        var widget = Widget(monitor);

        await Settle(monitor, T0);
        widget.Tick(T0);

        Assert.Equal(Loc.T(key), widget.Status);
        Assert.Equal("—", widget.Value);
        Assert.True(widget.Stale);
    }

    [Fact]
    public async Task A_failed_read_keeps_the_last_items_and_says_why()
    {
        var first = Pending(1);
        var reads = new Queue<GitHubRead>([new([first], Counts(1), GitHubFailure.None), new(null, null, GitHubFailure.Timeout)]);
        var monitor = new GitHubMonitor(() => Task.FromResult(reads.Dequeue()));
        var widget = Widget(monitor);

        await Settle(monitor, T0);
        await Settle(monitor, T0 + GitHubInbox.Every);
        widget.Tick(T0 + GitHubInbox.Every);

        Assert.Equal("1", widget.Value);
        Assert.Equal(Loc.T("githubTimeout"), widget.Status);
        Assert.Equal([first], widget.Items);
        Assert.False(widget.Stale);
    }
}
