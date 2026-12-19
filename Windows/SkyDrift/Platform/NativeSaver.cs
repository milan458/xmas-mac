using System.Runtime.InteropServices;

namespace SkyDrift;

/// Win32 calls for the screen saver (Saver/) that the rest of the app does not already declare. Nested in
/// `Native.Saver` so the names cannot clash with calls other parts of the app add to `Native`.
internal static partial class Native
{
    internal static class Saver
    {
        public const uint WM_ERASEBKGND = 0x0014;
        public const uint WM_SYSCOMMAND = 0x0112;
        public const uint WM_SYSKEYDOWN = 0x0104;
        public const uint WM_RBUTTONDOWN = 0x0204;
        public const uint WM_MBUTTONDOWN = 0x0207;
        public const uint WM_MOUSEWHEEL = 0x020A;
        public const uint WM_XBUTTONDOWN = 0x020B;
        public const uint WM_MOUSEHWHEEL = 0x020E;
        /// `wParam & 0xFFF0` of WM_SYSCOMMAND.
        public const int SC_SCREENSAVE = 0xF140;
        public const uint WS_CLIPSIBLINGS = 0x04000000;
        public const int BLACK_BRUSH = 4;

        [DllImport("user32.dll")] public static extern bool GetClientRect(nint hwnd, out RECT rect);
        [DllImport("user32.dll")] public static extern int ShowCursor(bool show);
        [DllImport("gdi32.dll")] public static extern nint GetStockObject(int index);
        [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);
    }
}
