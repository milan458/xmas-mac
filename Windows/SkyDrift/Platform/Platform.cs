using System.Diagnostics;
using System.Runtime.InteropServices;
using CozyKit;

namespace SkyDrift;

/// `CACurrentMediaTime()`: seconds on a steady clock, the time base every system steps with.
internal static class Clock
{
    static readonly Stopwatch watch = Stopwatch.StartNew();
    public static double now => watch.Elapsed.TotalSeconds;
}

/// One monitor, in the Mac's global coordinates. The Mac app works in points with y up and the origin
/// at the bottom left of the main screen, and every system (settled snow, toys, the fox) is written in
/// those terms. Windows works in physical pixels with y down and the primary monitor's top left at 0,0.
/// SkyDrift converts once, here: global points are physical pixels divided by the primary monitor's
/// scale, with y flipped about the primary monitor's bottom edge. One scale for every monitor keeps
/// the space continuous where monitors meet; a monitor at another scale just shows things a little
/// larger or smaller.
internal sealed record ScreenInfo(nint handle, string id, Native.RECT pixels, Native.RECT workPixels, double dpiScale,
                                  bool primary)
{
    /// The whole monitor, global points (`NSScreen.frame`).
    public Rect frame => Screens.ToGlobal(pixels);
    /// The monitor less the taskbar (`NSScreen.visibleFrame`).
    public Rect visibleFrame => Screens.ToGlobal(workPixels);
    /// The size the renderer draws at, in points.
    public Double2 size => new(frame.width, frame.height);
}

internal static class Screens
{
    /// Every monitor, the primary first (`NSScreen.screens`, whose first is the main screen).
    public static IReadOnlyList<ScreenInfo> all { get; private set; } = Array.Empty<ScreenInfo>();
    /// The primary monitor's scale: global points per physical pixel is 1 / scale.
    public static double scale { get; private set; } = 1;
    static int primaryBottom;

    public static ScreenInfo? main => all.Count > 0 ? all[0] : null;
    public static IEnumerable<Rect> frames => all.Select(s => s.frame);

    /// Reads the monitors again. Call after a display change; returns true if anything changed.
    public static unsafe bool Refresh()
    {
        var list = new List<ScreenInfo>();
        Native.EnumDisplayMonitors(0, 0, (handle, _, _, _) =>
        {
            var info = new Native.MONITORINFOEXW { cbSize = (uint)sizeof(Native.MONITORINFOEXW) };
            if (Native.GetMonitorInfoW(handle, ref info))
            {
                var dpi = Native.GetDpiForMonitor(handle, Native.MDT_EFFECTIVE_DPI, out var x, out _) == 0 ? x / 96.0 : 1.0;
                list.Add(new ScreenInfo(handle, new string(info.szDevice), info.rcMonitor, info.rcWork, dpi,
                                        (info.dwFlags & 1) != 0));
            }
            return true;
        }, 0);
        list.Sort((a, b) => b.primary.CompareTo(a.primary));
        var changed = list.Count != all.Count || list.Zip(all).Any(p => !p.First.pixels.Equals(p.Second.pixels) ||
            !p.First.workPixels.Equals(p.Second.workPixels) || p.First.dpiScale != p.Second.dpiScale);
        if (list.Count > 0)
        {
            scale = list[0].dpiScale;
            primaryBottom = list[0].pixels.bottom;
        }
        all = list;
        return changed;
    }

    public static Rect ToGlobal(Native.RECT r) =>
        new(r.left / scale, (primaryBottom - r.bottom) / scale, r.width / scale, r.height / scale);

    public static Double2 ToGlobal(Native.POINT p) => new(p.x / scale, (primaryBottom - p.y) / scale);

    public static Native.POINT ToPixels(Double2 p) =>
        new() { x = (int)Math.Round(p.x * scale), y = (int)Math.Round(primaryBottom - p.y * scale) };

    public static Native.RECT ToPixels(Rect r) => new()
    {
        left = (int)Math.Round(r.minX * scale),
        right = (int)Math.Round(r.maxX * scale),
        top = (int)Math.Round(primaryBottom - r.maxY * scale),
        bottom = (int)Math.Round(primaryBottom - r.minY * scale),
    };

    /// The screen containing a global point, if any.
    public static ScreenInfo? At(Double2 p) => all.FirstOrDefault(s => s.frame.contains(p));
}

/// The pointer and the keys held with it, read without hooks: `NSEvent.mouseLocation`,
/// `NSEvent.pressedMouseButtons` and `NSEvent.modifierFlags`.
internal static class Pointer
{
    /// Global points, y up.
    public static Double2 location
    {
        get
        {
            Native.GetCursorPos(out var p);
            return Screens.ToGlobal(p);
        }
    }

    /// The primary (usually left) button is down, wherever the pointer is.
    public static bool primaryDown => KeyDown(Native.GetSystemMetrics(Native.SM_SWAPBUTTON) != 0 ? 0x02 : 0x01);

    public static bool control => KeyDown(0x11);
    public static bool shift => KeyDown(0x10);
    /// The Mac's Option key: Alt.
    public static bool option => KeyDown(0x12);
    /// The Mac's Command key: the Windows key.
    public static bool command => KeyDown(0x5B) || KeyDown(0x5C);

    static bool KeyDown(int vk) => (Native.GetAsyncKeyState(vk) & 0x8000) != 0;

    /// Seconds since the last keyboard or mouse input anywhere (PlaySystem.secondsIdle).
    public static double secondsIdle
    {
        get
        {
            var info = new Native.LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<Native.LASTINPUTINFO>() };
            if (!Native.GetLastInputInfo(ref info)) return 0;
            return unchecked((uint)Environment.TickCount - info.dwTime) / 1000.0;
        }
    }
}

/// A short log in %LOCALAPPDATA%\SkyDrift\log.txt, for diagnosing problems on someone's PC.
internal static class Log
{
    public static readonly string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SkyDrift");
    static readonly string file = Path.Combine(folder, "log.txt");
    static readonly object gate = new();

    public static void Write(string line)
    {
        lock (gate)
        {
            try
            {
                Directory.CreateDirectory(folder);
                if (File.Exists(file) && new FileInfo(file).Length > 512 * 1024) File.Delete(file);
                File.AppendAllText(file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}");
            }
            catch (Exception) { }
        }
        Console.WriteLine(line);
    }

    /// The last lines, for Copy Diagnostics.
    public static string Tail(int lines)
    {
        try { return string.Join(Environment.NewLine, File.ReadLines(file).TakeLast(lines)); }
        catch (Exception) { return ""; }
    }
}
