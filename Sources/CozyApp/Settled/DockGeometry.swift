import AppKit
import CozyKit

/// Where the Dock's top edge is, worked out without the Accessibility permission (docs/PLAN.md, section 4).
///
/// The Dock's height comes from the gap between a screen's frame and its visible frame. Its width
/// comes from the Dock's own window in the window list, if that window is narrower than the screen.
/// On current macOS the Dock's window covers the whole screen, so the width is estimated instead
/// from what the Dock holds (`DockSettings`, `DockLayout`), centred on its screen. A Dock that is
/// hidden or on the side has no pile. "Copy Diagnostics" in the panel reports what this Mac returns.
enum DockGeometry {
    struct Edge: Equatable {
        var minX: CGFloat
        var width: CGFloat
        var y: CGFloat
        /// Worked out from the Dock's settings rather than measured from its window.
        var estimated = false
        /// The icon size the estimate used, points.
        var tileSize: CGFloat = 0
    }

    static func topEdge(screens: [NSScreen], dockWindows: [CGRect], settings: DockSettings.Reading?) -> Edge? {
        for screen in screens {
            let frame = screen.frame
            let inset = screen.visibleFrame.minY - frame.minY
            guard inset > 4 else { continue } // Dock not at the bottom of this screen, or hidden.
            let candidates = dockWindows.filter {
                $0.intersects(frame) && abs($0.minY - frame.minY) < 2 && $0.width < frame.width - 20
            }
            if let dock = candidates.max(by: { $0.width < $1.width }) {
                return Edge(minX: dock.minX, width: dock.width, y: screen.visibleFrame.minY)
            }
            guard let settings, settings.orientation == "bottom" else { return nil }
            let tile = settings.tileSize ?? DockLayout.tileSize(dockHeight: Double(inset))
            let edge = DockLayout.edge(screenMinX: Double(frame.minX), screenWidth: Double(frame.width),
                                       tileSize: tile, contents: settings.contents)
            return Edge(minX: CGFloat(edge.minX), width: CGFloat(edge.width), y: screen.visibleFrame.minY, estimated: true,
                        tileSize: CGFloat(tile))
        }
        return nil
    }
}

/// Whether an app has taken a screen over, hiding the Dock and the menu bar there. Three signs, all
/// readable without any permission:
/// - the Dock's own window has left that screen. It is in the window list whenever the Dock shows
///   (covering the whole screen on current macOS) and goes when a full-screen Space is in front.
///   This is the one that catches Chrome, whose full-screen window is several strips, none of them
///   the size of the screen, and which leaves its presentation options at normal;
/// - a normal window fills the screen;
/// - the active app has asked for the Dock or menu bar to hide (a slideshow, a game). With several
///   screens that only counts when its front window is on this one.
enum ScreenTakeover {
    static let dock: NSApplication.PresentationOptions = [.fullScreen, .hideDock, .autoHideDock]
    static let menuBar: NSApplication.PresentationOptions = [.fullScreen, .hideMenuBar, .autoHideMenuBar]

    /// `dockWindows`: the Dock's windows from the window list, or nil when the Dock is not expected on
    /// this screen (on another screen, on a side, or set to hide itself), so its absence means nothing.
    static func hides(_ what: NSApplication.PresentationOptions, on screen: CGRect, screens: [CGRect],
                      windows: [TrackedWindow], dockWindows: [CGRect]?) -> Bool {
        if let dockWindows, !dockWindows.contains(where: { $0.intersects(screen) }) { return true }
        if windows.contains(where: { $0.layer == 0 && PlaySystem.coversScreen($0.frame, screen) }) { return true }
        guard !activeOptions().isDisjoint(with: what) else { return false }
        guard screens.count > 1 else { return true }
        let pid = NSWorkspace.shared.frontmostApplication?.processIdentifier
        guard let front = windows.first(where: { $0.layer == 0 && $0.pid == pid }) else { return true }
        return screen.contains(CGPoint(x: front.frame.midX, y: front.frame.midY))
    }

    /// Whether the Dock is set to show along the bottom of `screen` (its visible frame leaves room for it).
    static func expectsDock(_ screen: NSScreen) -> Bool {
        screen.visibleFrame.minY - screen.frame.minY > 4
    }

    // The renderer asks every frame; the options are read at most a few times a second (main thread only).
    private static var cachedOptions: NSApplication.PresentationOptions = []
    private static var readAt: CFTimeInterval = -1

    private static func activeOptions() -> NSApplication.PresentationOptions {
        let now = CACurrentMediaTime()
        if now - readAt > 0.25 {
            cachedOptions = NSApp.currentSystemPresentationOptions
            readAt = now
        }
        return cachedOptions
    }
}
