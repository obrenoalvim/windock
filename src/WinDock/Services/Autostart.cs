using Microsoft.Win32;

namespace WinDock.Services;

public static class Autostart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    const string Name = "WinDock";

    public static string Command(string exe) => $"\"{exe}\" --tray";

    public static bool IsApproved(byte[]? flags) => flags is not { Length: > 0 } || (flags[0] & 1) == 0;

    public static bool Enabled
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(RunKey);
            if (run?.GetValue(Name) is null) return false;
            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey);
            return IsApproved(approved?.GetValue(Name) as byte[]);
        }
        set
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (key is null) return;
            if (value && Environment.ProcessPath is { } exe)
            {
                key.SetValue(Name, Command(exe));
                using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true);
                approved?.DeleteValue(Name, throwOnMissingValue: false);
            }
            else if (!value) key.DeleteValue(Name, throwOnMissingValue: false);
        }
    }
}
