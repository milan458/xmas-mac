using System.Reflection;

namespace SkyDrift;

/// The notification-area icon and its menu: the Windows stand-in for the Mac's menu bar item. Step 5
/// replaces the menu with the three-tab panel.
internal sealed unsafe class Tray : IDisposable
{
    readonly nint hwnd;
    readonly nint icon;
    public const uint callbackMessage = Native.WM_APP + 1;
    const uint iconID = 1;

    public const int cmdToggle = 100, cmdRain = 101, cmdRecordings = 102, cmdClear = 103, cmdPlough = 104, cmdOpen = 105, cmdSettings = 106, cmdQuit = 199;
    public const int cmdAmount = 110; // + index into amounts

    /// The amounts the panel offers (Light to Blizzard), as intensities.
    public static readonly (string name, double intensity)[] amounts =
        { ("Light", 0.2), ("Steady", 0.45), ("Heavy", 0.6), ("Blizzard", 0.95) };

    public Tray(nint hwnd)
    {
        this.hwnd = hwnd;
        icon = LoadIcon();
        Add();
    }

    /// Adds the icon. Also called when Explorer restarts (the "TaskbarCreated" message).
    public void Add()
    {
        var data = Data();
        data.uFlags = Native.NIF_MESSAGE | Native.NIF_ICON | Native.NIF_TIP | Native.NIF_SHOWTIP;
        data.uCallbackMessage = callbackMessage;
        data.hIcon = icon;
        SetTip(ref data, "SkyDrift");
        Native.Shell_NotifyIconW(Native.NIM_ADD, ref data);
        data.uVersion = Native.NOTIFYICON_VERSION_4;
        Native.Shell_NotifyIconW(Native.NIM_SETVERSION, ref data);
    }

    Native.NOTIFYICONDATAW Data() => new()
    {
        cbSize = (uint)sizeof(Native.NOTIFYICONDATAW),
        hWnd = hwnd,
        uID = iconID,
    };

    static void SetTip(ref Native.NOTIFYICONDATAW data, string tip)
    {
        fixed (char* p = data.szTip)
        {
            var n = Math.Min(tip.Length, 127);
            for (int i = 0; i < n; i++) p[i] = tip[i];
            p[n] = '\0';
        }
    }

    /// A notification from the tray icon (the trial reminder).
    public void Notify(string title, string body)
    {
        var data = Data();
        data.uFlags = Native.NIF_INFO;
        Copy(title, data.szInfoTitle, 63);
        Copy(body, data.szInfo, 255);
        Native.Shell_NotifyIconW(Native.NIM_MODIFY, ref data);
    }

    static void Copy(string text, char* into, int max)
    {
        var n = Math.Min(text.Length, max);
        for (int i = 0; i < n; i++) into[i] = text[i];
        into[n] = '\0';
    }

    /// Shows the menu at the pointer and returns the chosen command, or 0.
    public int ShowMenu(AppSettings settings)
    {
        var menu = Native.CreatePopupMenu();
        Native.AppendMenuW(menu, Native.MF_STRING, cmdOpen, "Open SkyDrift");
        Native.AppendMenuW(menu, Native.MF_STRING, cmdSettings, "Settings\u2026");
        Native.AppendMenuW(menu, Native.MF_SEPARATOR, 0, null);
        Native.AppendMenuW(menu, Native.MF_STRING | (settings.snowEnabled ? Native.MF_CHECKED : 0), cmdToggle, "Snow");
        Native.AppendMenuW(menu, Native.MF_SEPARATOR, 0, null);
        for (int i = 0; i < amounts.Length; i++)
        {
            var (name, intensity) = amounts[i];
            var chosen = Math.Abs(settings.intensity - intensity) < 0.01;
            Native.AppendMenuW(menu, Native.MF_STRING | (chosen ? Native.MF_CHECKED : 0), cmdAmount + i, name);
        }
        Native.AppendMenuW(menu, Native.MF_STRING | (settings.weather == AppSettings.Weather.rain ? Native.MF_CHECKED : 0), cmdRain, "Rain instead of snow");
        Native.AppendMenuW(menu, Native.MF_SEPARATOR, 0, null);
        Native.AppendMenuW(menu, Native.MF_STRING, cmdPlough, "Plough the snow");
        Native.AppendMenuW(menu, Native.MF_STRING, cmdClear, "Clear settled snow");
        Native.AppendMenuW(menu, Native.MF_STRING | (settings.showInScreenRecordings ? Native.MF_CHECKED : 0), cmdRecordings, "Show in screen recordings");
        Native.AppendMenuW(menu, Native.MF_SEPARATOR, 0, null);
        Native.AppendMenuW(menu, Native.MF_STRING, cmdQuit, "Quit SkyDrift");

        Native.GetCursorPos(out var p);
        // The menu only closes on an outside click if our window is in the foreground.
        Native.SetForegroundWindow(hwnd);
        var chosenCommand = Native.TrackPopupMenuEx(menu, Native.TPM_RIGHTBUTTON | Native.TPM_RETURNCMD | Native.TPM_BOTTOMALIGN | Native.TPM_RIGHTALIGN,
                                                    p.x, p.y, hwnd, 0);
        Native.DestroyMenu(menu);
        return chosenCommand;
    }

    static nint LoadIcon()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("SkyDrift.ico");
        if (stream is null) return 0;
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        // Pick the 32 px image from the .ico (16 px at 100% is too soft on high-dpi trays) and let
        // Windows scale it.
        var size = Native.GetSystemMetrics(49 /* SM_CXSMICON */);
        var count = BitConverter.ToUInt16(bytes, 4);
        int bestOffset = 0, bestLength = 0, bestDistance = int.MaxValue;
        for (int i = 0; i < count; i++)
        {
            var entry = 6 + i * 16;
            int width = bytes[entry] == 0 ? 256 : bytes[entry];
            var length = BitConverter.ToInt32(bytes, entry + 8);
            var offset = BitConverter.ToInt32(bytes, entry + 12);
            var distance = Math.Abs(width - size * 2);
            if (distance < bestDistance) { bestDistance = distance; bestOffset = offset; bestLength = length; }
        }
        fixed (byte* p = &bytes[bestOffset])
            return Native.CreateIconFromResourceEx(p, (uint)bestLength, true, 0x00030000, size, size, 0);
    }

    public void Dispose()
    {
        var data = Data();
        Native.Shell_NotifyIconW(Native.NIM_DELETE, ref data);
    }
}
