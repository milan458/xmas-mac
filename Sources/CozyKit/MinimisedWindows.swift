#if canImport(CoreGraphics)
import CoreGraphics
#endif
import Foundation

/// Counts minimised windows, which each take a tile in the Dock and so widen it, without the
/// Accessibility permission. The window list does not say which windows are minimised: one that is
/// minimised looks the same as one on another desktop, in a hidden app, or closed but kept by its
/// app (owner's diagnostics, 15 Dec 2026). So the count is built by watching: a normal window that
/// leaves the screen while it still exists was minimised, unless
/// - the Space changed (every window on the desktop leaves at once; `spaceChanged` undoes marks
///   made just before the notification arrived),
/// - its app was hidden (`appHidden` likewise),
/// - another window of the same app took its place (switching tabs: each tab is a window), or
/// - many windows left together (Mission Control, a Space change the notification missed), or
/// - it is as wide as its screen (a full-screen app's window going with its Space).
/// Space changes animate, so windows that leave up to `undoWindow` seconds either side of one do
/// not count (owner's log: some left four seconds after).
/// A marked window that is back on screen, or gone for good, stops counting.
public struct MinimisedWindows: Equatable {
    public struct Window: Equatable {
        public var id: UInt32
        public var pid: Int32
        public var frame: CGRect

        public init(id: UInt32, pid: Int32, frame: CGRect) {
            self.id = id
            self.pid = pid
            self.frame = frame
        }
    }

    public struct Mark: Equatable, Codable {
        public var pid: Int32
        public var since: Double
    }

    /// Marks this recent are undone when the Space changes or their app hides.
    public static let undoWindow = 3.0
    /// More windows than this leaving in one poll is not the user minimising them.
    public static let maxAtOnce = 3
    /// A window that appears within this many points of where one left is the same window's tab.
    public static let tabTolerance: CGFloat = 4

    /// A window that exists but is not on screen, as SkyDrift finds it when it starts.
    public struct OffScreen: Equatable {
        public var id: UInt32
        public var pid: Int32
        /// Cocoa coordinates.
        public var frame: CGRect

        public init(id: UInt32, pid: Int32, frame: CGRect) {
            self.id = id
            self.pid = pid
            self.frame = frame
        }
    }

    public private(set) var marked: [UInt32: Mark] = [:]
    /// What happened lately, newest last, for Copy Diagnostics.
    public private(set) var events: [String] = []
    private var previous: [UInt32: Window] = [:]
    private var lastSpaceChange = -Double.infinity

    public init() {}

    public var count: Int { marked.count }

    /// One look at the screen. `onScreen`: the normal windows on screen now. `exists`: whether a
    /// window that has just left the screen still exists (asked only for those). `hidden`: whether
    /// an app is hidden. Returns true when the marks changed.
    @discardableResult
    public mutating func observe(onScreen: [Window], now: Double, screens: [CGRect] = [], exists: (UInt32) -> Bool,
                                 hidden: (Int32) -> Bool) -> Bool {
        let before = marked
        var current: [UInt32: Window] = [:]
        for window in onScreen { current[window.id] = window }
        for id in current.keys where marked[id] != nil {
            marked[id] = nil
            note("#\(id) back on screen", now)
        }

        let left = previous.values.filter { current[$0.id] == nil }
        if !left.isEmpty, left.count <= MinimisedWindows.maxAtOnce,
           now - lastSpaceChange > MinimisedWindows.undoWindow {
            let appeared = current.values.filter { previous[$0.id] == nil }
            for window in left {
                if screens.contains(where: { window.frame.width >= $0.width - 1 && window.frame.intersects($0) }) {
                    note("#\(window.id) left: as wide as the screen (a full-screen Space)", now)
                } else if hidden(window.pid) {
                    note("#\(window.id) left: app hidden", now)
                } else if appeared.contains(where: { $0.pid == window.pid && Self.sameFrame($0.frame, window.frame) }) {
                    note("#\(window.id) left: another tab took its place", now)
                } else if !exists(window.id) {
                    note("#\(window.id) left: closed", now)
                } else {
                    marked[window.id] = Mark(pid: window.pid, since: now)
                    note("#\(window.id) left: minimised", now)
                }
            }
        } else if !left.isEmpty {
            note("\(left.count) left at once or just after a Space change: not counted", now)
        }
        previous = current
        return marked != before
    }

    /// The desktop changed: windows left because of that, not because they were minimised.
    public mutating func spaceChanged(now: Double) {
        lastSpaceChange = now
        let before = marked.count
        marked = marked.filter { now - $0.value.since > MinimisedWindows.undoWindow }
        note("Space changed" + (marked.count < before ? ": undid \(before - marked.count)" : ""), now)
    }

    /// An app was hidden: its windows left with it.
    public mutating func appHidden(pid: Int32, now: Double) {
        let before = marked.count
        marked = marked.filter { $0.value.pid != pid || now - $0.value.since > MinimisedWindows.undoWindow }
        if marked.count < before { note("app hidden: undid \(before - marked.count)", now) }
    }

    /// A first count when SkyDrift starts with nothing saved: windows minimised before it ran were
    /// never seen leaving. Of the windows that exist but are off screen it counts only those it can
    /// tell are minimised, so it may count too few but not too many (too many would push the Dock's
    /// snow past its ends):
    /// - none at all with more than one desktop (a window there is off screen too);
    /// - not a window as wide as its screen (a full-screen Space), nor any other window of an app that
    ///   has one: such an app's kept, hidden windows look just like minimised ones;
    /// - not a window sitting exactly in a screen's bottom-left corner: apps keep windows there that
    ///   were never shown;
    /// - not a window of a hidden app.
    /// `appHidden` says whether an app is hidden; apps that do not show in the Dock are left out
    /// before this is called.
    public mutating func seed(_ windows: [OffScreen], screens: [CGRect], oneDesktop: Bool, now: Double,
                              appHidden: (Int32) -> Bool) {
        guard oneDesktop else {
            note("first count: skipped, more than one desktop", now)
            return
        }
        func fullScreen(_ frame: CGRect) -> Bool {
            screens.contains { frame.width >= $0.width - 1 && frame.intersects($0) }
        }
        func inCorner(_ frame: CGRect) -> Bool {
            screens.contains { abs(frame.minX - $0.minX) <= 1 && abs(frame.minY - $0.minY) <= 1 }
        }
        let fullScreenApps = Set(windows.filter { fullScreen($0.frame) }.map(\.pid))
        var added = 0
        for window in windows where marked[window.id] == nil {
            guard !fullScreenApps.contains(window.pid), !inCorner(window.frame), !appHidden(window.pid) else { continue }
            marked[window.id] = Mark(pid: window.pid, since: now - 3600)
            added += 1
        }
        note("first count: \(added) of \(windows.count) off-screen windows", now)
    }

    private mutating func note(_ text: String, _ now: Double) {
        events.append("\(Int(now.rounded())) s: \(text)")
        if events.count > 12 { events.removeFirst(events.count - 12) }
    }

    /// Drops marks for windows that are gone (closed, or their app quit). `existing`: every window
    /// that exists now, on screen or not.
    @discardableResult
    public mutating func prune(existing: Set<UInt32>) -> Bool {
        let before = marked.count
        marked = marked.filter { existing.contains($0.key) }
        return marked.count != before
    }

    /// Marks kept from an earlier run (SkyDrift was updated or restarted while windows stayed
    /// minimised). `offScreen`: windows that exist now and are not on screen, with their app's process.
    /// A mark only comes back for the same window of the same app (window numbers start over after
    /// a restart of the Mac).
    public mutating func restore(_ saved: [UInt32: Mark], offScreen: [UInt32: Int32]) {
        for (id, mark) in saved where offScreen[id] == mark.pid { marked[id] = mark }
    }

    private static func sameFrame(_ a: CGRect, _ b: CGRect) -> Bool {
        abs(a.minX - b.minX) <= tabTolerance && abs(a.minY - b.minY) <= tabTolerance
            && abs(a.width - b.width) <= tabTolerance && abs(a.height - b.height) <= tabTolerance
    }
}
