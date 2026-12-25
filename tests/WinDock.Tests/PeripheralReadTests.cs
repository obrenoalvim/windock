using WinDock.Services;

namespace WinDock.Tests;

public class PeripheralReadTests
{
    static readonly Peripheral Mouse = new("Mouse", PeripheralKind.Mouse, 40, false);

    [Fact]
    public void Bluetooth_level_outside_0_to_100_is_dropped()
    {
        Assert.Equal(0, Peripherals.BluetoothLevel((byte)0));
        Assert.Equal(100, Peripherals.BluetoothLevel((byte)100));
        Assert.Null(Peripherals.BluetoothLevel((byte)101));
        Assert.Null(Peripherals.BluetoothLevel((byte)255));
        Assert.Null(Peripherals.BluetoothLevel(null));
    }

    [Fact]
    public async Task A_source_that_never_answers_does_not_hold_the_read()
    {
        var never = new TaskCompletionSource<IReadOnlyList<Peripheral>>();
        var found = await Peripherals
            .ReadAsync(() => never.Task, () => Task.FromResult<IReadOnlyList<Peripheral>>([Mouse]), TimeSpan.FromMilliseconds(50))
            .WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal([Mouse], found);
    }
}
