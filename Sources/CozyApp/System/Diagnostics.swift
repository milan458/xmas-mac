import AppKit
import CoreGraphics
import CozyKit

/// A plain-text report for debugging on the owner's Mac: screens, Dock geometry and the window list
/// as this app sees it (bounds and owners only; no window titles or contents).
enum Diagnostics {
    static func report() -> String {
        var lines: [String] = []
        let info = Bundle.main.infoDictionary
        lines.append("SkyDrift \(info?["CFBundleShortVersionString"] as? String ?? "dev") (\(info?["CFBundleVersion"] as? String ?? "-"))")
        lines.append("macOS \(ProcessInfo.processInfo.operatingSystemVersionString)")
        lines.append("Low Power Mode: \(ProcessInfo.processInfo.isLowPowerModeEnabled)")
        lines.append("")
        for (i, screen) in NSScreen.screens.enumerated() {
            lines.append("Screen \(i): frame \(fmt(screen.frame)) visible \(fmt(screen.visibleFrame)) scale \(screen.backingScaleFactor)")
        }
        lines.append("")
        let list = CGWindowListCopyWindowInfo([.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID) as? [[String: Any]] ?? []
        var dockWindows: [CGRect] = []
        var normal: [String] = []
        let frontPID = NSWorkspace.shared.frontmostApplication?.processIdentifier
        lines.append("Windows not at layer 0 (owner, layer, CG bounds):")
        let mainHeight = CGDisplayBounds(CGMainDisplayID()).height
        for entry in list {
            let owner = entry[kCGWindowOwnerName as String] as? String ?? "?"
            let layer = entry[kCGWindowLayer as String] as? Int ?? 0
            let bounds = (entry[kCGWindowBounds as String] as? NSDictionary).flatMap { CGRect(dictionaryRepresentation: $0 as CFDictionary) } ?? .zero
            if layer == 0 {
                // Bounds only; the active app's windows are marked, without naming it.
                let front = (entry[kCGWindowOwnerPID as String] as? pid_t) == frontPID ? " (active app)" : ""
                normal.append("  \(fmt(bounds))\(front)")
                continue
            }
            lines.append("  \(owner), \(layer), \(fmt(bounds))")
            if owner == "Dock" && layer == Int(CGWindowLevelForKey(.dockWindow)) {
                dockWindows.append(CGRect(x: bounds.minX, y: mainHeight - bounds.maxY, width: bounds.width, height: bounds.height))
            }
        }
        lines.append("Layer-0 windows (CG bounds), front to back: \(normal.count)")
        lines.append(contentsOf: normal.prefix(8))
        let options = NSApp.currentSystemPresentationOptions
        let named: [(NSApplication.PresentationOptions, String)] = [
            (.fullScreen, "full screen"), (.hideDock, "hide Dock"), (.autoHideDock, "auto-hide Dock"),
            (.hideMenuBar, "hide menu bar"), (.autoHideMenuBar, "auto-hide menu bar"),
        ]
        let shown = named.filter { options.contains($0.0) }.map(\.1)
        lines.append("Active app's presentation: \(shown.isEmpty ? "normal" : shown.joined(separator: ", "))")
        lines.append("")
        // What the Dock holds, as counts only (no app names), for checking the width estimate.
        let dock = DockSettings.read()
        let slots = DockLayout.slots(dock.contents)
        let iconSize = dock.tileSize.map { String(Int($0)) } ?? "not set"
        let recents = dock.contents.showRecents ? "on" : "off"
        let c = dock.contents
        lines.append("Dock settings: \(dock.orientation), icon size \(iconSize), pinned \(c.pinned.count), spacers \(c.spacers), "
                     + "stacks \(c.stacks), open apps \(c.running.count), recents \(recents), recents shown \(slots.recents)")
        if let edge = DockGeometry.topEdge(screens: NSScreen.screens, dockWindows: dockWindows, settings: dock) {
            let source = edge.estimated ? "estimated from its settings" : "from its window"
            lines.append("Dock edge (no Accessibility, \(source)): x \(Int(edge.minX)) width \(Int(edge.width)) y \(Int(edge.y))")
            let centre = CGPoint(x: edge.minX + edge.width / 2, y: edge.y)
            if let screen = NSScreen.screens.first(where: { $0.frame.minX <= centre.x && centre.x < $0.frame.maxX }) {
                let windows = list.compactMap { entry -> TrackedWindow? in
                    guard let id = entry[kCGWindowNumber as String] as? CGWindowID,
                          let pid = entry[kCGWindowOwnerPID as String] as? pid_t,
                          let layer = entry[kCGWindowLayer as String] as? Int,
                          let dict = entry[kCGWindowBounds as String] as? NSDictionary,
                          let b = CGRect(dictionaryRepresentation: dict as CFDictionary) else { return nil }
                    return TrackedWindow(id: id, pid: pid, layer: layer,
                                         frame: CGRect(x: b.minX, y: mainHeight - b.maxY, width: b.width, height: b.height))
                }
                let dockShown = dockWindows.contains { $0.intersects(screen.frame) }
                let hidden = ScreenTakeover.hides(ScreenTakeover.dock, on: screen.frame,
                                                  screens: NSScreen.screens.map(\.frame), windows: windows,
                                                  dockWindows: dockWindows)
                lines.append("Dock's window on its screen: \(dockShown ? "yes" : "no"); "
                             + "SkyDrift treats the Dock as hidden: \(hidden ? "yes" : "no")")
            }
        } else {
            lines.append("Dock edge (no Accessibility): not found")
        }
        return lines.joined(separator: "\n")
    }

    static func copyToPasteboard() {
        NSPasteboard.general.clearContents()
        NSPasteboard.general.setString(report(), forType: .string)
    }

    private static func fmt(_ r: CGRect) -> String {
        "(\(Int(r.minX)), \(Int(r.minY)), \(Int(r.width)) x \(Int(r.height)))"
    }
}
