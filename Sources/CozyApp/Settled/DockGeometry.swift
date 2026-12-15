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
