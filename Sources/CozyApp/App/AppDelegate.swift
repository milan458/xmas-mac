import AppKit
import Combine

final class AppDelegate: NSObject, NSApplicationDelegate {
    private var overlayManager: OverlayManager?
    private var licenceWatch: AnyCancellable?

    func applicationWillFinishLaunching(_ notification: Notification) {
        // A Dock icon and app menu unless "Show SkyDrift in the Dock" is off; then menu bar only, as
        // before 1.2 (docs/CHANGE_PLAN.md, 2.3).
        NSApp.setActivationPolicy(AppSettings.shared.showInDock ? .regular : .accessory)
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        // Puts folder icons back after the holidays, licence or not.
        FolderIcons.shared.start()
        // An installed screen saver and a scene on the desktop follow the app's updates.
        ScreenSaverInstaller.shared.updateIfInstalled()
        Updater.shared.start()
        CostMonitor.shared.start()
        Wallpapers.shared.upgradeInstalledCopies()
        // Snow runs during the free trial and with an active licence: it starts the moment a key is
        // activated, and stops when the trial ends without one or the licence is removed (refunded, or
        // this Mac deactivated).
        let licence = LicenceManager.shared
        licence.start()
        licenceWatch = licence.$state
            .map { state -> Bool in
                switch state {
                case .active, .trial: return true
                case .unlicensed, .needsCheck: return false
                }
            }
            .removeDuplicates()
            .receive(on: RunLoop.main)
            .sink { [weak self] active in self?.setRunning(active) }
        // The first time only, the main window opens over the falling snow. Later launches (at login
        // too) open nothing; the Dock icon or the panel opens it.
        if MainWindow.neverShown, licence.runs {
            DispatchQueue.main.async { MainWindow.shared.show() }
        }
    }

    /// Clicking the Dock icon opens the main window. The snow's own windows are always "visible", so
    /// that flag says nothing here.
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        if LicenceManager.shared.runs {
            MainWindow.shared.show()
        } else {
            LicenceWindow.shared.show()
        }
        return false
    }

    /// skydrift:// links from Shortcuts, Raycast, Alfred or a script (docs/CHANGE_PLAN.md, 2.8).
    func application(_ application: NSApplication, open urls: [URL]) {
        RemoteControl.shared.open(urls)
    }

    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool {
        false
    }

    private func setRunning(_ running: Bool) {
        if running {
            LicenceWindow.shared.close()
            guard overlayManager == nil else { return }
            guard let manager = OverlayManager(settings: .shared, conditions: .shared) else {
                NSLog("SkyDrift: Metal is unavailable, snow is disabled")
                return
            }
            overlayManager = manager
            manager.start()
        } else {
            overlayManager?.shutDown()
            overlayManager = nil
            LicenceWindow.shared.show()
        }
    }
}
