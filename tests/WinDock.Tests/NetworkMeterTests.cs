using WinDock.Services;

namespace WinDock.Tests;

public class NetworkMeterTests
{
    static Dictionary<string, (long Down, long Up)> Counters(params (string Id, long Down, long Up)[] items) =>
        items.ToDictionary(i => i.Id, i => (i.Down, i.Up));

    [Fact]
    public void An_adapter_that_comes_back_does_not_count_its_old_total_as_new_traffic()
    {
        var meter = new NetworkMeter();
        var t0 = new DateTime(2026, 12, 24, 10, 0, 0);

        meter.Sample(t0, Counters(("wifi", 1_000, 100)));
        meter.Sample(t0.AddSeconds(1), Counters(("wifi", 1_500, 150)));
        var gone = meter.Sample(t0.AddSeconds(2), Counters(("wifi", 1_500, 150)));
        var back = meter.Sample(t0.AddSeconds(3), Counters(("wifi", 1_500, 150), ("vpn", 5_000_000_000, 3_000_000_000)));
        var next = meter.Sample(t0.AddSeconds(4), Counters(("wifi", 2_500, 250), ("vpn", 5_000_000_000, 3_000_000_000)));

        Assert.Equal((0.0, 0.0), gone);
        Assert.Equal((0.0, 0.0), back);
        Assert.Equal((1_000.0, 100.0), next);
    }

    [Fact]
    public void A_counter_that_goes_backwards_counts_as_no_traffic()
    {
        var meter = new NetworkMeter();
        var t0 = new DateTime(2026, 12, 24, 10, 0, 0);

        meter.Sample(t0, Counters(("wifi", 9_000, 900)));
        var reset = meter.Sample(t0.AddSeconds(1), Counters(("wifi", 200, 20)));

        Assert.Equal((0.0, 0.0), reset);
    }
}
