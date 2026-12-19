using System.Runtime.InteropServices;

namespace SkyDrift;

/// Win32 calls for window tracking, the taskbar, the pointer and power. Each area of the app adds its own
/// calls in its own `partial class Native` file.
internal static unsafe partial class Native
{
    public const int SM_SWAPBUTTON = 23;
    public const uint GA_ROOTOWNER = 3;
    public const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
    public const uint WS_VISIBLE = 0x10000000, WS_CHILD = 0x40000000, WS_MINIMIZE = 0x20000000, WS_CAPTION = 0x00C00000;
    public const uint WS_EX_APPWINDOW = 0x00040000;
    public const int DWMWA_EXTENDED_FRAME_BOUNDS = 9, DWMWA_CLOAKED = 14;
    public const uint ABM_GETSTATE = 4, ABM_GETTASKBARPOS = 5;
    public const uint ABS_AUTOHIDE = 1;
    public const uint ABE_LEFT = 0, ABE_TOP = 1, ABE_RIGHT = 2, ABE_BOTTOM = 3;
    public const uint SWP_NOMOVE = 0x0002, SWP_NOSIZE = 0x0001, SWP_SHOWWINDOW = 0x0040, SWP_NOOWNERZORDER = 0x0200;
    public static readonly nint HWND_NOTOPMOST = -2, HWND_BOTTOM = 1;
    public const uint WM_MOUSEMOVE = 0x0200, WM_LBUTTONDOWN = 0x0201, WM_LBUTTONDBLCLK = 0x0203, WM_KEYDOWN = 0x0100;
    public const uint WM_CAPTURECHANGED = 0x0215, WM_ACTIVATEAPP = 0x001C, WM_WTSSESSION_CHANGE = 0x02B1;
    public const uint WM_SETCURSOR = 0x0020;
    public const int HTCLIENT = 1;
    public const uint CS_DBLCLKS = 0x0008;
    public const int SPI_GETCLIENTAREAANIMATION = 0x1042;
    public const int WTS_SESSION_LOCK = 7, WTS_SESSION_UNLOCK = 8, WTS_CONSOLE_DISCONNECT = 2, WTS_CONSOLE_CONNECT = 1;
    public const uint NOTIFY_FOR_THIS_SESSION = 0;

    [StructLayout(LayoutKind.Sequential)]
    public struct APPBARDATA
    {
        public uint cbSize;
        public nint hWnd;
        public uint uCallbackMessage;
        public uint uEdge;
        public RECT rc;
        public nint lParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

    [StructLayout(LayoutKind.Sequential)]
    public struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
        public uint BatteryLifeTime, BatteryFullLifeTime;
    }

    public delegate bool EnumWindowsProc(nint hwnd, nint data);

    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc proc, nint data);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] public static extern bool IsWindow(nint hwnd);
    [DllImport("user32.dll")] public static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")] public static extern bool IsZoomed(nint hwnd);
    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern nint GetAncestor(nint hwnd, uint flags);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern nint GetWindowLongPtr(nint hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern nint SetWindowLongPtr(nint hwnd, int index, nint value);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(nint hwnd, out RECT rect);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(nint hwnd, char* name, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextW(nint hwnd, char* text, int max);
    [DllImport("user32.dll")] public static extern int GetWindowTextLengthW(nint hwnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint FindWindowW(string? className, string? title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint FindWindowExW(nint parent, nint after, string? className, string? title);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] public static extern bool GetLastInputInfo(ref LASTINPUTINFO info);
    [DllImport("user32.dll")] public static extern nint SetCapture(nint hwnd);
    [DllImport("user32.dll")] public static extern bool ReleaseCapture();
    [DllImport("user32.dll")] public static extern nint SetCursor(nint cursor);
    [DllImport("user32.dll")] public static extern nint MonitorFromWindow(nint hwnd, uint flags);
    [DllImport("user32.dll")] public static extern bool SystemParametersInfoW(int action, uint param, void* value, uint winIni);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(nint hwnd, int attribute, void* value, int size);
    [DllImport("shell32.dll")] public static extern nuint SHAppBarMessage(uint message, ref APPBARDATA data);
    [DllImport("kernel32.dll")] public static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentProcessId();
    [DllImport("wtsapi32.dll")] public static extern bool WTSRegisterSessionNotification(nint hwnd, uint flags);

    public static string ClassName(nint hwnd)
    {
        var buffer = stackalloc char[128];
        var length = GetClassNameW(hwnd, buffer, 128);
        return length > 0 ? new string(buffer, 0, length) : "";
    }

    public static string WindowTitle(nint hwnd)
    {
        var length = Math.Min(GetWindowTextLengthW(hwnd), 255);
        if (length <= 0) return "";
        var buffer = stackalloc char[length + 1];
        var read = GetWindowTextW(hwnd, buffer, length + 1);
        return new string(buffer, 0, read);
    }

    /// The window's visible frame, without the invisible resize borders Windows 10 and 11 add.
    public static bool FrameBounds(nint hwnd, out RECT rect)
    {
        RECT r;
        if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, &r, sizeof(RECT)) == 0)
        {
            rect = r;
            return true;
        }
        return GetWindowRect(hwnd, out rect);
    }

    /// Cloaked windows are in the list but not on screen: other virtual desktops, suspended Store apps.
    public static bool IsCloaked(nint hwnd)
    {
        int cloaked = 0;
        return DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, &cloaked, sizeof(int)) == 0 && cloaked != 0;
    }
}
