import AppKit
import CoreGraphics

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
        var normal = 0
        lines.append("Windows not at layer 0 (owner, layer, CG bounds):")
        let mainHeight = CGDisplayBounds(CGMainDisplayID()).height
        for entry in list {
            let owner = entry[kCGWindowOwnerName as String] as? String ?? "?"
            let layer = entry[kCGWindowLayer as String] as? Int ?? 0
            let bounds = (entry[kCGWindowBounds as String] as? NSDictionary).flatMap { CGRect(dictionaryRepresentation: $0 as CFDictionary) } ?? .zero
            if layer == 0 { normal += 1; continue }
            lines.append("  \(owner), \(layer), \(fmt(bounds))")
            if owner == "Dock" && layer == Int(CGWindowLevelForKey(.dockWindow)) {
                dockWindows.append(CGRect(x: bounds.minX, y: mainHeight - bounds.maxY, width: bounds.width, height: bounds.height))
            }
        }
        lines.append("Layer-0 windows: \(normal)")
        lines.append("")
        if let edge = DockGeometry.topEdge(screens: NSScreen.screens, dockWindows: dockWindows) {
            lines.append("Dock edge (no Accessibility): x \(Int(edge.minX)) width \(Int(edge.width)) y \(Int(edge.y))")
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
