using System.Windows;
using System.Windows.Threading;

namespace SkyDrift;

/// What AppDelegate.swift does for the windows at launch, in one call for the integrator:
/// the tray click opens the panel, the tray icon follows the surprise dot, the licence window
/// comes and goes with the licence, and the main window opens over the snow the first time only.
internal static class UIStart
{
    static DispatcherTimer? licenceTimer;
    static bool? lastRuns;

    /// Raised on the UI thread when the licence starts or stops letting the snow run (AppDelegate's
    /// setRunning). The integrator starts or stops the overlays here; the windows are handled already.
    public static event Action<bool>? RunningChanged;

    /// Call once on the UI thread after the tray icon exists (from App.onLaunch).
    public static void install()
    {
        App.onTrayClick = point => MenuPanelWindow.shared.toggle(point);
        MenuBarLabel.install();

        licenceTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        licenceTimer.Tick += (_, _) => checkLicence();
        licenceTimer.Start();
        checkLicence();

        // The first time only, the main window opens over the falling snow. Later launches (at sign-in
        // too) open nothing; the tray icon or a second launch opens it.
        if (MainWindow.neverShown && LicenceManager.shared.runs)
            Dispatcher.CurrentDispatcher.BeginInvoke(() => MainWindow.shared.show());
    }

    /// A second launch of SkyDrift (the Mac's Dock-icon click): the main window, or the licence
    /// window while the licence does not let SkyDrift run.
    public static void reopen()
    {
        if (LicenceManager.shared.runs) MainWindow.shared.show();
        else LicenceWindow.shared.show();
    }

    static void checkLicence()
    {
        var runs = LicenceManager.shared.runs;
        if (runs == lastRuns) return;
        lastRuns = runs;
        if (runs) LicenceWindow.shared.close();
        else LicenceWindow.shared.show();
        RunningChanged?.Invoke(runs);
    }
}
