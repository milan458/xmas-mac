using Microsoft.Win32;

namespace SkyDrift;

/// Open at sign-in, through the current user's Run key (HKCU\Software\Microsoft\Windows\CurrentVersion\Run,
/// value "SkyDrift"): no administrator rights, and it shows in Settings > Apps > Startup and Task
/// Manager's Startup apps, where the user can turn it off. Twin of LoginItem.swift.
internal static class LoginItem
{
    const string runKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    /// Where Task Manager and Settings record a startup entry the user turned off.
    const string approvedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    const string valueName = "SkyDrift";

    /// The command Windows runs at sign-in.
    static string? command => Environment.ProcessPath is { } exe ? $"\"{exe}\"" : null;

    /// Registered, and not turned off in Task Manager or Settings.
    public static bool isEnabled => registered && !disabledByUser;

    /// Windows' stand-in for "needs approval in System Settings": the entry is there but the user turned
    /// it off in Task Manager or Settings > Apps > Startup, which only they can undo.
    public static bool needsApproval => registered && disabledByUser;

    static bool registered
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(runKey);
            return key?.GetValue(valueName) is string value
                && command is { } mine && string.Equals(value, mine, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// StartupApproved holds 12 bytes per entry; an odd first byte (3) means turned off.
    static bool disabledByUser
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(approvedKey);
            return key?.GetValue(valueName) is byte[] { Length: > 0 } state && (state[0] & 1) != 0;
        }
    }

    /// Returns an error message if the change failed.
    public static string? set(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(runKey, writable: true);
            if (enabled)
            {
                if (command is not { } run || !canRegister) return "SkyDrift can only open at sign-in from its installed copy.";
                key.SetValue(valueName, run, RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue(valueName, throwOnMissingValue: false);
            }
            return null;
        }
        catch (Exception e)
        {
            return e.Message;
        }
    }

    /// Only the app itself, not the screen saver copy or a development build run by `dotnet`.
    static bool canRegister
    {
        get
        {
            var exe = Environment.ProcessPath ?? "";
            return Path.GetFileName(exe).Equals("SkyDrift.exe", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// At launch: makes the Run entry follow the "Open at sign-in" setting (AppSettings.launchAtLogin),
    /// and moves it along if SkyDrift.exe was moved. A user who turned it off in Task Manager stays off.
    public static void applySetting()
    {
        if (!canRegister) return;
        var want = AppSettings.shared.launchAtLogin;
        bool present;
        using (var key = Registry.CurrentUser.OpenSubKey(runKey)) present = key?.GetValue(valueName) is string;
        if (want && !registered) set(true);
        else if (!want && present) set(false);
    }
}
