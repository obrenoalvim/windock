namespace WinDock.Services;

public sealed class NoticeSound(Action play)
{
    static readonly TimeSpan Gap = TimeSpan.FromSeconds(2);

    DateTime? last;

    public static bool ShouldPlay(bool enabled, bool confirmation, DateTime? last, DateTime now) =>
        enabled && !confirmation && (last is not { } at || now < at || now - at >= Gap);

    public void Ring(bool enabled, bool confirmation, DateTime now)
    {
        if (!ShouldPlay(enabled, confirmation, last, now)) return;
        last = now;
        play();
    }
}
