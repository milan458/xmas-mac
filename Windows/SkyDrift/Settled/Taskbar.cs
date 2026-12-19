using CozyKit;

namespace SkyDrift;

/// The Mac's `DockGeometry.Edge`: an edge things can sit on. On Windows the taskbar is the ground.
internal readonly record struct DockEdge(double minX, double width, double y, bool estimated = false, double tileSize = 0);

/// Where the ground is on each screen. The Mac has a Dock that floats over the bottom of the screen and
/// snow piles on its top edge; Windows has a taskbar that spans the screen, so the drift lies on top of
/// it instead: each screen's ground is the bottom of its work area (`visibleFrame`), which is the
/// taskbar's top edge when a taskbar is docked along the bottom, and the bottom of the screen otherwise.
/// A full-screen window on a screen hides its taskbar, and the drift drops to the screen's bottom edge.
internal static class Taskbar
{
    /// The ground line of a screen, global points.
    public static double GroundY(ScreenInfo screen, IReadOnlyList<TrackedWindow> windows)
    {
        var frame = screen.frame;
        var visible = screen.visibleFrame;
        var inset = visible.minY - frame.minY;
        if (inset <= 4) return frame.minY; // no taskbar along the bottom (on a side, at the top, or hidden)
        if (ScreenTakeover.TakenOver(frame, windows)) return frame.minY;
        return visible.minY;
    }

    /// Whether the taskbar is set to hide itself (then there is no ledge to settle on).
    public static bool AutoHides()
    {
        var data = new Native.APPBARDATA { cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<Native.APPBARDATA>() };
        return ((uint)Native.SHAppBarMessage(Native.ABM_GETSTATE, ref data) & Native.ABS_AUTOHIDE) != 0;
    }
}

/// Whether an app has taken a screen over (full screen), hiding the taskbar there. Twin of the Mac's
/// `ScreenTakeover`, which also reads the Dock's window and presentation options; on Windows a normal
/// window covering the whole screen is the sign.
internal static class ScreenTakeover
{
    public static bool TakenOver(Rect screen, IReadOnlyList<TrackedWindow> windows) =>
        windows.Any(w => w.layer == 0 && coversScreen(w.frame, screen));

    /// A window that fills a screen (full screen, not merely maximised). `PlaySystem.coversScreen` on the Mac.
    public static bool coversScreen(Rect frame, Rect screen) =>
        frame.minX <= screen.minX + 1 && frame.maxX >= screen.maxX - 1 &&
        frame.minY <= screen.minY + 1 && frame.maxY >= screen.maxY - 1;
}
