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
/// - many windows left together (Mission Control, a Space change the notification missed).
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
    public static let undoWindow = 1.5
    /// More windows than this leaving in one poll is not the user minimising them.
    public static let maxAtOnce = 3
    /// A window that appears within this many points of where one left is the same window's tab.
    public static let tabTolerance: CGFloat = 4

    public private(set) var marked: [UInt32: Mark] = [:]
    private var previous: [UInt32: Window] = [:]
    private var lastSpaceChange = -Double.infinity

    public init() {}

    public var count: Int { marked.count }

    /// One look at the screen. `onScreen`: the normal windows on screen now. `exists`: whether a
    /// window that has just left the screen still exists (asked only for those). `hidden`: whether
    /// an app is hidden. Returns true when the count changed.
    @discardableResult
    public mutating func observe(onScreen: [Window], now: Double, exists: (UInt32) -> Bool,
                                 hidden: (Int32) -> Bool) -> Bool {
        let before = marked.count
        var current: [UInt32: Window] = [:]
        for window in onScreen { current[window.id] = window }
        for id in current.keys { marked[id] = nil }

        let left = previous.values.filter { current[$0.id] == nil }
        if !left.isEmpty, left.count <= MinimisedWindows.maxAtOnce,
           now - lastSpaceChange > MinimisedWindows.undoWindow {
            let appeared = current.values.filter { previous[$0.id] == nil }
            for window in left where !hidden(window.pid) {
                let tab = appeared.contains { $0.pid == window.pid && Self.sameFrame($0.frame, window.frame) }
                if !tab && exists(window.id) {
                    marked[window.id] = Mark(pid: window.pid, since: now)
                }
            }
        }
        previous = current
        return marked.count != before
    }

    /// The desktop changed: windows left because of that, not because they were minimised.
    public mutating func spaceChanged(now: Double) {
        lastSpaceChange = now
        marked = marked.filter { now - $0.value.since > MinimisedWindows.undoWindow }
    }

    /// An app was hidden: its windows left with it.
    public mutating func appHidden(pid: Int32, now: Double) {
        marked = marked.filter { $0.value.pid != pid || now - $0.value.since > MinimisedWindows.undoWindow }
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
