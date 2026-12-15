import AppKit
import CozyKit

/// What the Dock holds, for `DockLayout`'s width estimate: the Dock's own settings (icon size,
/// pinned apps, stacks, recent apps), which any app can read without a permission prompt, and the
/// open apps that show in it. Only counts and bundle ids are read, nothing about windows.
enum DockSettings {
    struct Reading: Equatable {
        /// The icon size setting, nil if the Dock has never had it set.
        var tileSize: Double?
        /// "bottom", "left" or "right".
        var orientation: String
        var contents: DockLayout.Contents
        /// "Minimise windows into application icon": minimised windows then take no tile of their own.
        var minimiseIntoApp = false
    }

    static func read() -> Reading {
        let domain = "com.apple.dock" as CFString
        CFPreferencesAppSynchronize(domain)
        func value(_ key: String) -> Any? { CFPreferencesCopyAppValue(key as CFString, domain) }
        func bundleID(_ tile: [String: Any]) -> String? {
            (tile["tile-data"] as? [String: Any])?["bundle-identifier"] as? String
        }

        var pinned: [String?] = []
        var spacers = 0.0
        for tile in value("persistent-apps") as? [[String: Any]] ?? [] {
            switch tile["tile-type"] as? String {
            case "spacer-tile": spacers += 1
            case "small-spacer-tile": spacers += 0.5
            default: pinned.append(bundleID(tile))
            }
        }
        let stacks = (value("persistent-others") as? [[String: Any]] ?? []).count
        let recent = (value("recent-apps") as? [[String: Any]] ?? []).compactMap(bundleID)
        let running = NSWorkspace.shared.runningApplications
            .filter { $0.activationPolicy == .regular }
            .map { $0.bundleIdentifier ?? "pid.\($0.processIdentifier)" }
        let contents = DockLayout.Contents(pinned: pinned, spacers: spacers, stacks: stacks, running: running,
                                           recent: recent,
                                           showRecents: (value("show-recents") as? NSNumber)?.boolValue ?? true,
                                           recentCount: (value("show-recent-count") as? NSNumber)?.intValue ?? 3)
        return Reading(tileSize: (value("tilesize") as? NSNumber)?.doubleValue,
                       orientation: value("orientation") as? String ?? "bottom",
                       contents: contents,
                       minimiseIntoApp: (value("minimize-to-application") as? NSNumber)?.boolValue ?? false)
    }

    /// Desktops and full-screen Spaces on each display, from the Spaces preferences (readable without
    /// a permission). Nil when they cannot be read.
    static func spaces() -> [(desktops: Int, fullScreen: Int)]? {
        let domain = "com.apple.spaces" as CFString
        CFPreferencesAppSynchronize(domain)
        guard let config = CFPreferencesCopyAppValue("SpacesDisplayConfiguration" as CFString, domain) as? [String: Any],
              let data = config["Management Data"] as? [String: Any],
              let monitors = data["Monitors"] as? [[String: Any]] else { return nil }
        let counts = monitors.compactMap { monitor -> (desktops: Int, fullScreen: Int)? in
            guard let spaces = monitor["Spaces"] as? [[String: Any]] else { return nil }
            let full = spaces.filter { ($0["type"] as? Int) == 4 }.count
            return (spaces.count - full, full)
        }
        return counts.isEmpty ? nil : counts
    }
}
