using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace SkyDrift;

/// SkyDrift for Windows. One UI thread runs WPF (the panel, Settings and other windows), the raw Win32
/// overlay windows and every frame, like the Mac app's main thread. A small background thread waits for
/// the desktop compositor (DwmFlush) and asks the UI thread for a frame, so frames are paced by the
/// display and cost nothing while the snow is off. Twin of AppDelegate.swift and CozyAppMain.swift.
internal static unsafe class App
{
    public static System.Windows.Application? wpf;
    public static Gpu? gpu;
    public static OverlayManager? overlays;
    static Tray? tray;
    static nint controlWindow;
    static uint taskbarCreated;
    static FrameDriver? frames;
    static double rebuildAt = -1;
    static DispatcherTimer? rebuildTimer;
    static double? smokeSeconds;
    static int frameCount;
    static int unhandledCount;

    /// Things that start with the app (services, UI); each runs once the overlays are up.
    public static readonly List<Action> onLaunch = new();
    /// Things to stop before quitting.
    public static readonly List<Action> onQuit = new();
    /// Things that hold the overlay manager and must re-attach after the GPU is rebuilt.
    public static readonly List<Action> onRebuild = new();
    /// The tray icon was clicked (left button), at a point in physical pixels. The panel sets this; the
    /// tray menu is the fallback.
    public static Action<Native.POINT>? onTrayClick;

    // Kept alive for as long as the windows use them.
    static readonly Native.WndProc overlayProc = ScreenOverlay.WindowProc;
    static readonly Native.WndProc controlProc = ControlProc;

    public static string version => typeof(App).Assembly.GetName().Version?.ToString(3) ?? "0";
    public static nint control => controlWindow;

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length >= 1 && args[0] == "--render-test")
            return RenderTest.Run(args.Length >= 2 ? args[1] : "render-test");

        smokeSeconds = args.Length >= 2 && args[0] == "--smoke" && double.TryParse(args[1], out var s) ? s : null;

        // A portable update starts the new copy while the old one is still quitting.
        Updater.waitForPreviousInstance(args);
        // Started as SkyDrift.scr by Windows: the screen saver, its preview or its options.
        if (ScreenSaverInstaller.parse(args) is { } saverMode) return 0; // SAVER: ScreenSaver.Run(saverMode) once merged

        var mutex = Native.CreateMutexW(0, true, "Local\\app.skydriftmac.skydrift");
        if (Marshal.GetLastWin32Error() == Native.ERROR_ALREADY_EXISTS && smokeSeconds is null)
        {
            // Already running: hand over any skydrift:// link (or "open the main window").
            RemoteControl.forwardToRunningInstance(args);
            return 0;
        }

        Log.Write($"SkyDrift {version} starting on {Environment.OSVersion}");
        wpf = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        wpf.DispatcherUnhandledException += (_, e) =>
        {
            Log.Write($"Unhandled: {e.Exception}");
            unhandledCount++;
            e.Handled = true;
        };
        var exitCode = 0;
        wpf.Startup += (_, _) =>
        {
            try { Launch(args); }
            catch (Exception e)
            {
                Log.Write($"Could not start: {e}");
                exitCode = 1;
                Quit();
            }
        };
        wpf.Run();
        GC.KeepAlive(mutex);
        return exitCode;
    }

    static void Launch(string[] args)
    {
        RegisterClasses();
        controlWindow = Native.CreateWindowExW(Native.WS_EX_TOOLWINDOW, "SkyDriftControl", "SkyDrift", Native.WS_POPUP,
                                               0, 0, 0, 0, 0, 0, Native.GetModuleHandleW(null), 0);
        taskbarCreated = Native.RegisterWindowMessageW("TaskbarCreated");
        Native.WTSRegisterSessionNotification(controlWindow, Native.NOTIFY_FOR_THIS_SESSION);
        tray = new Tray(controlWindow);

        gpu = new Gpu();
        frames = new FrameDriver(Dispatcher.CurrentDispatcher, Frame);
        AppSettings.shared.Changed += WakeFrames;

        // As AppDelegate.applicationDidFinishLaunching: these run licence or not.
        Try(() => FolderIcons.shared.start());
        Try(() => ScreenSaverInstaller.shared.updateIfInstalled());
        Try(() => Updater.shared.start());
        Try(() => CostMonitor.shared.start());
        Try(() => Wallpapers.shared.upgradeInstalledCopies());
        Try(RemoteControl.registerScheme);
        Try(LoginItem.applySetting);
        Try(() => _ = FrontApp.shared);
        // The windows: tray click opens the panel, the fox page hears what he is doing, links open pages.
        CompanionSystem.onStatus = (doing, asleep) => FoxStatus.shared.update(doing, asleep);
        RemoteControl.shared.showLicence = () => LicenceWindow.shared.show();
        RemoteControl.shared.showMainWindow = page =>
            MainWindow.shared.show(Enum.TryParse<MainPage>(page ?? "", true, out var p) ? p : MainPage.home);
        showMainWindow = RemoteControl.shared.showMainWindow;
        showLicence = RemoteControl.shared.showLicence;
        TrialReminder.show = (title, body) => tray?.Notify(title, body);

        // Snow runs with an active licence (or the trial): it starts the moment a key is activated, and
        // stops when the licence is removed. CI's smoke run has no licence and always runs.
        var licence = LicenceManager.shared;
        Try(licence.start);
        var wasRunning = (bool?)null;
        void Follow()
        {
            var running = smokeSeconds is not null || licence.runs;
            if (running == wasRunning) return;
            wasRunning = running;
            setRunning(running);
        }
        licence.Changed += Follow;
        Follow();
        // The panel on the tray click, the licence window with the licence, and the main window over the
        // snow on the very first launch (UIStart, as AppDelegate).
        if (smokeSeconds is null) Try(UIStart.install);
        foreach (var action in onLaunch) Try(action);
        // Links this launch was given (skydrift://...), and later ones from a second launch.
        Try(() => RemoteControl.shared.start(args));
        frames.Start();
        if (smokeSeconds is double limit)
        {
            // Exercise every action once, a second and a half apart, so CI's log shows any that throw.
            var actions = new Queue<AppAction>(new[]
            {
                AppAction.snowman, AppAction.snowball, AppAction.plough, AppAction.sendFox, AppAction.gingerbread,
                AppAction.snowballFight, AppAction.callSanta, AppAction.yeti, AppAction.decorateTree,
                AppAction.treeThief, AppAction.previewIcicles, AppAction.previewNotchPuff, AppAction.foxBall,
                AppAction.frost, AppAction.frost, AppAction.bury, AppAction.bury, AppAction.drivePlough,
                AppAction.drivePlough, AppAction.previewChristmas,
            });
            AppSettings.shared.showCampfire = true;
            AppSettings.shared.showLights = true;
            AppSettings.shared.foxCompanion = true;
            var actionTimer = new DispatcherTimer(TimeSpan.FromSeconds(1.5), DispatcherPriority.Normal, (sender, _) =>
            {
                if (actions.Count == 0) { ((DispatcherTimer)sender!).Stop(); return; }
                var action = actions.Dequeue();
                try { AppActions.shared.perform(action); Log.Write($"Smoke action {action}: ok"); }
                catch (Exception e) { Log.Write($"Smoke action {action} threw: {e}"); }
            }, Dispatcher.CurrentDispatcher);
            actionTimer.Start();
            SmokeUI.start();
            var stop = new DispatcherTimer(TimeSpan.FromSeconds(limit), DispatcherPriority.Normal, (_, _) =>
            {
                Log.Write($"Smoke run done: {frameCount} frames in {limit:0.0} s, {unhandledCount} unhandled errors; {overlays?.Describe()}");
                Quit();
            }, Dispatcher.CurrentDispatcher);
            stop.Start();
        }
    }

    /// UI entry points, set by the UI (MainWindow, LicenceWindow).
    public static Action<string?>? showMainWindow;
    public static Action? showLicence;

    static void Try(Action action)
    {
        try { action(); }
        catch (Exception e) { Log.Write($"A part of SkyDrift did not start: {e}"); }
    }

    /// Starts or stops the snow with the licence, as AppDelegate.setRunning.
    static void setRunning(bool running)
    {
        if (running)
        {
            if (overlays is not null || gpu is null) return;
            overlays = new OverlayManager(AppSettings.shared, SystemConditions.shared, gpu);
            overlays.start();
            foreach (var action in onRebuild) Try(action);
            WakeFrames();
        }
        else
        {
            overlays?.shutDown();
            overlays = null;
        }
    }

    /// The tray icon or a second launch asks for the app: the main window, or the licence window.
    public static void Reopen() => UIStart.reopen();

    /// One frame on the UI thread. Returns false when nothing needs drawing (the driver then sleeps until
    /// woken).
    static bool Frame()
    {
        if (overlays is null) return false;
        var now = Clock.now;
        try
        {
            overlays.Frame(now);
            frameCount++;
            if (frames is not null) frames.framesPerSecond = overlays.currentConfig.framesPerSecond;
        }
        catch (SharpGen.Runtime.SharpGenException e)
        {
            // The GPU was reset or removed (a driver update, a sleep): start the drawing again.
            Log.Write($"Drawing failed, rebuilding: {e.Message}");
            RebuildGpu();
        }
        return overlays.wantsFrames || overlays.currentConfig.enabled;
    }

    /// Keeps frames coming (a setting changed, the snow was switched on).
    public static void WakeFrames() => frames?.Wake();

    static void RebuildGpu()
    {
        var had = overlays is not null;
        overlays?.shutDown();
        overlays = null;
        gpu?.Dispose();
        gpu = new Gpu();
        if (!had) return;
        overlays = new OverlayManager(AppSettings.shared, SystemConditions.shared, gpu);
        overlays.start();
        foreach (var action in onRebuild) Try(action);
    }

    public static void Quit()
    {
        foreach (var action in onQuit)
        {
            try { action(); } catch (Exception) { }
        }
        frames?.Stop();
        AppSettings.shared.Save();
        overlays?.shutDown();
        gpu?.Dispose();
        tray?.Dispose();
        wpf?.Shutdown();
    }

    static void RegisterClasses()
    {
        var instance = Native.GetModuleHandleW(null);
        fixed (char* overlayName = ScreenOverlay.windowClass)
        fixed (char* controlName = "SkyDriftControl")
        {
            var overlay = new Native.WNDCLASSEXW
            {
                cbSize = (uint)sizeof(Native.WNDCLASSEXW),
                style = Native.CS_DBLCLKS,
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(overlayProc),
                hInstance = instance,
                lpszClassName = overlayName,
            };
            Native.RegisterClassExW(ref overlay);
            var control = new Native.WNDCLASSEXW
            {
                cbSize = (uint)sizeof(Native.WNDCLASSEXW),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(controlProc),
                hInstance = instance,
                lpszClassName = controlName,
            };
            Native.RegisterClassExW(ref control);
        }
    }

    /// Messages for the hidden control window, from other parts of the app (hot keys, links).
    public static readonly Dictionary<uint, Func<nint, nint, nint>> controlMessages = new();

    static nint ControlProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        if (msg == Tray.callbackMessage)
        {
            // NOTIFYICON_VERSION_4: the event is in the low word of lParam, the point in wParam.
            var e = (uint)(lParam & 0xFFFF);
            var point = new Native.POINT { x = (short)(wParam & 0xFFFF), y = (short)((wParam >> 16) & 0xFFFF) };
            var select = e == Native.NIN_SELECT || e == Native.NIN_KEYSELECT || e == Native.WM_LBUTTONUP;
            if (select && onTrayClick is not null) onTrayClick(point);
            else if (select || e == Native.WM_CONTEXTMENU || e == Native.WM_RBUTTONUP) Choose(tray!.ShowMenu(AppSettings.shared));
            return 0;
        }
        if (msg == taskbarCreated && taskbarCreated != 0)
        {
            tray?.Add();
            return 0;
        }
        if (controlMessages.TryGetValue(msg, out var handler)) return handler(wParam, lParam);
        switch (msg)
        {
            case Native.WM_DISPLAYCHANGE:
            case Native.WM_SETTINGCHANGE:
            case Native.WM_DPICHANGED:
                ScheduleRebuild();
                break;
            case Native.WM_WTSSESSION_CHANGE:
                var code = (int)wParam;
                if (code == Native.WTS_SESSION_LOCK || code == Native.WTS_CONSOLE_DISCONNECT) overlays?.setLocked(true);
                if (code == Native.WTS_SESSION_UNLOCK || code == Native.WTS_CONSOLE_CONNECT) overlays?.setLocked(false);
                frames?.Wake();
                break;
            case Native.WM_POWERBROADCAST:
                frames?.Wake();
                break;
            case Native.WM_CLOSE:
                Quit();
                return 0;
        }
        return Native.DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    /// The tray menu, the fallback until the panel takes the left click.
    public static void Choose(int command)
    {
        var settings = AppSettings.shared;
        switch (command)
        {
            case Tray.cmdToggle: settings.snowEnabled = !settings.snowEnabled; break;
            case Tray.cmdRain:
                settings.weather = settings.weather == AppSettings.Weather.rain ? AppSettings.Weather.snow : AppSettings.Weather.rain;
                break;
            case Tray.cmdRecordings: settings.showInScreenRecordings = !settings.showInScreenRecordings; break;
            case Tray.cmdClear: AppActions.shared.perform(AppAction.clearSnow); break;
            case Tray.cmdPlough: AppActions.shared.perform(AppAction.plough); break;
            case Tray.cmdOpen: Reopen(); return;
            case Tray.cmdSettings:
                if (LicenceManager.shared.runs) SettingsWindow.shared.show(); else Reopen();
                return;
            case Tray.cmdQuit: Quit(); return;
            case >= Tray.cmdAmount when command < Tray.cmdAmount + Tray.amounts.Length:
                settings.intensity = Tray.amounts[command - Tray.cmdAmount].intensity;
                settings.snowEnabled = true;
                break;
            default: return;
        }
        frames?.Wake();
    }

    /// Monitors and the taskbar change in bursts (plugging in, docking, scaling); rebuild once they settle.
    static void ScheduleRebuild()
    {
        rebuildAt = Clock.now + 0.6;
        rebuildTimer ??= new DispatcherTimer(TimeSpan.FromSeconds(0.2), DispatcherPriority.Normal, (_, _) =>
        {
            if (rebuildAt < 0 || Clock.now < rebuildAt) return;
            rebuildAt = -1;
            rebuildTimer!.Stop();
            // The taskbar moving or resizing changes only the work areas: refresh the ground in place.
            var old = Screens.all.Select(s => s.pixels).ToList();
            Screens.Refresh();
            if (old.SequenceEqual(Screens.all.Select(s => s.pixels))) overlays?.settled.updateScreens();
            else overlays?.rebuildOverlays();
            frames?.Wake();
        }, Dispatcher.CurrentDispatcher);
        rebuildTimer.Start();
    }
}

/// Paces frames with the desktop compositor. A background thread waits for each composition pass
/// (DwmFlush) and posts one frame to the UI thread, never more than one at a time. When a frame reports
/// nothing to draw, the thread sleeps until `Wake` (or looks again every half second).
internal sealed class FrameDriver
{
    readonly Dispatcher dispatcher;
    readonly Func<bool> frame;
    readonly AutoResetEvent wake = new(false);
    volatile bool running;
    volatile bool pending;
    volatile bool idle;
    Thread? thread;
    /// 60 or 30 frames a second (battery).
    public volatile int framesPerSecond = 60;

    public FrameDriver(Dispatcher dispatcher, Func<bool> frame)
    {
        this.dispatcher = dispatcher;
        this.frame = frame;
    }

    public void Start()
    {
        running = true;
        thread = new Thread(Loop) { IsBackground = true, Name = "SkyDrift frames", Priority = ThreadPriority.AboveNormal };
        thread.Start();
    }

    public void Stop()
    {
        running = false;
        wake.Set();
    }

    public void Wake()
    {
        idle = false;
        wake.Set();
    }

    void Loop()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var lastFrame = 0.0;
        while (running)
        {
            if (idle)
            {
                wake.WaitOne(500);
                idle = false;
            }
            var before = watch.Elapsed.TotalSeconds;
            Native.DwmFlush();
            // DwmFlush returns at once when nothing is being composed (a display asleep): don't spin.
            if (watch.Elapsed.TotalSeconds - before < 0.002) Thread.Sleep(8);
            var t = watch.Elapsed.TotalSeconds;
            if (framesPerSecond < 60 && t - lastFrame < 1.0 / framesPerSecond - 0.004) continue;
            if (pending) continue;
            lastFrame = t;
            pending = true;
            dispatcher.BeginInvoke(DispatcherPriority.Render, () =>
            {
                var more = true;
                try { more = frame(); }
                finally { pending = false; }
                if (!more) idle = true;
            });
        }
    }
}
