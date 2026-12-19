using System.Windows.Threading;
using Microsoft.Win32;

namespace SkyDrift;

/// Notices when a camera or microphone is in use (a call, a recording) so the snow can fade out of
/// the way. Reads what Windows records for its privacy indicator (the CapabilityAccessManager consent
/// store: an app whose LastUsedTimeStop is 0 is using the device now), so no camera or microphone
/// permission is needed or requested. Polls every two seconds while someone is watching it. Twin of
/// CallMonitor.swift.
internal sealed class CallMonitor : ServiceObject
{
    public static readonly CallMonitor shared = new();

    bool _cameraInUse;
    public bool cameraInUse { get => _cameraInUse; private set => Publish(ref _cameraInUse, value); }
    bool _microphoneInUse;
    public bool microphoneInUse { get => _microphoneInUse; private set => Publish(ref _microphoneInUse, value); }
    public bool inCall => cameraInUse || microphoneInUse;

    DispatcherTimer? timer;

    bool _watching;
    public bool watching
    {
        get => _watching;
        set
        {
            if (value == _watching) return;
            _watching = value;
            if (value)
            {
                poll();
                timer = new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Background, (_, _) => poll(),
                                            Dispatcher.CurrentDispatcher);
                timer.Start();
            }
            else
            {
                timer?.Stop();
                timer = null;
                cameraInUse = false;
                microphoneInUse = false;
            }
        }
    }

    void poll()
    {
        var camera = isCameraRunning();
        var microphone = isMicrophoneRunning();
        if (camera != cameraInUse) cameraInUse = camera;
        if (microphone != microphoneInUse) microphoneInUse = microphone;
    }

    const string consentStore = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";

    /// True if any program is recording from a microphone now. As on the Mac, a headset's microphone
    /// held open by a call app counts even while muted.
    public static bool isMicrophoneRunning() => inUse("microphone");

    public static bool isCameraRunning() => inUse("webcam");

    /// Store apps are subkeys of the capability; desktop programs are under its "NonPackaged" subkey.
    /// Programs that run for every user record under HKLM, so both hives are read.
    static bool inUse(string capability)
    {
        foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            try
            {
                using var root = hive.OpenSubKey(consentStore + capability);
                if (root is null) continue;
                if (anyRunning(root)) return true;
                using var desktop = root.OpenSubKey("NonPackaged");
                if (desktop is not null && anyRunning(desktop)) return true;
            }
            catch (Exception) { }
        }
        return false;
    }

    static bool anyRunning(RegistryKey parent)
    {
        foreach (var name in parent.GetSubKeyNames())
        {
            if (name == "NonPackaged") continue;
            using var app = parent.OpenSubKey(name);
            if (app is null) continue;
            if (app.GetValue("LastUsedTimeStart") is long start && start != 0
                && app.GetValue("LastUsedTimeStop") is long stop && stop == 0)
                return true;
        }
        return false;
    }
}

/// The program in front, for per-program exclusions (AppSettings.excludedApps holds names like
/// "zoom.exe"). Told by a foreground WinEvent, which reports only which window came forward.
internal sealed class FrontApp : ServiceObject
{
    public static readonly FrontApp shared = new();

    /// The front program's file name in lower case ("zoom.exe"); the Mac's bundle identifier.
    string? _bundleID;
    public string? bundleID { get => _bundleID; private set => Publish(ref _bundleID, value); }

    readonly Native.WinEventProc proc;
    nint hook;

    FrontApp()
    {
        proc = (_, _, hwnd, _, _, _, _) => foregroundChanged(hwnd);
        _bundleID = programName(Native.GetForegroundWindow());
        // Out of context: the event is posted to this (UI) thread's message loop; nothing runs in other programs.
        hook = Native.SetWinEventHook(Native.EVENT_SYSTEM_FOREGROUND, Native.EVENT_SYSTEM_FOREGROUND, 0, proc, 0, 0,
                                      Native.WINEVENT_OUTOFCONTEXT | Native.WINEVENT_SKIPOWNPROCESS);
        App.onQuit.Add(() =>
        {
            if (hook != 0) Native.UnhookWinEvent(hook);
            hook = 0;
        });
    }

    void foregroundChanged(nint hwnd)
    {
        // Activating ourselves (the panel, an effect) never counts as switching programs; the hook skips
        // our own process.
        if (programName(hwnd) is { } name) bundleID = name;
    }

    static unsafe string? programName(nint hwnd)
    {
        if (hwnd == 0) return null;
        Native.GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == 0 || pid == Native.GetCurrentProcessId()) return null;
        var process = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (process == 0) return null;
        try
        {
            var buffer = stackalloc char[1024];
            uint size = 1024;
            if (!Native.QueryFullProcessImageNameW(process, 0, buffer, ref size)) return null;
            return Path.GetFileName(new string(buffer, 0, (int)size)).ToLowerInvariant();
        }
        finally { Native.CloseHandle(process); }
    }
}
