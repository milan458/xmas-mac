using CozyKit;

namespace SkyDrift;

/// An on-screen window, as read from the window list (positions only: no capture, no permission).
internal readonly record struct TrackedWindow(uint id, uint pid, int layer, Rect frame)
{
    /// Points per second, from the last two polls. Zero for a window seen for the first time.
    public Double2 velocity { get; init; }
}

internal sealed class WindowSnapshot
{
    /// Front to back. Normal windows (layer 0) and always-on-top ones above them (layer 3); excludes the
    /// taskbar, the desktop and SkyDrift's own overlays.
    public List<TrackedWindow> windows = new();
    /// The Mac's Dock windows. Windows has a taskbar instead, which the settled snow reads from `Taskbar`.
    public List<Rect> dockWindows = new();
    public double timestamp;
    /// The Mac's count of windows minimised into the Dock: unused on Windows.
    public int minimisedCount;
    /// Windows that left the screen because they were closed (or their app quit), not minimised or moved
    /// to another desktop: they no longer exist at all. Their snow falls.
    public List<uint> closed = new();

    public static readonly WindowSnapshot empty = new();
}

/// Reads the window list with EnumWindows and DWM's frame bounds: 10 times a second normally, and every
/// frame for a moment after any window moves or while the mouse button is down, so snow keeps up with a
/// drag. Twin of WindowTracker.swift, which polls `CGWindowListCopyWindowInfo` the same way. It runs on
/// the UI thread: the overlay manager calls `Poll` every frame, and it decides whether to read.
internal sealed class WindowTracker
{
    public Action<WindowSnapshot>? onSnapshot;

    public const double idleInterval = 1.0 / 10;
    public const double activeInterval = 1.0 / 60;
    public const double activeHold = 0.6;
    public const double closeCheckFor = 1.5;
    public static readonly Size minimumSize = new(80, 40);

    readonly uint ownPID = Native.GetCurrentProcessId();
    bool running;
    double lastPoll;
    double fastUntil;
    Dictionary<uint, Rect> lastFrames = new();
    /// Windows that left the screen recently, with when: each is checked for a moment in case it is
    /// only closing (Windows hides a window before destroying it).
    readonly Dictionary<uint, double> leftScreen = new();

    /// Window classes that are part of the shell or of SkyDrift, never a window to hold snow.
    static readonly HashSet<string> skippedClasses = new()
    {
        "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Progman", "WorkerW", "SkyDriftOverlay", "SkyDriftControl",
        "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland", "XamlExplorerHostIslandWindow",
        "Windows.UI.Composition.DesktopWindowContentBridge", "ForegroundStaging", "MultitaskingViewFrame",
        "TaskSwitcherWnd", "#32768", "tooltips_class32", "SysShadow",
    };

    public void start()
    {
        if (running) return;
        running = true;
        lastPoll = 0;
        fastUntil = 0;
    }

    public void stop()
    {
        running = false;
        lastFrames = new();
        leftScreen.Clear();
    }

    /// Called every frame (and by a timer while no frames are drawn). Reads the windows when it is time.
    public void Poll(double now)
    {
        if (!running) return;
        // A press or drag usually means a window is about to move: poll fast straight away.
        if (Pointer.primaryDown) fastUntil = now + activeHold;
        var interval = now < fastUntil ? activeInterval : idleInterval;
        // A little slack so a 60 Hz frame loop polls on every frame while fast.
        if (now - lastPoll < interval - 0.004) return;

        var snapshot = Read(now);
        var elapsed = now - lastPoll;
        lastPoll = now;

        var moved = false;
        var frames = new Dictionary<uint, Rect>();
        for (int i = 0; i < snapshot.windows.Count; i++)
        {
            var window = snapshot.windows[i];
            frames[window.id] = window.frame;
            if (!lastFrames.TryGetValue(window.id, out var old) || old == window.frame) continue;
            moved = true;
            if (elapsed > 0.001 && elapsed < 0.25)
                snapshot.windows[i] = window with
                {
                    velocity = new Double2((window.frame.minX - old.minX) / elapsed, (window.frame.maxY - old.maxY) / elapsed),
                };
        }
        foreach (var id in lastFrames.Keys)
            if (!frames.ContainsKey(id)) leftScreen[id] = now;
        lastFrames = frames;
        if (moved) fastUntil = now + activeHold;
        snapshot.closed = ClosedWindows(frames, now);
        onSnapshot?.Invoke(snapshot);
    }

    /// The windows that left the screen lately and no longer exist (closed, or their program quit). A
    /// minimised window, or one on another desktop, still exists and keeps its snow.
    List<uint> ClosedWindows(Dictionary<uint, Rect> onScreen, double now)
    {
        var closed = new List<uint>();
        foreach (var (id, at) in leftScreen.ToList())
        {
            if (onScreen.ContainsKey(id) || now - at >= closeCheckFor) { leftScreen.Remove(id); continue; }
            if (!Native.IsWindow((nint)id))
            {
                closed.Add(id);
                leftScreen.Remove(id);
            }
        }
        return closed;
    }

    WindowSnapshot Read(double now)
    {
        var snapshot = new WindowSnapshot { timestamp = now };
        var windows = snapshot.windows;
        Native.EnumWindows((hwnd, _) =>
        {
            if (Accept(hwnd, out var window)) windows.Add(window);
            return true;
        }, 0);
        return snapshot;
    }

    bool Accept(nint hwnd, out TrackedWindow window)
    {
        window = default;
        if (!Native.IsWindowVisible(hwnd) || Native.IsIconic(hwnd) || Native.IsCloaked(hwnd)) return false;
        var style = (uint)(long)Native.GetWindowLongPtr(hwnd, Native.GWL_STYLE);
        var ex = (uint)(long)Native.GetWindowLongPtr(hwnd, Native.GWL_EXSTYLE);
        if ((style & Native.WS_CHILD) != 0) return false;
        // Click-through overlays (other desktop toys, game bars) and windows that never take focus
        // (notifications, menus) are not surfaces anyone would expect snow on.
        if ((ex & Native.WS_EX_TRANSPARENT) != 0 && (ex & Native.WS_EX_LAYERED) != 0) return false;
        if ((ex & Native.WS_EX_NOACTIVATE) != 0) return false;
        if ((ex & Native.WS_EX_TOOLWINDOW) != 0 && (style & Native.WS_CAPTION) != Native.WS_CAPTION) return false;
        var className = Native.ClassName(hwnd);
        if (skippedClasses.Contains(className)) return false;
        Native.GetWindowThreadProcessId(hwnd, out var pid);
        // SkyDrift's own normal windows (the main window, Settings) carry snow like any other.
        if (pid == ownPID && (ex & Native.WS_EX_TOOLWINDOW) != 0) return false;
        if (!Native.FrameBounds(hwnd, out var bounds)) return false;
        var frame = Screens.ToGlobal(bounds);
        if (frame.width < minimumSize.width || frame.height < minimumSize.height) return false;
        var layer = (ex & Native.WS_EX_TOPMOST) != 0 ? 3 : 0;
        window = new TrackedWindow((uint)(long)hwnd, pid, layer, frame);
        return true;
    }
}
