using System.Net.Http;
using WinDock.Models;
using WinDock.Services;
using WinDock.ViewModels;

namespace WinDock.Tests;

[Collection("Language")]
public class UptimeTests
{
    static readonly DateTime T0 = new(2026, 12, 24, 9, 0, 0);

    static UptimeProbe Ok(int status = 200, int ms = 120) => new(status, ms, UptimeFailure.None, false);

    static UptimeProbe NoReply => new(null, 0, UptimeFailure.NoReply, false);

    static UptimeProbe Offline => new(null, 0, UptimeFailure.NoReply, true);

    static (UptimeMonitor Monitor, List<string> Calls) Fake(params UptimeProbe[] results)
    {
        var queue = new Queue<UptimeProbe>(results);
        List<string> calls = [];
        var monitor = new UptimeMonitor("https://exemplo.test", address =>
        {
            calls.Add(address);
            return Task.FromResult(queue.Dequeue());
        });
        return (monitor, calls);
    }

    [Theory]
    [InlineData("https://exemplo.test/caminho?x=1", true)]
    [InlineData("http://127.0.0.1:8080", true)]
    [InlineData("  https://exemplo.test  ", true)]
    [InlineData("ftp://exemplo.test", false)]
    [InlineData("https://", false)]
    [InlineData("https://usuario:senha@exemplo.test", false)]
    [InlineData("https://exemplo.test/ outro", false)]
    [InlineData("https://exemplo.test\nhttps://outro.test", false)]
    [InlineData("lixo", false)]
    [InlineData("{", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_a_whole_http_or_https_address_without_user_or_password_is_valid(string? text, bool valid) =>
        Assert.Equal(valid, Uptime.Address(text) is not null);

    [Fact]
    public void Address_is_limited_to_2000_characters()
    {
        var prefix = "https://exemplo.test/";
        Assert.NotNull(Uptime.Address(prefix + new string('a', Uptime.MaxAddress - prefix.Length)));
        Assert.Null(Uptime.Address(prefix + new string('a', Uptime.MaxAddress - prefix.Length + 1)));
    }

    [Fact]
    public void Name_is_the_label_cut_at_30_or_the_domain_when_empty()
    {
        Assert.Equal("Meu site", Uptime.Name(" Meu site ", "https://exemplo.test/x"));
        Assert.Equal("exemplo.test", Uptime.Name(null, "https://exemplo.test/x"));
        Assert.Equal("exemplo.test", Uptime.Name("   ", "https://exemplo.test/x"));
        Assert.Equal(new string('n', 30), Uptime.Name(new string('n', 40), "https://exemplo.test/x"));
    }

    [Theory]
    [InlineData(200, UptimeState.Up)]
    [InlineData(301, UptimeState.Up)]
    [InlineData(399, UptimeState.Up)]
    [InlineData(400, UptimeState.Error)]
    [InlineData(404, UptimeState.Error)]
    [InlineData(503, UptimeState.Error)]
    public void Status_codes_split_into_online_and_with_error(int status, UptimeState state) =>
        Assert.Equal(state, Uptime.Classify(status));

    [Fact]
    public void Failures_without_a_reply_are_named_by_what_happened()
    {
        Assert.Equal(UptimeFailure.Timeout, Uptime.Failure(new TaskCanceledException()));
        Assert.Equal(UptimeFailure.NoName, Uptime.Failure(new HttpRequestException(HttpRequestError.NameResolutionError, "x")));
        Assert.Equal(UptimeFailure.Certificate, Uptime.Failure(new HttpRequestException(HttpRequestError.SecureConnectionError, "x")));
        Assert.Equal(UptimeFailure.NoReply, Uptime.Failure(new HttpRequestException(HttpRequestError.ConnectionError, "x")));
    }

    [Fact]
    public void Only_going_down_and_coming_back_cross_the_line()
    {
        Assert.True(Uptime.Crossing(UptimeState.Up, UptimeState.Down));
        Assert.True(Uptime.Crossing(UptimeState.Error, UptimeState.Down));
        Assert.False(Uptime.Crossing(UptimeState.Down, UptimeState.Up));
        Assert.False(Uptime.Crossing(UptimeState.Down, UptimeState.Error));
        Assert.Null(Uptime.Crossing(null, UptimeState.Down));
        Assert.Null(Uptime.Crossing(UptimeState.Up, UptimeState.Offline));
        Assert.Null(Uptime.Crossing(UptimeState.Up, UptimeState.Up));
    }

    [Fact]
    public void A_failed_check_is_repeated_once_three_seconds_later_before_saying_down()
    {
        var (monitor, calls) = Fake(NoReply, NoReply);
        monitor.Tick(T0);
        Assert.Null(monitor.State);
        Assert.Equal(T0 + Uptime.Retry, monitor.Due);
        monitor.Tick(T0 + TimeSpan.FromSeconds(1));
        Assert.Single(calls);
        monitor.Tick(T0 + Uptime.Retry);
        Assert.Equal(2, calls.Count);
        Assert.Equal(UptimeState.Down, monitor.State);
        Assert.Equal(UptimeFailure.NoReply, monitor.Last?.Failure);
        Assert.Equal(T0 + Uptime.Retry + Uptime.Every, monitor.Due);
    }

    [Fact]
    public void A_failure_that_recovers_on_the_retry_is_not_down()
    {
        var (monitor, _) = Fake(NoReply, Ok());
        monitor.Tick(T0);
        monitor.Tick(T0 + Uptime.Retry);
        Assert.Equal(UptimeState.Up, monitor.State);
        Assert.Single(monitor.History);
        Assert.Null(monitor.Latest);
    }

    [Fact]
    public void Offline_is_shown_apart_and_is_not_a_fall_nor_a_retry()
    {
        var (monitor, calls) = Fake(Ok(), Offline);
        monitor.Tick(T0);
        monitor.Tick(T0 + Uptime.Every);
        Assert.Equal(UptimeState.Offline, monitor.State);
        Assert.Equal(UptimeState.Up, monitor.Last?.State);
        Assert.Single(monitor.History);
        Assert.Null(monitor.Latest);
        Assert.Equal(T0 + Uptime.Every + Uptime.Every, monitor.Due);
        Assert.Equal(2, calls.Count);
    }

    [Fact]
    public void A_fall_and_a_return_are_announced_once_each()
    {
        var (monitor, _) = Fake(Ok(), NoReply, NoReply, Ok());
        monitor.Tick(T0);
        monitor.Tick(T0 + Uptime.Every);
        monitor.Tick(T0 + Uptime.Every + Uptime.Retry);
        var fell = monitor.Latest;
        Assert.Equal(new UptimeEvent(1, true), fell);
        Assert.True(monitor.Claim(fell!));
        Assert.False(monitor.Claim(fell!));

        monitor.Tick(T0 + Uptime.Every + Uptime.Retry + Uptime.Every);
        Assert.Equal(new UptimeEvent(2, false), monitor.Latest);
        Assert.True(monitor.Claim(monitor.Latest!));
        Assert.False(monitor.Claim(monitor.Latest!));
    }

    [Fact]
    public void Since_moves_only_when_the_state_changes()
    {
        var (monitor, _) = Fake(Ok(), Ok(), NoReply, NoReply);
        monitor.Tick(T0);
        monitor.Tick(T0 + Uptime.Every);
        Assert.Equal(T0, monitor.Since);
        var down = T0 + Uptime.Every * 2;
        monitor.Tick(down);
        monitor.Tick(down + Uptime.Retry);
        Assert.Equal(down + Uptime.Retry, monitor.Since);
    }

    [Fact]
    public void History_keeps_only_the_last_twenty_checks()
    {
        var (monitor, _) = Fake(Enumerable.Repeat(Ok(), 25).ToArray());
        var at = T0;
        for (var i = 0; i < 25; i++)
        {
            monitor.Tick(at);
            at = monitor.Due;
        }
        Assert.Equal(Uptime.Kept, monitor.History.Count);
        Assert.Equal(T0 + TimeSpan.FromMinutes(5), monitor.History[0].At);
    }

    [Fact]
    public void One_check_per_minute_and_a_manual_check_waits_five_seconds()
    {
        var (monitor, calls) = Fake(Ok(), Ok(), Ok());
        monitor.Tick(T0);
        monitor.Tick(T0 + TimeSpan.FromSeconds(30));
        Assert.Single(calls);
        Assert.True(monitor.Refresh(T0 + TimeSpan.FromSeconds(30)));
        monitor.Tick(T0 + TimeSpan.FromSeconds(30));
        Assert.Equal(2, calls.Count);
        Assert.False(monitor.Refresh(T0 + TimeSpan.FromSeconds(34)));
        Assert.True(monitor.Refresh(T0 + TimeSpan.FromSeconds(35)));
    }

    [Fact]
    public void Since_restarts_when_the_internet_goes_and_comes_back_without_counting_a_fall()
    {
        var (monitor, _) = Fake(Ok(), Offline, Offline, Ok());
        monitor.Tick(T0);
        monitor.Tick(T0 + Uptime.Every);
        Assert.Equal(T0 + Uptime.Every, monitor.Since);
        monitor.Tick(T0 + Uptime.Every * 2);
        Assert.Equal(T0 + Uptime.Every, monitor.Since);
        monitor.Tick(T0 + Uptime.Every * 3);
        Assert.Equal(T0 + Uptime.Every * 3, monitor.Since);
        Assert.Null(monitor.Latest);
    }

    static UptimeWidget Widget(Func<string, UptimeMonitor> monitors) =>
        new("u", new WidgetSpec { Kind = WidgetSpec.Uptime, Text = "https://exemplo.test" }, monitors);

    [Fact]
    public async Task Widgets_sharing_a_monitor_are_woken_and_updated_when_the_check_ends()
    {
        var answer = new TaskCompletionSource<UptimeProbe>();
        var monitor = new UptimeMonitor("https://exemplo.test", _ => answer.Task);
        UptimeWidget[] widgets = [Widget(_ => monitor), Widget(_ => monitor)];
        var woken = new TaskCompletionSource();
        var count = 0;
        foreach (var widget in widgets)
        {
            widget.Tick(T0);
            widget.Woke += _ => { if (++count == widgets.Length) woken.SetResult(); };
            Assert.Equal(DateTime.MaxValue, widget.Due(T0));
            Assert.Equal(Loc.T("uptimeWaiting"), widget.Change);
        }

        answer.SetResult(Ok());
        await woken.Task.WaitAsync(TimeSpan.FromSeconds(5));

        foreach (var widget in widgets)
        {
            Assert.Equal(DateTime.MinValue, widget.DueAt);
            widget.Tick(T0);
            Assert.Equal("120 ms", widget.Value);
            Assert.Equal(T0 + Uptime.Every, widget.Due(T0));
        }
    }

    [Fact]
    public void Changing_the_address_or_disposing_stops_listening_to_the_monitor()
    {
        var (old, _) = Fake(Ok(), Ok());
        var (next, _) = Fake(Ok(), Ok());
        var widget = Widget(address => address.Contains("outro") ? next : old);
        widget.Tick(T0);
        widget.SetAddress("https://outro.test", null);
        var woken = 0;
        widget.Woke += _ => woken++;

        old.Tick(T0 + Uptime.Every);
        Assert.Equal(0, woken);
        next.Tick(T0);
        Assert.Equal(1, woken);
        widget.Dispose();
        next.Tick(T0 + Uptime.Every);
        Assert.Equal(1, woken);
    }

    [Fact]
    public void Every_widget_of_the_same_address_shares_one_monitor()
    {
        Assert.Same(Uptime.For("https://exemplo.test"), Uptime.For("https://exemplo.test"));
        Assert.NotSame(Uptime.For("https://exemplo.test"), Uptime.For("https://outro.test"));
    }
}
