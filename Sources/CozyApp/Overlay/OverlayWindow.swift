import AppKit

/// Borderless, transparent, click-through window covering one screen.
final class OverlayWindow: NSWindow {
    init(screen: NSScreen) {
        super.init(contentRect: screen.frame, styleMask: [.borderless], backing: .buffered, defer: false)
        setFrame(screen.frame, display: false)
        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        ignoresMouseEvents = true
        isReleasedWhenClosed = false
        animationBehavior = .none
        // Every Space, fixed in Mission Control, skipped by Cmd-`. No .fullScreenAuxiliary, so the
        // overlay is absent over full-screen apps and its occlusion state pauses rendering there.
        collectionBehavior = [.canJoinAllSpaces, .stationary, .ignoresCycle]
    }

    /// While an effect wants input (scraping frost, stopping the bury), the overlay takes clicks
    /// and keys; otherwise every click goes through to the windows underneath.
    var interactive = false {
        didSet { ignoresMouseEvents = !interactive }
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
