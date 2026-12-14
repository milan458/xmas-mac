import AppKit
import Combine

final class AppDelegate: NSObject, NSApplicationDelegate {
    private var overlayManager: OverlayManager?
    private var licenceWatch: AnyCancellable?

    func applicationWillFinishLaunching(_ notification: Notification) {
        // Menu bar only. The bundled app also sets LSUIElement; this covers `swift run`.
        NSApp.setActivationPolicy(.accessory)
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        // Puts folder icons back after the holidays, licence or not.
        FolderIcons.shared.start()
        // An installed screen saver and a scene on the desktop follow the app's updates.
        ScreenSaverInstaller.shared.updateIfInstalled()
        Updater.shared.start()
        Wallpapers.shared.upgradeInstalledCopies()
        // Snow runs only with an active licence: it starts the moment a key is activated, and stops
        // if the licence is removed (refunded, or this Mac deactivated).
        let licence = LicenceManager.shared
        licence.start()
        licenceWatch = licence.$state
            .map { if case .active = $0 { return true } else { return false } }
            .removeDuplicates()
            .receive(on: RunLoop.main)
            .sink { [weak self] active in self?.setRunning(active) }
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
