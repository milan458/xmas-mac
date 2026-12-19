using System.Diagnostics;
using System.Runtime.InteropServices;
using CozyKit;

namespace SkyDrift;

/// SkyDrift for Windows, step 2 of docs/WINDOWS.md: snow over every monitor, a tray icon with a menu,
/// and a pause for full-screen apps and games. One thread runs the window messages and the frames,
/// paced by the desktop compositor (DwmFlush), so it costs nothing while the snow is off.
internal static unsafe class App
{
    static Settings settings = new();
    static Gpu? gpu;
    static readonly List<ScreenOverlay> overlays = new();
    static Tray? tray;
    static nint controlWindow;
    static uint taskbarCreated;
    static bool quit;
    static double rebuildAt = -1;
    static bool pausedForFullScreen;
    static readonly Stopwatch clock = Stopwatch.StartNew();

    // The pointer, as the Mac's ExtrasSystem.stepPointer tracks it.
    static Native.POINT pointer;
    static double pointerSpeed;
    static float pushStrength;

    // Kept alive for as long as the windows use them.
    static readonly Native.WndProc overlayProc = OverlayProc;
    static readonly Native.WndProc controlProc = ControlProc;

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length >= 1 && args[0] == "--render-test")
            return RenderTest.Run(args.Length >= 2 ? args[1] : "render-test");

        double? smokeSeconds = args.Length >= 2 && args[0] == "--smoke" && double.TryParse(args[1], out var s) ? s : null;

        var mutex = Native.CreateMutexW(0, true, "Local\\app.skydriftmac.skydrift");
        if (Marshal.GetLastWin32Error() == Native.ERROR_ALREADY_EXISTS && smokeSeconds is null) return 0;

        Log.Write($"SkyDrift {typeof(App).Assembly.GetName().Version} starting on {Environment.OSVersion}");
        settings = Settings.Load();
        RegisterClasses();
        controlWindow = Native.CreateWindowExW(Native.WS_EX_TOOLWINDOW, "SkyDriftControl", "SkyDrift", Native.WS_POPUP,
                                               0, 0, 0, 0, 0, 0, Native.GetModuleHandleW(null), 0);
        taskbarCreated = Native.RegisterWindowMessageW("TaskbarCreated");
        tray = new Tray(controlWindow);

        try
        {
            Rebuild();
            Run(smokeSeconds);
        }
        catch (Exception e)
        {
            Log.Write($"Stopped: {e}");
            if (smokeSeconds is not null) return 1;
            throw;
        }
        finally
        {
            DisposeOverlays();
            gpu?.Dispose();
            tray?.Dispose();
            GC.KeepAlive(mutex);
        }
        return 0;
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

    static nint OverlayProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        switch (msg)
        {
            case Native.WM_NCHITTEST: return Native.HTTRANSPARENT;
            case Native.WM_MOUSEACTIVATE: return Native.MA_NOACTIVATE;
            case Native.WM_DPICHANGED:
            case Native.WM_DISPLAYCHANGE:
                ScheduleRebuild();
                return 0;
        }
        return Native.DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    static nint ControlProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        if (msg == Tray.callbackMessage)
        {
            // NOTIFYICON_VERSION_4: the event is in the low word of lParam.
            var e = (uint)(lParam & 0xFFFF);
            if (e == Native.WM_CONTEXTMENU || e == Native.WM_RBUTTONUP || e == Native.NIN_SELECT ||
                e == Native.NIN_KEYSELECT || e == Native.WM_LBUTTONUP)
                Choose(tray!.ShowMenu(settings));
            return 0;
        }
        if (msg == taskbarCreated && taskbarCreated != 0)
        {
            tray?.Add();
            return 0;
        }
        switch (msg)
        {
            case Native.WM_DISPLAYCHANGE:
            case Native.WM_SETTINGCHANGE:
            case Native.WM_DPICHANGED:
                ScheduleRebuild();
                break;
            case Native.WM_CLOSE:
                quit = true;
                return 0;
        }
        return Native.DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    static void Choose(int command)
    {
        switch (command)
        {
            case Tray.cmdToggle: settings.enabled = !settings.enabled; break;
            case Tray.cmdRain: settings.rain = !settings.rain; break;
            case Tray.cmdFullScreen: settings.pauseInFullScreen = !settings.pauseInFullScreen; break;
            case Tray.cmdRecordings:
                settings.showInScreenRecordings = !settings.showInScreenRecordings;
                foreach (var o in overlays) o.ExcludeFromCapture(!settings.showInScreenRecordings);
                break;
            case Tray.cmdQuit: quit = true; return;
            case >= Tray.cmdAmount when command < Tray.cmdAmount + Settings.amounts.Length:
                settings.intensity = Settings.amounts[command - Tray.cmdAmount].intensity;
                settings.enabled = true;
                break;
            default: return;
        }
        settings.Save();
    }

    static double now => clock.Elapsed.TotalSeconds;

    /// Monitors change in bursts (plugging in, docking, scaling); rebuild once they settle.
    static void ScheduleRebuild() => rebuildAt = now + 0.6;

    static void Rebuild()
    {
        DisposeOverlays();
        gpu ??= new Gpu();
        var monitors = Monitor.All();
        var seed = (ulong)Environment.TickCount64;
        foreach (var monitor in monitors)
        {
            var overlay = new ScreenOverlay(gpu, monitor, seed++);
            overlay.ExcludeFromCapture(!settings.showInScreenRecordings);
            overlays.Add(overlay);
        }
        Log.Write($"{(gpu.software ? "Software (WARP)" : "GPU")} drawing on {monitors.Count} screen(s): " +
                  string.Join(", ", monitors.Select(m => $"{m.bounds.width}x{m.bounds.height} @{m.scale:0.##}")));
        rebuildAt = -1;
    }

    static void DisposeOverlays()
    {
        foreach (var o in overlays) o.Dispose();
        overlays.Clear();
    }

    static void Run(double? smokeSeconds)
    {
        var last = now;
        var nextFullScreenCheck = 0.0;
        var frames = 0;
        while (!quit)
        {
            while (Native.PeekMessageW(out var msg, 0, 0, 0, Native.PM_REMOVE))
            {
                if (msg.message == Native.WM_QUIT) { quit = true; break; }
                Native.TranslateMessage(ref msg);
                Native.DispatchMessageW(ref msg);
            }
            if (quit) break;
            var t = now;
            if (smokeSeconds is double limit && t > limit)
            {
                Log.Write($"Smoke run done: {frames} frames in {t:0.0} s");
                break;
            }
            if (rebuildAt >= 0 && t >= rebuildAt) Rebuild();

            if (t >= nextFullScreenCheck)
            {
                nextFullScreenCheck = t + 1.5;
                var wasPaused = pausedForFullScreen;
                pausedForFullScreen = settings.pauseInFullScreen && FullScreenAppRunning();
                if (wasPaused != pausedForFullScreen) Log.Write(pausedForFullScreen ? "Paused for a full-screen app" : "Resumed");
            }

            var snowing = settings.enabled && !pausedForFullScreen;
            foreach (var o in overlays) o.snow.targetOpacity = snowing ? 1 : 0;

            if (overlays.All(o => o.snow.faded))
            {
                foreach (var o in overlays) o.Show(false);
                last = now;
                // Nothing to draw: sleep until a message arrives or the next full-screen check.
                Native.MsgWaitForMultipleObjects(0, 0, false, 500, Native.QS_ALLINPUT);
                continue;
            }

            var dt = Math.Max(0, t - last);
            last = t;
            var tuning = new SnowTuning(settings.intensity, settings.rain);
            StepPointer(dt, snowing);
            try
            {
                foreach (var o in overlays)
                {
                    o.snow.Step(dt, tuning);
                    o.Render(tuning, CursorUniform(o.monitor));
                }
            }
            catch (SharpGen.Runtime.SharpGenException e)
            {
                // The GPU was reset or removed (a driver update, a sleep): start the drawing again.
                Log.Write($"Drawing failed, rebuilding: {e.Message}");
                DisposeOverlays();
                gpu?.Dispose();
                gpu = null;
                Rebuild();
            }
            frames++;
            Native.DwmFlush();
        }
    }

    static void StepPointer(double dt, bool snowing)
    {
        Native.GetCursorPos(out var current);
        if (dt > 0)
        {
            var scale = overlays.FirstOrDefault(o => Contains(o.monitor.bounds, current))?.monitor.scale ?? 1;
            double dx = (current.x - pointer.x) / scale, dy = (current.y - pointer.y) / scale;
            var instant = Math.Sqrt(dx * dx + dy * dy) / dt;
            pointerSpeed = pointerSpeed * 0.5 + instant * 0.5;
        }
        pointer = current;
        var target = snowing ? CursorPush.strength(pointerSpeed) : 0;
        pushStrength = Math.Max(target, pushStrength - (float)dt * 2.2f);
    }

    static Float4 CursorUniform(Monitor monitor)
    {
        if (pushStrength <= 0 || !Contains(monitor.bounds, pointer)) return Float4.zero;
        var p = monitor.local(pointer);
        return new Float4((float)p.x, (float)p.y, 80, pushStrength);
    }

    static bool Contains(Native.RECT r, Native.POINT p) => p.x >= r.left && p.x < r.right && p.y >= r.top && p.y < r.bottom;

    /// True while a game, a full-screen video or a presentation fills the screen. Windows answers this
    /// itself, so no window list or screen capture is needed.
    static bool FullScreenAppRunning() =>
        Native.SHQueryUserNotificationState(out var state) == 0 &&
        state is Native.QUNS_BUSY or Native.QUNS_RUNNING_D3D_FULL_SCREEN or Native.QUNS_PRESENTATION_MODE;
}

/// A short log in %LOCALAPPDATA%\SkyDrift\log.txt, for diagnosing problems on someone's PC.
internal static class Log
{
    static readonly string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SkyDrift", "log.txt");

    public static void Write(string line)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            if (File.Exists(file) && new FileInfo(file).Length > 256 * 1024) File.Delete(file);
            File.AppendAllText(file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}");
        }
        catch (Exception) { }
        Console.WriteLine(line);
    }
}
