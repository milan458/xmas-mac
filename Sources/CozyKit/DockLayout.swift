import Foundation

/// An estimate of how wide a bottom Dock is, from what is in it, for Macs where the window list
/// does not give the Dock's size. On current macOS the Dock's window covers the whole screen, and
/// the only other way to measure it is the Accessibility permission, which SkyDrift never asks
/// for. The Dock's height comes from the screen's visible frame (exact); its width is worked out
/// here from its own settings (icon size, pinned apps, stacks) and the apps that are open.
///
/// Layout of a bottom Dock, left to right: Finder, the pinned apps (and spacers), then open apps
/// that are not pinned. With "Show suggested and recent apps" on, those open apps and up to three
/// recent ones sit after a divider instead. Then a divider, the stacks (Downloads and other folders)
/// and the Trash. Every icon takes one slot a little wider than the icon size; the plate reaches a
/// little past the first and last slot. Minimised windows also get slots, after the stacks (unless
/// they go into their app's icon): `MinimisedWindows` counts them.
public enum DockLayout {
    public struct Contents: Equatable {
        /// Bundle ids of the pinned apps in order, nil for a pinned item that is not an app.
        public var pinned: [String?]
        /// Spacer tiles among the pinned apps: a full one counts 1, a small one 0.5.
        public var spacers: Double
        /// Pinned stacks and folders on the right (Downloads and so on), not counting the Trash.
        public var stacks: Int
        /// Bundle ids of open apps that show in the Dock (regular apps), in any order.
        public var running: [String]
        /// Bundle ids of recent apps, most recent first.
        public var recent: [String]
        public var showRecents: Bool
        public var recentCount: Int
        /// Minimised windows with their own tile (zero when they go into their app's icon).
        public var minimised: Int

        public init(pinned: [String?], spacers: Double = 0, stacks: Int, running: [String], recent: [String] = [],
                    showRecents: Bool = true, recentCount: Int = 3, minimised: Int = 0) {
            self.minimised = minimised
            self.pinned = pinned
            self.spacers = spacers
            self.stacks = stacks
            self.running = running
            self.recent = recent
            self.showRecents = showRecents
            self.recentCount = recentCount
        }
    }

    public static let finder = "com.apple.finder"

    // Measured on macOS 27 (owner's Mac, 15 Dec 2026): icon size 55, icons 59 points apart, a Dock
    // 81 points tall, plate 922 points wide with 15 icons and one divider.

    /// Distance between neighbouring icons, as a multiple of the icon size.
    public static let pitch = 1.075
    /// Gap a divider adds, in icon slots.
    public static let dividerWidth = 0.45
    /// How far the plate reaches past the outer edge of the first and last slot, in slots.
    public static let endPadding = 0.08
    /// Points either side of an estimated Dock where the drift is not drawn, in case the estimate is a
    /// little narrow. The drift runs on behind the Dock (it keeps filling there, out of sight), so it
    /// meets the Dock's sides and stays put when the Dock grows or shrinks; a wide clear margin here
    /// read as an invisible wall that moved with the Dock (owner, 15 Dec 2026).
    public static let groundMargin = 4.0
    /// The Dock's height over its icon size, used when the icon size setting is missing.
    public static let heightPerTile = 1.47

    /// Icons in each part of the Dock. The right-hand part holds the stacks, minimised windows and Trash.
    public static func slots(_ c: Contents) -> (apps: Double, recents: Int, stacks: Int) {
        let pinnedIDs = Set(c.pinned.compactMap { $0 } + [finder])
        var unpinned: [String] = []
        for id in c.running where !pinnedIDs.contains(id) && !unpinned.contains(id) { unpinned.append(id) }
        var apps = 1 + Double(c.pinned.count) + c.spacers
        var recents = 0
        if c.showRecents {
            // Open apps that are not pinned, plus recent ones up to the recent count.
            var shown = unpinned
            var added = 0
            for id in c.recent where added < c.recentCount && !pinnedIDs.contains(id) {
                added += 1
                if !shown.contains(id) { shown.append(id) }
            }
            recents = shown.count
        } else {
            apps += Double(unpinned.count)
        }
        return (apps, recents, c.stacks + 1 + c.minimised)
    }

    /// The plate's width in points for icons of `tileSize` points.
    public static func width(tileSize: Double, contents: Contents) -> Double {
        let s = slots(contents)
        let dividers = 1 + (s.recents > 0 ? 1 : 0)
        let icons = s.apps + Double(s.recents) + Double(s.stacks)
        return tileSize * pitch * (icons + Double(dividers) * dividerWidth + 2 * endPadding)
    }

    /// The icon size of a Dock `height` points tall, for when the setting is missing.
    public static func tileSize(dockHeight height: Double) -> Double {
        min(128, max(16, height / heightPerTile))
    }

    /// The Dock's top edge on a screen whose frame starts at `screenMinX` and is `screenWidth`
    /// wide: centred, and never wider than the screen (the Dock shrinks its icons to fit).
    public static func edge(screenMinX: Double, screenWidth: Double, tileSize: Double,
                            contents: Contents) -> (minX: Double, width: Double) {
        let width = min(screenWidth - 8, width(tileSize: tileSize, contents: contents))
        return (screenMinX + (screenWidth - width) / 2, width)
    }
}
