using System.Diagnostics;
using Microsoft.Win32;

namespace SkyDrift;

/// How Windows started SkyDrift when it runs as the screen saver (SkyDrift.scr):
/// `/s` shows it full screen, `/p <hwnd>` draws it in the little preview window of the Screen Saver
/// Settings dialog, `/c` (or `/c:<hwnd>`, or no argument at all) opens its options.
internal abstract record ScreenSaverMode
{
    private ScreenSaverMode() { }
    public sealed record Run : ScreenSaverMode;
    public sealed record Preview(nint parent) : ScreenSaverMode;
    public sealed record Configure(nint parent) : ScreenSaverMode;
}

/// Puts SkyDrift's screen saver in place straight from the app (no installer prompt), keeps it up to
/// date when the app is updated, and opens the Screen Saver Settings dialog for the rest. Twin of
/// ScreenSaverInstaller.swift.
///
/// A Windows screen saver is a program named .scr that takes `/s`, `/p` and `/c`. SkyDrift's is a copy
/// of SkyDrift.exe at %LOCALAPPDATA%\SkyDrift\SkyDrift.scr (the same program: App.Main sees the
/// arguments and runs as the saver). Unlike the Mac, Windows lets an app choose the screen saver for
/// its user (HKCU\Control Panel\Desktop, SCRNSAVE.EXE), so installing also picks it; the one it
/// replaced is remembered and put back on removal. The wait before it starts stays the user's choice.
internal sealed class ScreenSaverInstaller : ServiceObject
{
    public static readonly ScreenSaverInstaller shared = new();

    public enum State
    {
        /// Not the packaged single-file SkyDrift.exe (a development build): there is nothing to copy.
        unavailable,
        notInstalled,
        /// Installed from an older SkyDrift.
        outdated,
        installed,
    }

    State _state = State.unavailable;
    public State state { get => _state; private set => Publish(ref _state, value); }
    string? _message;
    public string? message { get => _message; private set => Publish(ref _message, value); }

    const string desktopKey = @"Control Panel\Desktop";
    const string saverValue = "SCRNSAVE.EXE";

    sealed class Stored
    {
        /// SCRNSAVE.EXE before SkyDrift's was picked ("" when there was none).
        public string? previousSaver { get; set; }
    }

    const string storeFile = "screensaver.json";

    /// SkyDrift.exe, when it is a whole program on its own (a single-file publish) that can be copied.
    public string? bundled
    {
        get
        {
            var exe = Environment.ProcessPath;
            if (exe is null || !File.Exists(exe)) return null;
            if (!Path.GetExtension(exe).Equals(".exe", StringComparison.OrdinalIgnoreCase)) return null;
            // A development build keeps its code in SkyDrift.dll beside the exe; a copy of the exe alone won't run.
            if (File.Exists(Path.Combine(AppContext.BaseDirectory, "SkyDrift.dll"))) return null;
            return exe;
        }
    }

    public static string installedPath => Path.Combine(Log.folder, "SkyDrift.scr");

    /// SkyDrift is the screen saver Windows will start.
    public bool isChosen
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(desktopKey);
            return key?.GetValue(saverValue) is string chosen && samePath(chosen, installedPath);
        }
    }

    ScreenSaverInstaller() => refresh();

    public void refresh()
    {
        if (bundled is not { } source)
        {
            state = State.unavailable;
            return;
        }
        if (!File.Exists(installedPath))
        {
            state = State.notInstalled;
            return;
        }
        state = fingerprint(installedPath) == fingerprint(source) ? State.installed : State.outdated;
        Announce(nameof(isChosen));
    }

    /// Copies SkyDrift.exe to SkyDrift.scr, replacing an older copy, and makes it this user's screen saver.
    public bool install(bool choose = true)
    {
        message = null;
        if (bundled is not { } source)
        {
            message = "The screen saver is only in the packaged app.";
            return false;
        }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(installedPath)!);
            // Copy beside the old one first, so a failed copy never leaves no saver at all.
            var staging = Path.Combine(Path.GetDirectoryName(installedPath)!, $".SkyDrift-{Guid.NewGuid():N}.scr");
            File.Copy(source, staging);
            File.Move(staging, installedPath, overwrite: true);
            if (choose) select();
            refresh();
            return true;
        }
        catch (Exception e)
        {
            message = $"Could not install the screen saver: {e.Message}";
            refresh();
            return false;
        }
    }

    /// On launch: an installed saver from an older version is replaced, so its scenes and fixes
    /// arrive with the app update. Nothing is installed that was not there before, and the choice of
    /// screen saver is left as it is.
    public void updateIfInstalled()
    {
        refresh();
        if (state == State.outdated) install(choose: false);
    }

    public void uninstall()
    {
        message = null;
        try
        {
            if (isChosen)
            {
                var previous = ServiceStore.Load<Stored>(storeFile)?.previousSaver;
                using var key = Registry.CurrentUser.CreateSubKey(desktopKey, writable: true);
                if (!string.IsNullOrEmpty(previous) && File.Exists(previous)) key.SetValue(saverValue, previous);
                else key.DeleteValue(saverValue, throwOnMissingValue: false);
                notifyShell(active: !string.IsNullOrEmpty(previous) && File.Exists(previous));
            }
            ServiceStore.Delete(storeFile);
            if (File.Exists(installedPath)) File.Delete(installedPath);
        }
        catch (Exception e)
        {
            message = $"Could not remove the screen saver: {e.Message}";
        }
        refresh();
    }

    /// Makes SkyDrift.scr this user's screen saver, remembering the one it replaces.
    public void select()
    {
        using var key = Registry.CurrentUser.CreateSubKey(desktopKey, writable: true);
        var before = key.GetValue(saverValue) as string ?? "";
        if (!samePath(before, installedPath) && ServiceStore.Load<Stored>(storeFile) is null)
            ServiceStore.Save(storeFile, new Stored { previousSaver = before });
        // Windows reads this path with spaces badly on some versions; the short 8.3 form has none.
        key.SetValue(saverValue, shortPath(installedPath));
        // The wait is the user's; only a profile that never had one gets ten minutes, or nothing would start.
        if (key.GetValue("ScreenSaveTimeOut") is null) key.SetValue("ScreenSaveTimeOut", "600");
        key.SetValue("ScreenSaveActive", "1");
        notifyShell(active: true);
        Announce(nameof(isChosen));
    }

    /// Control Panel's Screen Saver Settings, where the wait and "On resume, display logon screen" are.
    public void openSystemSettings()
    {
        try { Process.Start(new ProcessStartInfo("control.exe", "desk.cpl,,@screensaver") { UseShellExecute = true }); }
        catch (Exception e) { message = $"Could not open Screen Saver Settings: {e.Message}"; }
    }

    /// Starts SkyDrift's screen saver now.
    public void startNow()
    {
        try
        {
            if (!File.Exists(installedPath) && !install()) return;
            Process.Start(new ProcessStartInfo(installedPath, "/s") { UseShellExecute = false });
        }
        catch (Exception e)
        {
            message = $"Could not start the screen saver: {e.Message}";
        }
    }

    // MARK: Running as the saver

    /// True when this process is the installed screen saver (its file ends in .scr).
    public static bool runningAsSaver =>
        Path.GetExtension(Environment.ProcessPath ?? "").Equals(".scr", StringComparison.OrdinalIgnoreCase);

    /// Reads the screen saver arguments Windows passes: `/s`, `/p <hwnd>`, `/p:<hwnd>`, `/c`, `/c:<hwnd>`,
    /// in either case, with `-` as well as `/`. Null when the command line is not a screen saver one;
    /// a .scr started with no arguments (Explorer's "Configure") means `/c`.
    public static ScreenSaverMode? parse(string[] args)
    {
        if (args.Length == 0) return runningAsSaver ? new ScreenSaverMode.Configure(0) : null;
        var first = args[0].Trim();
        if (first.Length < 2 || (first[0] != '/' && first[0] != '-')) return null;
        var letter = char.ToLowerInvariant(first[1]);
        nint window = 0;
        var rest = first.Length > 2 ? first[2..].TrimStart(':') : (args.Length > 1 ? args[1] : "");
        if (long.TryParse(rest, out var handle)) window = (nint)handle;
        return letter switch
        {
            's' => new ScreenSaverMode.Run(),
            'p' => window != 0 ? new ScreenSaverMode.Preview(window) : null,
            'c' => new ScreenSaverMode.Configure(window),
            _ => null,
        };
    }

    // MARK: Files

    /// Size, version and date: changes whenever the program does.
    static string fingerprint(string path)
    {
        try
        {
            var info = new FileInfo(path);
            var version = FileVersionInfo.GetVersionInfo(path).FileVersion ?? "";
            return $"{info.Length}|{version}|{info.LastWriteTimeUtc.Ticks}";
        }
        catch (Exception) { return ""; }
    }

    /// The registry may hold the long path or its short 8.3 form.
    static bool samePath(string a, string b) =>
        !string.IsNullOrEmpty(a)
        && (string.Equals(a, b, StringComparison.OrdinalIgnoreCase) || string.Equals(a, shortPath(b), StringComparison.OrdinalIgnoreCase));

    static unsafe string shortPath(string path)
    {
        if (!path.Contains(' ')) return path;
        var buffer = stackalloc char[520];
        var length = Native.GetShortPathNameW(path, buffer, 520);
        return length > 0 && length < 520 ? new string(buffer, 0, (int)length) : path;
    }

    static unsafe void notifyShell(bool active) =>
        Native.SystemParametersInfoW(Native.SPI_SETSCREENSAVEACTIVE, active ? 1u : 0u, null, Native.SPIF_SENDCHANGE);
}
