import AppKit

/// Borderless, transparent, click-through window covering one screen. A non-activating panel, so a
/// click it does take (picking up a snowball) leaves the app in front active and its window key.
final class OverlayWindow: NSPanel {
    init(screen: NSScreen) {
        super.init(contentRect: screen.frame, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered,
                   defer: false)
        setFrame(screen.frame, display: false)
        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        ignoresMouseEvents = true
        isReleasedWhenClosed = false
        animationBehavior = .none
        // Panels hide when their app is not active; this one is shown while other apps are.
        hidesOnDeactivate = false
        isFloatingPanel = false
        // Every Space, fixed in Mission Control, skipped by Cmd-`. No .fullScreenAuxiliary, so the
        // overlay is absent over full-screen apps and its occlusion state pauses rendering there.
        collectionBehavior = [.canJoinAllSpaces, .stationary, .ignoresCycle]
    }

    /// While an effect wants input (scraping frost, stopping the bury), the overlay takes clicks
    /// and keys; otherwise every click goes through to the windows underneath.
    var interactive = false {
        didSet { updateMouse() }
    }

    /// The pointer is over a snowball, or carrying one: a click there picks it up instead of going
    /// through. Only mouse clicks; keys still go to the app in front.
    var catchesPointer = false {
        didSet { updateMouse() }
    }

    private func updateMouse() {
        let ignore = !(interactive || catchesPointer)
        if ignoresMouseEvents != ignore { ignoresMouseEvents = ignore }
    }

    override var canBecomeKey: Bool { interactive }
    override var canBecomeMain: Bool { false }

    static func level(behindWindows: Bool) -> NSWindow.Level {
        if behindWindows {
            // Just above the desktop icons, below every normal window.
            return NSWindow.Level(rawValue: Int(CGWindowLevelForKey(.desktopIconWindow)) + 1)
        }
        return .statusBar
    }
}
