using System.Runtime.InteropServices;
using CozyKit;
using Microsoft.Win32;

namespace SkyDrift;

/// Carries out what other programs ask for: skydrift:// links (a shortcut, the Run box, PowerToys,
/// AutoHotkey, a script, a browser). Everything goes through the same settings and toy actions the
/// panel uses (docs/CHANGE_PLAN.md, 2.8). Twin of RemoteControl.swift.
///
/// Windows starts a new SkyDrift.exe for every link, so a second copy hands its link to the one already
/// running (WM_COPYDATA to its hidden control window) and quits.
internal sealed class RemoteControl : ServiceObject
{
    public static readonly RemoteControl shared = new();

    /// Set by a Focus filter on the Mac: the snow rests while that Focus is on. Windows has no Focus
    /// filters for other apps, so only `setFocusFilter` changes it.
    bool _focusFilterPaused;
    public bool focusFilterPaused { get => _focusFilterPaused; private set => Publish(ref _focusFilterPaused, value); }

    /// Shows the licence window (the Mac's `LicenceWindow.shared.show()`). Set by the UI.
    public Action? showLicence { get; set; }
    /// Opens the main window at a page ("home", "toys", "scenes"…; null for home), the Mac's
    /// `MainWindow.shared.show(_:)`. Set by the UI.
    public Action<string?>? showMainWindow { get; set; }

    /// WM_COPYDATA's dwData for a link: 'SKYD'.
    const nuint copyDataLink = 0x534B_5944;
    const string controlClass = "SkyDriftControl";

    public void open(IEnumerable<string> urls)
    {
        foreach (var url in urls)
        {
            if (RemoteCommand.parse(url) is not { } command)
            {
                Log.Write($"Ignored link {url}");
                continue;
            }
            run(command);
        }
    }

    public void open(IEnumerable<Uri> urls) => open(urls.Select(u => u.OriginalString));

    public void run(RemoteCommand command)
    {
        var licence = LicenceManager.shared;
        if (!licence.runs)
        {
            showLicence?.Invoke();
            return;
        }
        var settings = AppSettings.shared;
        switch (command)
        {
            case RemoteCommand.Snow snow:
                settings.snowEnabled = snow.value ?? !settings.snowEnabled;
                break;
            case RemoteCommand.Weather weather:
                if (Enum.TryParse<AppSettings.Weather>(weather.name, out var w)) settings.weather = w;
                settings.snowEnabled = true;
                break;
            case RemoteCommand.Intensity intensity:
                settings.intensity = intensity.value;
                settings.snowEnabled = true;
                break;
            case RemoteCommand.ToyCommand toy:
                play(toy.value);
                break;
            case RemoteCommand.Focus focus:
                var scheduler = SnowScheduler.shared;
                if ((focus.value ?? !scheduler.focusRunning) != scheduler.focusRunning) scheduler.toggleFocus();
                break;
            case RemoteCommand.Preset preset:
                if (WeatherPreset.named(preset.id) is { } found) settings.apply(found);
                break;
            case RemoteCommand.Open open:
                showMainWindow?.Invoke(open.page);
                break;
        }
        App.WakeFrames();
    }

    public void setFocusFilter(bool paused)
    {
        if (focusFilterPaused != paused) focusFilterPaused = paused;
    }

    static void play(RemoteCommand.Toy toy)
    {
        var actions = AppActions.shared;
        switch (toy)
        {
            case RemoteCommand.Toy.santa: actions.perform(AppAction.callSanta); break;
            case RemoteCommand.Toy.plough: actions.perform(AppAction.plough); break;
            case RemoteCommand.Toy.bury: if (!actions.running.Contains(AppAction.bury)) actions.perform(AppAction.bury); break;
            case RemoteCommand.Toy.digout: if (actions.running.Contains(AppAction.bury)) actions.perform(AppAction.bury); break;
            case RemoteCommand.Toy.fox: actions.perform(AppAction.sendFox); break;
            case RemoteCommand.Toy.snowman: actions.perform(AppAction.snowman); break;
            case RemoteCommand.Toy.gingerbread: actions.perform(AppAction.gingerbread); break;
            case RemoteCommand.Toy.fight: actions.perform(AppAction.snowballFight); break;
            case RemoteCommand.Toy.frost: actions.perform(AppAction.frost); break;
            case RemoteCommand.Toy.clear: actions.perform(AppAction.clearSnow); break;
        }
    }

    // MARK: Windows: the URL scheme and the running copy

    /// The skydrift:// links in a command line.
    public static List<string> links(string[] args) =>
        args.Where(a => a.StartsWith(RemoteCommand.scheme + ":", StringComparison.OrdinalIgnoreCase)).ToList();

    /// Registers skydrift:// for this user (HKCU\Software\Classes\skydrift), pointing at this exe. Called
    /// at every launch, so a moved or updated SkyDrift.exe takes the links over. No administrator rights.
    public static void registerScheme()
    {
        var exe = Environment.ProcessPath;
        if (exe is null || !Path.GetFileName(exe).Equals("SkyDrift.exe", StringComparison.OrdinalIgnoreCase)) return;
        try
        {
            var command = $"\"{exe}\" \"%1\"";
            using var root = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + RemoteCommand.scheme, writable: true);
            using (var current = root.OpenSubKey(@"shell\open\command"))
            {
                if (current?.GetValue(null) as string == command) return;
            }
            root.SetValue(null, "URL:SkyDrift");
            root.SetValue("URL Protocol", "");
            using (var icon = root.CreateSubKey("DefaultIcon")) icon.SetValue(null, $"\"{exe}\",0");
            using (var open = root.CreateSubKey(@"shell\open\command")) open.SetValue(null, command);
        }
        catch (Exception e) { Log.Write($"skydrift:// not registered: {e.Message}"); }
    }

    /// For App.Main when SkyDrift is already running (the single-instance mutex is taken): hands the
    /// links on the command line to the running copy, or asks it to open its window when there are none
    /// (a double-click on SkyDrift.exe). Returns true if the running copy took them.
    public static unsafe bool forwardToRunningInstance(string[] args)
    {
        var target = Native.FindWindowW(controlClass, null);
        if (target == 0) return false;
        // Let the running copy bring a window forward; Windows only allows that to the program in front.
        Native.GetWindowThreadProcessId(target, out var pid);
        Native.AllowSetForegroundWindow(pid);
        var found = links(args);
        if (found.Count == 0) found.Add(RemoteCommand.open(null).url.OriginalString);
        var ok = true;
        foreach (var link in found)
        {
            fixed (char* text = link)
            {
                var data = new Native.COPYDATASTRUCT
                {
                    dwData = copyDataLink,
                    cbData = (uint)(link.Length * sizeof(char)),
                    lpData = (nint)text,
                };
                ok &= Native.SendMessageTimeoutW(target, Native.WM_COPYDATA, 0, ref data, Native.SMTO_ABORTIFHUNG, 5000, out _) != 0;
            }
        }
        return ok;
    }

    /// At launch: listens for links from later copies, and runs the links this copy was started with.
    public void start(string[] args)
    {
        App.controlMessages[Native.WM_COPYDATA] = (_, lParam) =>
        {
            unsafe
            {
                var data = (Native.COPYDATASTRUCT*)lParam;
                if (data is null || data->dwData != copyDataLink || data->cbData > 64 * 1024) return 0;
                // Copy it now: the memory belongs to the sender and is only valid during the message.
                var link = new string((char*)data->lpData, 0, (int)(data->cbData / sizeof(char)));
                App.wpf?.Dispatcher.BeginInvoke(() => open([link]));
                return 1;
            }
        };
        var found = links(args);
        if (found.Count > 0) open(found);
    }
}
