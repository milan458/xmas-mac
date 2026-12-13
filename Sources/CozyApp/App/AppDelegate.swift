import AppKit

final class AppDelegate: NSObject, NSApplicationDelegate {
    private var overlayManager: OverlayManager?

    func applicationWillFinishLaunching(_ notification: Notification) {
        // Menu bar only. The bundled app also sets LSUIElement; this covers `swift run`.
        NSApp.setActivationPolicy(.accessory)
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        // No setup screen and no permission prompt: snow starts falling straight away.
        FolderIcons.shared.start()
        guard let manager = OverlayManager(settings: .shared, conditions: .shared) else {
            NSLog("SkyDrift: Metal is unavailable, snow is disabled")
            return
        }
        overlayManager = manager
        manager.start()
    }
}
