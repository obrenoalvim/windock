using System.Runtime.InteropServices;

namespace WinDock.Services;

static class UserIdle
{
    static readonly TimeSpan Unknown = TimeSpan.FromDays(1);

    public static TimeSpan Elapsed()
    {
        var info = new Native.LastInputInfo { Size = (uint)Marshal.SizeOf<Native.LastInputInfo>() };
        if (!Native.GetLastInputInfo(ref info)) return Unknown;
        return TimeSpan.FromMilliseconds((uint)Environment.TickCount - info.Time);
    }

    public static TimeSpan Slept()
    {
        Native.QueryUnbiasedInterruptTime(out var awake);
        return TimeSpan.FromMilliseconds(Native.GetTickCount64()) - TimeSpan.FromTicks((long)awake);
    }
}
