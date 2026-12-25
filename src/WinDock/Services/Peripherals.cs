using Windows.Devices.Enumeration;

namespace WinDock.Services;

public enum PeripheralKind { Keyboard, Mouse, Headset, Gamepad, Other }

public sealed record Peripheral(string Name, PeripheralKind Kind, int Percent, bool Charging);

public static class Peripherals
{
    const string BluetoothDevices = "System.Devices.ClassGuid:=\"{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}\"";
    const string BatteryLevel = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";
    const string DeviceClass = "{2BD67D8B-8BEB-48D5-87E0-6CDA3428040A} 4";

    static readonly TimeSpan Limit = TimeSpan.FromMinutes(3);

    public static Task<IReadOnlyList<Peripheral>> ReadAsync() => ReadAsync(LogitechHid.ReadAsync, Bluetooth, Limit);

    public static async Task<IReadOnlyList<Peripheral>> ReadAsync(
        Func<Task<IReadOnlyList<Peripheral>>> logitech, Func<Task<IReadOnlyList<Peripheral>>> bluetooth, TimeSpan limit)
    {
        var usb = await Safely(logitech, limit).ConfigureAwait(false);
        var wireless = await Safely(bluetooth, limit).ConfigureAwait(false);
        return [.. usb.Concat(wireless).DistinctBy(p => p.Name, StringComparer.OrdinalIgnoreCase)];
    }

    static async Task<IReadOnlyList<Peripheral>> Safely(Func<Task<IReadOnlyList<Peripheral>>> read, TimeSpan limit)
    {
        try { return await read().WaitAsync(limit).ConfigureAwait(false); }
        catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { return []; }
    }

    static async Task<IReadOnlyList<Peripheral>> Bluetooth()
    {
        var devices = await DeviceInformation.FindAllAsync(BluetoothDevices, [BatteryLevel, DeviceClass], DeviceInformationKind.Device).AsTask().ConfigureAwait(false);
        return [.. devices
            .Select(d => (Device: d, Level: BluetoothLevel(d.Properties.TryGetValue(BatteryLevel, out var raw) ? raw : null)))
            .Where(d => d.Level is not null)
            .Select(d => new Peripheral(d.Device.Name, KindOfClass(d.Device.Properties.TryGetValue(DeviceClass, out var c) && c is uint cod ? cod : 0),
                d.Level!.Value, false))];
    }

    public static int? BluetoothLevel(object? raw) => raw is byte level && level <= 100 ? level : null;

    public static PeripheralKind KindOfClass(uint classOfDevice) => ((classOfDevice >> 8) & 0x1F, (classOfDevice >> 6) & 0x03) switch
    {
        (0x04, _) => PeripheralKind.Headset,
        (0x05, 0x01) => PeripheralKind.Keyboard,
        (0x05, 0x02 or 0x03) => PeripheralKind.Mouse,
        (0x05, _) => PeripheralKind.Gamepad,
        _ => PeripheralKind.Other
    };

    public static string Glyph(PeripheralKind kind) => kind switch
    {
        PeripheralKind.Keyboard => "",
        PeripheralKind.Mouse => "",
        PeripheralKind.Headset => "",
        PeripheralKind.Gamepad => "",
        _ => ""
    };
}
