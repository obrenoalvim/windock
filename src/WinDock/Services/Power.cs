using System.Diagnostics;
using System.IO;
using System.Windows.Threading;

namespace WinDock.Services;

public enum PowerAction { Lock, Suspend, SignOut, Restart, Shutdown }

public enum PowerEvent { None, Armed, Warn, Done, Refused, Missed, Postponed }

public sealed class Power(Func<PowerAction, bool> run, Func<long> clock, Action<TimeSpan?, Action>? wake = null, Func<bool>? busy = null)
{
    public const long ConfirmMs = 5_000;
    public const long GapMs = 700;
    public const long WarnMs = 60_000;
    public const long LateMs = 30_000;
    const long MinuteMs = 60_000;
    const long SlackMs = 15;
    public const int ExtendMinutes = 15;
    public const int MaxMinutes = 720;
    public static readonly int[] Options = [15, 30, 45, 60, 90, 120];
    public static readonly PowerAction[] Choices = [PowerAction.Shutdown, PowerAction.Suspend, PowerAction.Lock];

    public static bool ValidMinutes(int minutes) => minutes is >= 1 and <= MaxMinutes;

    public static Power Shared { get; } = new(Execute, Native.GetTickCount64, Timer(), BusyFullScreen);

    public static readonly TimeSpan AwayAfter = TimeSpan.FromMinutes(10);

    public static bool Busy(bool fullScreen, TimeSpan idle) => fullScreen && idle < AwayAfter;

    public static bool BusyFullScreen() => Busy(WindowPlaces.FullscreenInFront(), UserIdle.Elapsed());

    PowerAction? armed;
    long armedAt;
    long pressedAt;
    long? endsAt;
    PowerAction scheduled = PowerAction.Shutdown;
    bool warned;

    public event Action? Changed;
    public event Action<PowerEvent>? Reported;

    public long Now => clock();

    public PowerAction? Pending(long now) => armed is { } action && now - armedAt < ConfirmMs ? action : null;

    public TimeSpan ConfirmLeft(long now) => TimeSpan.FromMilliseconds(Pending(now) is null ? 0 : armedAt + ConfirmMs - now);

    public PowerEvent Press(PowerAction action, long now)
    {
        if (action is PowerAction.Lock or PowerAction.Suspend) return Run(action);
        var quiet = now - pressedAt;
        pressedAt = now;
        if (Pending(now) == action)
        {
            if (quiet < GapMs) return PowerEvent.None;
            armed = null;
            return Run(action);
        }
        armed = action;
        armedAt = now;
        Changed?.Invoke();
        return PowerEvent.Armed;
    }

    public PowerAction? ScheduledAction => endsAt is null ? null : scheduled;

    public bool Warning => endsAt is not null && warned;

    public bool Postponed { get; private set; }

    public void Schedule(PowerAction action, int minutes, long now)
    {
        endsAt = now + minutes * MinuteMs;
        scheduled = action;
        warned = false;
        Postponed = false;
        Tick(now);
    }

    public void Extend(long now)
    {
        if (endsAt is not { } end) return;
        endsAt = Math.Max(end, now) + ExtendMinutes * MinuteMs;
        warned = false;
        Postponed = false;
        Tick(now);
    }

    public void Cancel()
    {
        endsAt = null;
        warned = false;
        Postponed = false;
        Arm();
        Changed?.Invoke();
    }

    public TimeSpan? Left(long now) => endsAt is { } end ? TimeSpan.FromMilliseconds(Math.Max(0, end - now)) : null;

    public PowerEvent Tick(long now)
    {
        if (endsAt is not { } end) return PowerEvent.None;
        var result = PowerEvent.None;
        if (now >= end)
        {
            if (!warned || now - end > LateMs)
            {
                endsAt = null;
                Postponed = false;
                result = Report(PowerEvent.Missed);
            }
            else if (busy?.Invoke() == true)
            {
                endsAt = now + ExtendMinutes * MinuteMs;
                warned = false;
                Postponed = true;
                result = Report(PowerEvent.Postponed);
            }
            else
            {
                endsAt = null;
                Postponed = false;
                result = Run(scheduled);
            }
        }
        else if (!warned && end - now <= WarnMs)
        {
            warned = true;
            result = Report(PowerEvent.Warn);
        }
        Arm();
        Changed?.Invoke();
        return result;
    }

    PowerEvent Run(PowerAction action) => run(action) ? PowerEvent.Done : Report(PowerEvent.Refused);

    PowerEvent Report(PowerEvent result)
    {
        Reported?.Invoke(result);
        return result;
    }

    void Arm()
    {
        if (wake is null) return;
        TimeSpan? wait = null;
        if (endsAt is { } end)
        {
            var left = Math.Max(0, end - clock());
            var step = left % MinuteMs;
            wait = TimeSpan.FromMilliseconds((step == 0 && left > 0 ? MinuteMs : step) + SlackMs);
        }
        wake(wait, () => Tick(clock()));
    }

    static Action<TimeSpan?, Action> Timer()
    {
        var timer = new DispatcherTimer();
        Action? due = null;
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            due?.Invoke();
        };
        return (wait, then) =>
        {
            timer.Stop();
            due = then;
            if (wait is not { } span) return;
            timer.Interval = span;
            timer.Start();
        };
    }

    static bool Execute(PowerAction action) => action switch
    {
        PowerAction.Lock => Native.LockWorkStation(),
        PowerAction.Suspend => Native.SetSuspendState(false, false, false),
        PowerAction.SignOut => Shutdown("/l"),
        PowerAction.Restart => Shutdown("/r /t 0"),
        _ => Shutdown("/s /t 0")
    };

    static bool Shutdown(string args)
    {
        using var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), args) { UseShellExecute = false, CreateNoWindow = true });
        if (process is null) return false;
        process.WaitForExit();
        return process.ExitCode == 0;
    }
}
