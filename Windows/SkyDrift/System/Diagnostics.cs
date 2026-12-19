using System.Globalization;
using System.Runtime.InteropServices;
using CozyKit;

namespace SkyDrift;

/// A plain-text report for debugging on someone's PC: screens, the taskbar and the window list as this
/// app sees it (bounds and window classes only; no window titles or contents), the settings, and the end
/// of the log. Twin of Diagnostics.swift; the Mac's Dock and Spaces sections become the taskbar and
/// virtual desktops (cloaked windows).
internal static class Diagnostics
{
    public static string report()
    {
        var lines = new List<string>();
        lines.Add($"SkyDrift {App.version} (Windows, {RuntimeInformation.ProcessArchitecture})");
        lines.Add($"Windows {Environment.OSVersion.Version} ({RuntimeInformation.OSDescription})");
        var conditions = SystemConditions.shared;
        lines.Add($"Battery saver: {conditions.lowPowerMode}; on battery: {conditions.onBattery}; animations off: {conditions.reduceMotion}");
        // A paid key only unlocks a live build.
        lines.Add($"Licence mode: {LicenceManager.shared.mode.rawValue}");
        lines.Add($"Cost (own process, CPU averaged over 10 s): {CostMonitor.shared.line}");
        lines.Add(LicenceManager.shared.state switch
        {
            LicenceManager.State.Active a => $"Licence: active, {a.record.plan.title}",
            LicenceManager.State.NeedsCheck n => $"Licence: needs a check, {n.record.plan.title}",
            LicenceManager.State.Trial t => $"Licence: free trial, ends {t.endsAt.ToLocalTime().ToString("d MMM yyyy HH:mm", CultureInfo.InvariantCulture)}",
            _ => "Licence: none (trial over)",
        });
        lines.Add($"Camera in use: {CallMonitor.shared.cameraInUse}; microphone in use: {CallMonitor.shared.microphoneInUse}");
        lines.Add($"Snow rests: {SnowScheduler.shared.quietReason ?? "no"}");
        lines.Add("");
        for (var i = 0; i < Screens.all.Count; i++)
        {
            var screen = Screens.all[i];
            lines.Add($"Screen {i}: {screen.id} frame {fmt(screen.frame)} visible {fmt(screen.visibleFrame)} " +
                      $"scale {screen.dpiScale.ToString(CultureInfo.InvariantCulture)}{(screen.primary ? " (primary)" : "")}");
        }
        lines.Add($"Taskbar auto-hides: {Taskbar.AutoHides()}");
        lines.Add("");
        lines.AddRange(windowList());
        lines.Add("");
        lines.Add($"Settings: {AppSettings.shared.Dump()}");
        lines.Add("");
        lines.Add("Log, latest last:");
        lines.Add(Log.Tail(60));
        return string.Join(Environment.NewLine, lines);
    }

    /// Top-level windows front to back, with their class and bounds in global points. Topmost windows and
    /// windows on other virtual desktops are listed apart; the active program's windows are marked
    /// without naming it.
    static unsafe List<string> windowList()
    {
        var normal = new List<string>();
        var topmost = new List<string>();
        var cloaked = 0;
        var foreground = Native.GetForegroundWindow();
        Native.GetWindowThreadProcessId(foreground, out var frontPID);
        var own = Native.GetCurrentProcessId();
        Native.EnumWindows((hwnd, _) =>
        {
            if (!Native.IsWindowVisible(hwnd) || Native.IsIconic(hwnd)) return true;
            if (Native.IsCloaked(hwnd))
            {
                cloaked++;
                return true;
            }
            var ex = (uint)(long)Native.GetWindowLongPtr(hwnd, Native.GWL_EXSTYLE);
            if (!Native.FrameBounds(hwnd, out var bounds) || bounds.width <= 0 || bounds.height <= 0) return true;
            Native.GetWindowThreadProcessId(hwnd, out var pid);
            var marks = (pid == frontPID ? " (active app)" : "") + (pid == own ? " (SkyDrift)" : "")
                + ((ex & Native.WS_EX_TRANSPARENT) != 0 ? " click-through" : "") + ((ex & Native.WS_EX_TOOLWINDOW) != 0 ? " tool" : "");
            var row = $"  {Native.ClassName(hwnd)} {fmt(Screens.ToGlobal(bounds))}{marks}";
            if ((ex & Native.WS_EX_TOPMOST) != 0) topmost.Add(row); else normal.Add(row);
            return true;
        }, 0);
        var lines = new List<string> { $"Topmost windows (class, global bounds): {topmost.Count}" };
        lines.AddRange(topmost.Take(30));
        lines.Add($"Other windows (class, global bounds), front to back: {normal.Count}");
        lines.AddRange(normal.Take(20));
        lines.Add($"Windows on other virtual desktops or hidden by the shell (cloaked): {cloaked}");
        return lines;
    }

    /// Copies the report for an email to support (the Mac's pasteboard).
    public static void copyToPasteboard()
    {
        var text = report();
        // The clipboard can be held for a moment by another program: try a few times.
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                System.Windows.Clipboard.SetDataObject(text, copy: true);
                return;
            }
            catch (ExternalException) { Thread.Sleep(50); }
        }
        Log.Write("Copy Diagnostics: the clipboard was busy");
    }

    static string fmt(Rect r) => $"({(int)r.minX}, {(int)r.minY}, {(int)r.width} x {(int)r.height})";
}
