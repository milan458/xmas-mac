import AppKit
import CoreGraphics
import CozyKit

/// An on-screen window, as read from the window list (no permission needed for bounds).
struct TrackedWindow: Equatable {
    let id: CGWindowID
    let pid: pid_t
    let layer: Int
    /// Global Cocoa coordinates (origin at the bottom-left of the main display, y up).
    let frame: CGRect
    /// Points per second, from the last two polls. Zero for a window seen for the first time.
    var velocity: CGVector = .zero
}

struct WindowSnapshot {
    /// Front to back. Normal windows (layer 0) and floating ones above them (layers 1...19);
    /// excludes the Dock, menu bar, desktop and this app.
    var windows: [TrackedWindow]
    /// Frames of windows owned by the Dock at the Dock's level (see `DockGeometry`).
    var dockWindows: [CGRect]
    var timestamp: CFTimeInterval
    /// Windows minimised into the Dock, each with its own tile there (see `MinimisedWindows`).
    var minimisedCount = 0
    /// Windows that left the screen because they were closed (or their app quit), not minimised,
    /// hidden or moved to another Space: they no longer exist at all. Their snow falls.
    var closed: [CGWindowID] = []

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
    private var lastPoll: CFTimeInterval = 0
    private var fastUntil: CFTimeInterval = 0
    private var waitingIdle = false
    private var mouseMonitor: Any?
    /// The same for SkyDrift's own windows, which a global monitor doesn't see.
    private var localMouseMonitor: Any?
    private var workspaceObservers: [NSObjectProtocol] = []
    private var screenObserver: NSObjectProtocol?
    private var minimised = MinimisedWindows()
    private var minimisedPrunedAt: CFTimeInterval = 0
    /// Windows that left the screen recently, with when: each is checked against every window that
    /// exists for a moment, in case it is only closing (still fading out) when it goes.
    private var leftScreen: [CGWindowID: CFTimeInterval] = [:]
    private var leftScreenCheckedAt: CFTimeInterval = 0
    static let closeCheckFor: CFTimeInterval = 1.5
    /// Screen frames for the tracker's queue, set from the main thread.
    private var screenFrames: [CGRect] = []
    /// The latest count, for Copy Diagnostics (main thread).
    static var latestMinimisedCount = 0
    static var latestMinimisedEvents: [String] = []
    static var latestMinimisedIDs: [UInt32] = []
    private static let minimisedKey = "MinimisedWindowMarks.3"

    static let idleInterval: Double = 1.0 / 10
    static let activeInterval: Double = 1.0 / 60
    static let activeHold: Double = 0.6
    static let minimumSize = CGSize(width: 80, height: 40)

    func start() {
        let screens = NSScreen.screens.map(\.frame)
        queue.async { [self] in
            guard !running else { return }
            running = true
            generation += 1
            screenFrames = screens
            restoreMinimised(screens: screens)
            poll(generation: generation)
        }
        if screenObserver == nil {
            screenObserver = NotificationCenter.default.addObserver(
                forName: NSApplication.didChangeScreenParametersNotification, object: nil, queue: .main
            ) { [weak self] _ in
                let frames = NSScreen.screens.map(\.frame)
                self?.queue.async { self?.screenFrames = frames }
            }
        }
        // Windows leave the screen when the desktop changes or their app hides; neither is minimising.
        if workspaceObservers.isEmpty {
            let center = NSWorkspace.shared.notificationCenter
            workspaceObservers.append(center.addObserver(forName: NSWorkspace.activeSpaceDidChangeNotification,
                                                         object: nil, queue: nil) { [weak self] _ in
                guard let self else { return }
                let now = CACurrentMediaTime()
                self.queue.async { self.minimised.spaceChanged(now: now) }
            })
            workspaceObservers.append(center.addObserver(forName: NSWorkspace.didHideApplicationNotification,
                                                         object: nil, queue: nil) { [weak self] note in
                guard let self,
                      let app = note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication else { return }
                let now = CACurrentMediaTime()
                let pid = app.processIdentifier
                self.queue.async { self.minimised.appHidden(pid: pid, now: now) }
            })
        }
        // A mouse press or drag usually means a window is about to move: poll fast straight away
        // instead of waiting up to a tenth of a second to notice. Mouse monitoring needs no permission.
        if mouseMonitor == nil {
            mouseMonitor = NSEvent.addGlobalMonitorForEvents(matching: [.leftMouseDown, .leftMouseDragged]) { [weak self] _ in
                self?.boost()
            }
            localMouseMonitor = NSEvent.addLocalMonitorForEvents(matching: [.leftMouseDown, .leftMouseDragged]) { [weak self] event in
                self?.boost()
                return event
            }
        }
    }

    func stop() {
        if let mouseMonitor { NSEvent.removeMonitor(mouseMonitor) }
        mouseMonitor = nil
        if let localMouseMonitor { NSEvent.removeMonitor(localMouseMonitor) }
        localMouseMonitor = nil
        workspaceObservers.forEach { NSWorkspace.shared.notificationCenter.removeObserver($0) }
        workspaceObservers = []
        if let screenObserver { NotificationCenter.default.removeObserver(screenObserver) }
        screenObserver = nil
        queue.async { [self] in
            running = false
            generation += 1
            lastFrames = [:]
            leftScreen = [:]
        }
    }

    private func boost() {
        queue.async { [self] in
            guard running else { return }
            fastUntil = CACurrentMediaTime() + WindowTracker.activeHold
            if waitingIdle {
                // Cancel the slow poll that is pending and poll now.
                generation += 1
                poll(generation: generation)
            }
        }
    }

    private func poll(generation token: Int) {
        guard running, token == generation else { return }
        var snapshot = read()
        let now = snapshot.timestamp
        let elapsed = now - lastPoll
        lastPoll = now

        var moved = false
        var frames: [CGWindowID: CGRect] = [:]
        for i in snapshot.windows.indices {
            let window = snapshot.windows[i]
            frames[window.id] = window.frame
            guard let old = lastFrames[window.id], old != window.frame else { continue }
            moved = true
            if elapsed > 0.001 && elapsed < 0.25 {
                snapshot.windows[i].velocity = CGVector(dx: (window.frame.minX - old.minX) / elapsed,
                                                        dy: (window.frame.maxY - old.maxY) / elapsed)
            }
        }
        for id in lastFrames.keys where frames[id] == nil { leftScreen[id] = now }
        lastFrames = frames
        if moved { fastUntil = now + WindowTracker.activeHold }
        snapshot.closed = closedWindows(onScreen: frames, now: now)
        snapshot.minimisedCount = countMinimised(snapshot.windows, now: now)
        let count = snapshot.minimisedCount
        let events = minimised.events
        let ids = minimised.marked.keys.sorted()

        DispatchQueue.main.async { [weak self] in
            WindowTracker.latestMinimisedCount = count
            WindowTracker.latestMinimisedEvents = events
            WindowTracker.latestMinimisedIDs = ids
            self?.onSnapshot?(snapshot)
        }

        let fast = now < fastUntil
        waitingIdle = !fast
        let interval = fast ? WindowTracker.activeInterval : WindowTracker.idleInterval
        queue.asyncAfter(deadline: .now() + interval) { [weak self] in self?.poll(generation: token) }
    }

    // MARK: Closed windows

    /// The windows that left the screen lately and no longer exist anywhere (closed, or their app
    /// quit). A minimised, hidden or other-Space window still exists, and keeps its snow.
    private func closedWindows(onScreen: [CGWindowID: CGRect], now: CFTimeInterval) -> [CGWindowID] {
        guard !leftScreen.isEmpty else { return [] }
        leftScreen = leftScreen.filter { onScreen[$0.key] == nil && now - $0.value < WindowTracker.closeCheckFor }
        guard !leftScreen.isEmpty, now - leftScreenCheckedAt >= 0.09 else { return [] }
        leftScreenCheckedAt = now
        let existing = WindowTracker.existingWindowIDs()
        let closed = leftScreen.keys.filter { !existing.contains($0) }
        for id in closed { leftScreen[id] = nil }
        return closed
    }

    /// Every window that exists, on screen or not, at any layer.
    private static func existingWindowIDs() -> Set<CGWindowID> {
        let list = CGWindowListCopyWindowInfo([.optionAll, .excludeDesktopElements], kCGNullWindowID) as? [[String: Any]] ?? []
        return Set(list.compactMap { $0[kCGWindowNumber as String] as? CGWindowID })
    }

    // MARK: Minimised windows

    private func countMinimised(_ windows: [TrackedWindow], now: CFTimeInterval) -> Int {
        // SkyDrift's own windows are left out: a closed main window stays in the window list, and
        // would look minimised. Its own minimised window is counted directly (ownMinimised).
        let normal = windows.filter { $0.layer == 0 && $0.pid != ownPID }
            .map { MinimisedWindows.Window(id: $0.id, pid: $0.pid, frame: $0.frame) }
        var all: Set<UInt32>?
        func existing() -> Set<UInt32> {
            if let all { return all }
            let ids = Set(WindowTracker.allWindows().keys)
            all = ids
            return ids
        }
        var changed = minimised.observe(onScreen: normal, now: now, screens: screenFrames,
                                        exists: { existing().contains($0) },
                                        hidden: { NSRunningApplication(processIdentifier: $0)?.isHidden ?? false })
        // Every couple of seconds, forget windows that were closed or whose app quit.
        if minimised.count > 0, now - minimisedPrunedAt > 2 {
            minimisedPrunedAt = now
            if minimised.prune(existing: existing()) { changed = true }
        }
        if changed { saveMinimised() }
        return minimised.count + WindowTracker.ownMinimised
    }

    /// SkyDrift's own minimised windows (the main window, 0 or 1), set on the main thread by MainWindow.
    static var ownMinimised = 0

    /// Every normal window that exists, on screen or not, with its app's process.
    private static func allWindows() -> [UInt32: Int32] {
        let list = CGWindowListCopyWindowInfo([.optionAll, .excludeDesktopElements], kCGNullWindowID) as? [[String: Any]] ?? []
        var windows: [UInt32: Int32] = [:]
        for info in list where (info[kCGWindowLayer as String] as? Int) == 0 {
            guard let id = info[kCGWindowNumber as String] as? CGWindowID,
                  let pid = info[kCGWindowOwnerPID as String] as? pid_t else { continue }
            windows[id] = pid
        }
        return windows
    }

    private func saveMinimised() {
        let marks = Dictionary(uniqueKeysWithValues: minimised.marked.map { (String($0.key), $0.value) })
        if let data = try? JSONEncoder().encode(marks) {
            UserDefaults.standard.set(data, forKey: WindowTracker.minimisedKey)
        }
    }

    /// Windows that were minimised when SkyDrift last ran (an update restarts it) and still are. The
    /// first time, with nothing saved, a careful first count of the windows already minimised.
    private func restoreMinimised(screens: [CGRect]) {
        guard minimised.count == 0 else { return }
        let onScreen = Set((CGWindowListCopyWindowInfo([.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID)
            as? [[String: Any]] ?? []).compactMap { $0[kCGWindowNumber as String] as? CGWindowID })
        if let data = UserDefaults.standard.data(forKey: WindowTracker.minimisedKey),
           let saved = try? JSONDecoder().decode([String: MinimisedWindows.Mark].self, from: data) {
            let marks = Dictionary(uniqueKeysWithValues: saved.compactMap { key, mark in UInt32(key).map { ($0, mark) } })
            minimised.restore(marks, offScreen: WindowTracker.allWindows().filter { !onScreen.contains($0.key) })
            return
        }
        // Off-screen normal windows of apps that show in the Dock, big enough to be real windows.
        let list = CGWindowListCopyWindowInfo([.optionAll, .excludeDesktopElements], kCGNullWindowID) as? [[String: Any]] ?? []
        let mainHeight = CGDisplayBounds(CGMainDisplayID()).height
        var offScreen: [MinimisedWindows.OffScreen] = []
        for info in list where (info[kCGWindowLayer as String] as? Int) == 0 {
            guard let id = info[kCGWindowNumber as String] as? CGWindowID, !onScreen.contains(id),
                  let pid = info[kCGWindowOwnerPID as String] as? pid_t, pid != ownPID,
                  let dict = info[kCGWindowBounds as String] as? NSDictionary,
                  let b = CGRect(dictionaryRepresentation: dict as CFDictionary),
                  b.width >= WindowTracker.minimumSize.width, b.height >= WindowTracker.minimumSize.height,
                  NSRunningApplication(processIdentifier: pid)?.activationPolicy == .regular else { continue }
            offScreen.append(.init(id: id, pid: pid,
                                   frame: CGRect(x: b.minX, y: mainHeight - b.maxY, width: b.width, height: b.height)))
        }
        let oneDesktop = DockSettings.spaces()?.allSatisfy { $0.desktops == 1 } ?? false
        minimised.seed(offScreen, screens: screens, oneDesktop: oneDesktop, now: CACurrentMediaTime(),
                       appHidden: { NSRunningApplication(processIdentifier: $0)?.isHidden ?? false })
        saveMinimised()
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
            // SkyDrift's own normal windows (the main window, Settings) carry snow like any other; its
            // overlays sit above the Dock's level or below layer 0, so they never count.
            guard layer >= 0, layer < dockLevel, pid != ownPID || layer == 0 else { continue }
            if let alpha = info[kCGWindowAlpha as String] as? Double, alpha <= 0.01 { continue }
            guard bounds.width >= WindowTracker.minimumSize.width,
                  bounds.height >= WindowTracker.minimumSize.height else { continue }
            windows.append(TrackedWindow(id: id, pid: pid, layer: layer, frame: frame))
        }
        return WindowSnapshot(windows: windows, dockWindows: dock, timestamp: now)
    }
}
