import AppKit
import CoreGraphics

/// An on-screen window, as read from the window list (no permission needed for bounds).
struct TrackedWindow: Equatable {
    let id: CGWindowID
    let pid: pid_t
    let layer: Int
    /// Global Cocoa coordinates (origin at the bottom-left of the main display, y up).
    let frame: CGRect
}

struct WindowSnapshot {
    /// Front to back. Normal windows (layer 0) and floating ones above them (layers 1...19);
    /// excludes the Dock, menu bar, desktop and this app.
    var windows: [TrackedWindow]
    /// Frames of windows owned by the Dock at the Dock's level (see `DockGeometry`).
    var dockWindows: [CGRect]
    var timestamp: CFTimeInterval

    static let empty = WindowSnapshot(windows: [], dockWindows: [], timestamp: 0)
}

/// Polls `CGWindowListCopyWindowInfo` off the main thread: 10 times a second normally, and at the
/// display rate for a moment after any window moves, so snow keeps up with a drag.
final class WindowTracker {
    var onSnapshot: ((WindowSnapshot) -> Void)?

    private let queue = DispatchQueue(label: "CozyApp.WindowTracker", qos: .userInteractive)
    private let ownPID = ProcessInfo.processInfo.processIdentifier
    private var running = false
    private var generation = 0
    private var lastFrames: [CGWindowID: CGRect] = [:]
    private var fastUntil: CFTimeInterval = 0

    static let idleInterval: Double = 1.0 / 10
    static let activeInterval: Double = 1.0 / 60
    static let activeHold: Double = 0.6
    static let minimumSize = CGSize(width: 80, height: 40)

    func start() {
        queue.async { [self] in
            guard !running else { return }
            running = true
            generation += 1
            poll(generation: generation)
        }
    }

    func stop() {
        queue.async { [self] in
            running = false
            generation += 1
            lastFrames = [:]
        }
    }

    private func poll(generation token: Int) {
        guard running, token == generation else { return }
        let snapshot = read()
        let now = snapshot.timestamp

        var moved = false
        var frames: [CGWindowID: CGRect] = [:]
        for window in snapshot.windows {
            frames[window.id] = window.frame
            if let old = lastFrames[window.id], old != window.frame { moved = true }
        }
        lastFrames = frames
        if moved { fastUntil = now + WindowTracker.activeHold }

        DispatchQueue.main.async { [weak self] in self?.onSnapshot?(snapshot) }

        let interval = now < fastUntil ? WindowTracker.activeInterval : WindowTracker.idleInterval
        queue.asyncAfter(deadline: .now() + interval) { [weak self] in self?.poll(generation: token) }
    }

    private func read() -> WindowSnapshot {
        let now = CACurrentMediaTime()
        let options: CGWindowListOption = [.optionOnScreenOnly, .excludeDesktopElements]
        guard let list = CGWindowListCopyWindowInfo(options, kCGNullWindowID) as? [[String: Any]] else {
            return WindowSnapshot(windows: [], dockWindows: [], timestamp: now)
        }
        // CG window bounds are top-left based on the main display; flip to Cocoa coordinates.
        let mainHeight = CGDisplayBounds(CGMainDisplayID()).height
        let dockLevel = Int(CGWindowLevelForKey(.dockWindow))

        var windows: [TrackedWindow] = []
        var dock: [CGRect] = []
        for info in list {
            guard let id = info[kCGWindowNumber as String] as? CGWindowID,
                  let pid = info[kCGWindowOwnerPID as String] as? pid_t,
                  let layer = info[kCGWindowLayer as String] as? Int,
                  let boundsDict = info[kCGWindowBounds as String] as? NSDictionary,
                  let bounds = CGRect(dictionaryRepresentation: boundsDict as CFDictionary)
            else { continue }
            let frame = CGRect(x: bounds.minX, y: mainHeight - bounds.maxY, width: bounds.width, height: bounds.height)
            let owner = info[kCGWindowOwnerName as String] as? String

            if owner == "Dock" && layer == dockLevel {
                dock.append(frame)
                continue
            }
            guard pid != ownPID, layer >= 0, layer < dockLevel else { continue }
            if let alpha = info[kCGWindowAlpha as String] as? Double, alpha <= 0.01 { continue }
            guard bounds.width >= WindowTracker.minimumSize.width,
                  bounds.height >= WindowTracker.minimumSize.height else { continue }
            windows.append(TrackedWindow(id: id, pid: pid, layer: layer, frame: frame))
        }
        return WindowSnapshot(windows: windows, dockWindows: dock, timestamp: now)
    }
}
