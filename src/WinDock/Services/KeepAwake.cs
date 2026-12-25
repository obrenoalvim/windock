namespace WinDock.Services;

public sealed class KeepAwake(Func<uint, uint> setState)
{
    const uint Continuous = 0x80000000, SystemRequired = 0x1, DisplayRequired = 0x2;
    static readonly TimeSpan?[] Lengths = [TimeSpan.FromMinutes(30), TimeSpan.FromHours(1), TimeSpan.FromHours(2), TimeSpan.FromHours(4), null];

    public static KeepAwake Shared { get; } = new(Native.SetThreadExecutionState);

    int holders;
    int step = Lengths.Length - 1;

    public bool On { get; private set; }
    public DateTime? Until { get; private set; }
    public event Action? Changed;

    public void Toggle()
    {
        if (On) Stop();
        else Start();
        Changed?.Invoke();
    }

    public void Wheel(int steps, DateTime now)
    {
        if (!On) return;
        step = Math.Clamp(step + steps, 0, Lengths.Length - 1);
        Until = Lengths[step] is { } length ? now.ToUniversalTime() + length : null;
        Changed?.Invoke();
    }

    public bool Expire(DateTime now)
    {
        if (!On || Until is not { } end || now.ToUniversalTime() < end) return false;
        Stop();
        return true;
    }

    public void Hold() => holders++;

    public void Release()
    {
        if (holders > 0 && --holders == 0) Stop();
    }

    void Start()
    {
        On = true;
        step = Lengths.Length - 1;
        Until = null;
        Apply();
    }

    void Stop()
    {
        On = false;
        Until = null;
        Apply();
    }

    void Apply() => setState(On ? Continuous | SystemRequired | DisplayRequired : Continuous);
}
