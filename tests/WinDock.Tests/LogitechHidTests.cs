using System.Text;
using WinDock.Services;

namespace WinDock.Tests;

public class LogitechHidTests
{
    [Fact]
    public async Task Name_stops_when_the_device_answers_with_an_empty_part()
    {
        var asks = 0;
        var name = await LogitechHid.NameBytes(12, _ =>
        {
            if (++asks > 50) throw new InvalidOperationException("the name loop never stopped");
            return Task.FromResult<byte[]?>([]);
        });
        Assert.Empty(name);
        Assert.Equal(1, asks);
    }

    [Fact]
    public async Task Name_joins_the_parts_and_stops_at_the_announced_length()
    {
        var asks = 0;
        var name = await LogitechHid.NameBytes(7, offset =>
        {
            asks++;
            return Task.FromResult<byte[]?>(Encoding.ASCII.GetBytes("Mouse Pro".Substring(offset, 4)));
        });
        Assert.Equal("Mouse P", Encoding.ASCII.GetString([.. name]));
        Assert.Equal(2, asks);
    }

    [Theory]
    [InlineData(new byte[] { 80, 0, 0 }, 80, false)]
    [InlineData(new byte[] { 0, 0x04, 1 }, 50, true)]
    public void Unified_battery_reads_the_percent_and_charging(byte[] status, int percent, bool charging) =>
        Assert.Equal<(int Percent, bool Charging)?>((percent, charging), LogitechHid.Unified(status));

    [Fact]
    public void Unified_battery_rejects_a_percent_above_100() =>
        Assert.Null(LogitechHid.Unified([200, 0, 0]));

    [Fact]
    public void Legacy_battery_reads_1_to_100_and_rejects_the_rest()
    {
        Assert.Equal<(int Percent, bool Charging)?>((100, true), LogitechHid.Legacy([100, 0, 4]));
        Assert.Equal<(int Percent, bool Charging)?>((1, false), LogitechHid.Legacy([1, 0, 0]));
        Assert.Null(LogitechHid.Legacy([0, 0, 0]));
        Assert.Null(LogitechHid.Legacy([101, 0, 0]));
    }

    [Fact]
    public async Task A_write_that_never_finishes_is_given_up()
    {
        var sent = await LogitechHid.Send(new StuckStream(), new byte[7], TimeSpan.FromMilliseconds(50)).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(sent);
    }

    sealed class StuckStream : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            new(new TaskCompletionSource().Task);

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            new TaskCompletionSource().Task;
    }
}
