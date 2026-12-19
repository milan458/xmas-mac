using System.Runtime.InteropServices;

namespace SkyDrift;

/// Calls the panel, Settings and the other windows need: the tray icon's place, window styles for the
/// floating toolbar, Windows 11 title bars and corners, and monitor names for Settings > Displays.
internal static unsafe partial class Native
{
    public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20, DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    public const int DWMWCP_ROUND = 2, DWMWCP_ROUNDSMALL = 3;

    [StructLayout(LayoutKind.Sequential)]
    public struct NOTIFYICONIDENTIFIER
    {
        public uint cbSize;
        public nint hWnd;
        public uint uID;
        public Guid guidItem;
    }

    [DllImport("shell32.dll")] public static extern int Shell_NotifyIconGetRect(ref NOTIFYICONIDENTIFIER identifier, out RECT rect);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(nint icon);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
    [DllImport("user32.dll")] public static extern nint MonitorFromPoint(POINT point, uint flags);

    /// The tray icon's rectangle in physical pixels, if Windows will say.
    public static RECT? TrayIconRect(nint hwnd, uint id)
    {
        var identifier = new NOTIFYICONIDENTIFIER { cbSize = (uint)sizeof(NOTIFYICONIDENTIFIER), hWnd = hwnd, uID = id };
        return Shell_NotifyIconGetRect(ref identifier, out var rect) == 0 && rect.width > 0 ? rect : null;
    }

    // Display names (QueryDisplayConfig), for Settings > Displays: "DELL U2720Q" rather than "\\.\DISPLAY2".

    const uint QDC_ONLY_ACTIVE_PATHS = 2;
    const int DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME = 1, DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME = 2;

    [StructLayout(LayoutKind.Sequential)]
    struct LUID { public uint low; public int high; }

    [StructLayout(LayoutKind.Sequential)]
    struct DISPLAYCONFIG_PATH_SOURCE_INFO { public LUID adapterId; public uint id; public uint modeInfoIdx; public uint statusFlags; }

    [StructLayout(LayoutKind.Sequential)]
    struct DISPLAYCONFIG_PATH_TARGET_INFO
    {
        public LUID adapterId;
        public uint id, modeInfoIdx, outputTechnology, rotation, scaling;
        public uint refreshNumerator, refreshDenominator;
        public uint scanLineOrdering;
        public int targetAvailable;
        public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct DISPLAYCONFIG_PATH_INFO { public DISPLAYCONFIG_PATH_SOURCE_INFO source; public DISPLAYCONFIG_PATH_TARGET_INFO target; public uint flags; }

    [StructLayout(LayoutKind.Sequential, Size = 64)]
    struct DISPLAYCONFIG_MODE_INFO { public uint infoType; public uint id; public LUID adapterId; }

    [StructLayout(LayoutKind.Sequential)]
    struct DISPLAYCONFIG_DEVICE_INFO_HEADER { public int type; public uint size; public LUID adapterId; public uint id; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DISPLAYCONFIG_SOURCE_DEVICE_NAME
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
        public fixed char viewGdiDeviceName[32];
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DISPLAYCONFIG_TARGET_DEVICE_NAME
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
        public uint flags;
        public uint outputTechnology;
        public ushort edidManufactureId, edidProductCodeId;
        public uint connectorInstance;
        public fixed char monitorFriendlyDeviceName[64];
        public fixed char monitorDevicePath[128];
    }

    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint paths, DISPLAYCONFIG_PATH_INFO* pathArray,
                                                                  ref uint modes, DISPLAYCONFIG_MODE_INFO* modeArray, nint topology);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(void* packet);

    /// Monitor names by GDI device name ("\\.\DISPLAY1" -> "DELL U2720Q"). Empty if Windows won't say;
    /// a built-in panel often has no name.
    public static Dictionary<string, string> MonitorNames()
    {
        var names = new Dictionary<string, string>();
        try
        {
            if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out var pathCount, out var modeCount) != 0) return names;
            var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
            var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
            fixed (DISPLAYCONFIG_PATH_INFO* p = paths)
            fixed (DISPLAYCONFIG_MODE_INFO* m = modes)
            {
                if (QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref pathCount, p, ref modeCount, m, 0) != 0) return names;
            }
            for (int i = 0; i < pathCount; i++)
            {
                var source = new DISPLAYCONFIG_SOURCE_DEVICE_NAME();
                source.header.type = DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
                source.header.size = (uint)sizeof(DISPLAYCONFIG_SOURCE_DEVICE_NAME);
                source.header.adapterId = paths[i].source.adapterId;
                source.header.id = paths[i].source.id;
                if (DisplayConfigGetDeviceInfo(&source) != 0) continue;
                var target = new DISPLAYCONFIG_TARGET_DEVICE_NAME();
                target.header.type = DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME;
                target.header.size = (uint)sizeof(DISPLAYCONFIG_TARGET_DEVICE_NAME);
                target.header.adapterId = paths[i].target.adapterId;
                target.header.id = paths[i].target.id;
                if (DisplayConfigGetDeviceInfo(&target) != 0) continue;
                var gdi = new string(source.viewGdiDeviceName);
                var friendly = new string(target.monitorFriendlyDeviceName);
                if (gdi.Length > 0 && friendly.Length > 0) names.TryAdd(gdi, friendly);
            }
        }
        catch (Exception e) { Log.Write($"Monitor names unavailable: {e.Message}"); }
        return names;
    }
}
