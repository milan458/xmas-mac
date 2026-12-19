// Twin of Sources/CozyApp/UI/MenuBarIcon.swift
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using CozyKit;

namespace SkyDrift;

/// The SkyDrift mark for the notification area: logo C, "Sky and drift" (a ring of sky with a drift lying
/// in it and three flakes). Drawn in code in one colour, white on a dark taskbar and near-black on a light
/// one, as Windows' own tray icons are (the Mac tints a template image the same way). The geometry is
/// the mark's 24-unit grid from design/logo/brand.py; the flakes are a little larger than in the logo so
/// they survive at tray size.
internal static class MenuBarIcon
{
    static readonly Dictionary<(bool dot, bool light, int size), nint> icons = new();

    /// The mark in the 24-unit grid (y down), as one filled shape.
    static Geometry Mark(bool dot)
    {
        var ring = new EllipseGeometry(new Point(12, 12), 9.6, 9.6).GetWidenedPathGeometry(new Pen(Brushes.Black, 1.8));
        var drift = Geometry.Parse("M1,11.4 C4.6,10.6 7.6,11.6 10.4,13.4 C13.2,15.2 16.6,15.8 23,15.4 L23,24 L1,24 Z");
        var inside = new EllipseGeometry(new Point(12, 12), 9.1, 9.1);
        Geometry shape = Geometry.Combine(ring, Geometry.Combine(drift, inside, GeometryCombineMode.Intersect, null),
                                          GeometryCombineMode.Union, null);
        foreach (var (x, y, r) in new[] { (13.6, 6.0, 1.15), (17.4, 8.6, 1.0), (11.9, 9.6, 0.9) })
            shape = Geometry.Combine(shape, new EllipseGeometry(new Point(x, y), r, r), GeometryCombineMode.Union, null);
        if (dot)
        {
            // A gap around the dot so it reads apart from the ring.
            shape = Geometry.Combine(shape, new EllipseGeometry(new Point(20, 4), 4.8, 4.8), GeometryCombineMode.Exclude, null);
            shape = Geometry.Combine(shape, new EllipseGeometry(new Point(20, 4), 3.2, 3.2), GeometryCombineMode.Union, null);
        }
        shape.Freeze();
        return shape;
    }

    /// The mark as a picture `size` pixels square, in `color`.
    public static BitmapSource image(bool dot, int size, Color color)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(size / 24.0, size / 24.0));
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            dc.DrawGeometry(brush, null, Mark(dot));
            dc.Pop();
        }
        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    /// Whether the taskbar is light (Windows' "default app mode" is separate from the taskbar's).
    public static bool taskbarIsLight
    {
        get
        {
            try
            {
                return Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")
                    ?.GetValue("SystemUsesLightTheme") is int v && v != 0;
            }
            catch (Exception) { return false; }
        }
    }

    /// The tray icon (an HICON) for the taskbar as it is now, at the tray's icon size. Kept for the life
    /// of the app; don't destroy it.
    public static nint icon(bool dot)
    {
        var size = Math.Max(16, Native.GetSystemMetrics(49 /* SM_CXSMICON */));
        var light = taskbarIsLight;
        if (icons.TryGetValue((dot, light, size), out var cached)) return cached;
        nint handle = 0;
        try
        {
            var color = light ? Color.FromRgb(0x1C, 0x1C, 0x1C) : Colors.White;
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image(dot, size, color)));
            using var stream = new MemoryStream();
            encoder.Save(stream);
            var png = stream.ToArray();
            unsafe
            {
                // An icon resource may hold a PNG as it is (Windows Vista and later).
                fixed (byte* p = png)
                    handle = Native.CreateIconFromResourceEx(p, (uint)png.Length, true, 0x00030000, size, size, 0);
            }
        }
        catch (Exception e) { Log.Write($"Tray icon not drawn: {e.Message}"); }
        if (handle != 0) icons[(dot, light, size)] = handle;
        return handle;
    }

    public static string accessibilityDescription(bool dot) => dot ? "SkyDrift, today's surprise is out" : "SkyDrift";
}

/// Whether the tray icon shows its dot. Checked once a minute (the day can change) and whenever the
/// settings do.
internal sealed class SurpriseWatcher
{
    public static readonly SurpriseWatcher shared = new();
    public bool showsDot { get; private set; }
    /// The dot came or went.
    public event Action? Changed;
    /// Once a minute, after the check (for re-applying the tray icon).
    public event Action? Ticked;
    readonly DispatcherTimer timer;

    SurpriseWatcher()
    {
        refresh();
        timer = new DispatcherTimer(TimeSpan.FromSeconds(60), DispatcherPriority.Background, (_, _) =>
        {
            refresh();
            Ticked?.Invoke();
        }, Dispatcher.CurrentDispatcher);
        timer.Start();
        AppSettings.shared.Changed += refresh;
    }

    public void refresh()
    {
        var settings = AppSettings.shared;
        var dot = LicenceManager.shared.runs
            && SurpriseDot.shows(DateTime.UtcNow, settings.showAdvent && settings.snowEnabled, settings.surpriseSeenDay);
        if (dot == showsDot) return;
        showsDot = dot;
        Changed?.Invoke();
    }

    /// The panel was opened: today's surprise has been noticed.
    public void seen()
    {
        var today = SurpriseDot.dayKey(DateTime.UtcNow);
        if (AppSettings.shared.surpriseSeenDay != today) AppSettings.shared.surpriseSeenDay = today;
    }
}

/// Keeps the tray icon showing the mark, with the dot when today's surprise is out, in the taskbar's
/// colours (the Mac's `MenuBarLabel`).
internal static class MenuBarLabel
{
    static Action<nint, string>? setIcon;

    /// `setIcon(hIcon, tooltip)` is called now and whenever the icon should change (the dot, the taskbar
    /// theme), and once a minute so a restarted Explorer gets it back. Without it, the icon of the tray
    /// item App owns (App.control, id 1) is changed directly.
    public static void install(Action<nint, string>? setIcon = null)
    {
        var first = MenuBarLabel.setIcon is null;
        MenuBarLabel.setIcon = setIcon ?? SetTrayIcon;
        apply();
        if (!first) return;
        SurpriseWatcher.shared.Changed += apply;
        SurpriseWatcher.shared.Ticked += apply;
        var dispatcher = Dispatcher.CurrentDispatcher;
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
                dispatcher.BeginInvoke(apply);
        };
    }

    public static void apply()
    {
        var dot = SurpriseWatcher.shared.showsDot;
        var handle = MenuBarIcon.icon(dot);
        if (handle != 0) setIcon?.Invoke(handle, MenuBarIcon.accessibilityDescription(dot));
    }

    static unsafe void SetTrayIcon(nint icon, string tip)
    {
        var data = new Native.NOTIFYICONDATAW
        {
            cbSize = (uint)sizeof(Native.NOTIFYICONDATAW),
            hWnd = App.control,
            uID = 1,
            uFlags = Native.NIF_ICON | Native.NIF_TIP | Native.NIF_SHOWTIP,
            hIcon = icon,
        };
        var n = Math.Min(tip.Length, 127);
        for (int i = 0; i < n; i++) data.szTip[i] = tip[i];
        data.szTip[n] = '\0';
        Native.Shell_NotifyIconW(Native.NIM_MODIFY, ref data);
    }
}
