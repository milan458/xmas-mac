import AppKit

/// Where the Dock's top edge is, worked out without the Accessibility permission (docs/PLAN.md, section 4).
///
/// The Dock's height comes from the gap between a screen's frame and its visible frame. Its width
/// comes from the Dock's own window in the window list, if that window is narrower than the screen.
/// If either is missing (Dock hidden, on the side, or reported full width) there is no Dock pile.
/// Whether the width works on current macOS is the open engineering test; "Copy Diagnostics" in the
/// panel reports what this Mac returns.
enum DockGeometry {
    struct Edge: Equatable {
        var minX: CGFloat
        var width: CGFloat
        var y: CGFloat
    }

    static func topEdge(screens: [NSScreen], dockWindows: [CGRect]) -> Edge? {
        for screen in screens {
            let frame = screen.frame
            let inset = screen.visibleFrame.minY - frame.minY
            guard inset > 4 else { continue } // Dock not at the bottom of this screen, or hidden.
            let candidates = dockWindows.filter {
                $0.intersects(frame) && abs($0.minY - frame.minY) < 2 && $0.width < frame.width - 20
            }
            guard let dock = candidates.max(by: { $0.width < $1.width }) else { return nil }
            return Edge(minX: dock.minX, width: dock.width, y: screen.visibleFrame.minY)
        }
        return nil
    }
}
