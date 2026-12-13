import AppKit
import CozyKit
import QuartzCore

/// One pile ready to draw, in global Cocoa coordinates.
struct PileDrawable {
    var originX: Double
    var baselineY: Double
    var cellWidth: Double
    var heights: [Float]
    var segments: [Range<Int>]
    /// The edge's velocity (points per second) when `timestamp` was measured. The renderer moves
    /// the pile along it between snapshots, so snow keeps up with a dragged window.
    var velocity: SIMD2<Float> = .zero
    var timestamp: CFTimeInterval = 0

    var maxX: Double { originX + Double(heights.count) * cellWidth }
}

/// All settled snow: one pile per window top edge, one along the bottom of each screen, one on the
/// Dock. Runs on the main thread. Renderers read `drawables` and redraw when `version` changes.
final class SettledSnow {
    private enum Key: Hashable {
        case window(CGWindowID)
        case ground(Int)
        case dock
    }

    private struct Host {
        var key: Key
        var minX: Double
        var edgeY: Double
        var width: Double
        var occluders: [CGRect]
        var velocity: SIMD2<Float> = .zero
    }

    private struct Kind {
        var maxHeight: Float
        var cornerRadius: Float
        /// Multiplier on the base accumulation rate.
        var rateScale: Float
    }

    private static let windowKind = Kind(maxHeight: 5, cornerRadius: 12, rateScale: 1)
    private static let groundKind = Kind(maxHeight: 9, cornerRadius: 0, rateScale: 1.3)
    private static let dockKind = Kind(maxHeight: 6, cornerRadius: 14, rateScale: 1)

    /// Mean height gained per second on an empty pile at full intensity, in points.
    static let baseRate: Float = 0.45
    /// Snow lands faster for the first seconds after launch, so windows are white almost at once.
    static let launchBoost: Float = 3
    static let launchBoostDuration: CFTimeInterval = 15
    /// Piles of windows that vanish (minimised, other Space) are kept this long in case they return.
    static let forgetAfter: CFTimeInterval = 600
    static let tickInterval: TimeInterval = 0.1
    /// A window moved faster than this (points per second) loses its snow. Step 3 makes it tumble.
    static let knockOffSpeed: Double = 1400

    // Inputs
    var intensity: Double = 0.6
    var snowing = true {
        didSet { updateTimer() }
    }
    var pileOnWindows = true {
        didSet {
            guard pileOnWindows != oldValue else { return }
            if !pileOnWindows { windowPiles.removeAll() }
            rebuild()
        }
    }
    var behindWindows = false {
        didSet { if behindWindows != oldValue { rebuild() } }
    }

    // Output
    private(set) var drawables: [PileDrawable] = []
    private(set) var version = 0

    private var snapshot = WindowSnapshot.empty
    private var screens: [CGRect] = []
    private var dockEdge: DockGeometry.Edge?
    private var windowPiles: [CGWindowID: (pile: SnowPile, frame: CGRect, lastSeen: CFTimeInterval)] = [:]
    private var groundPiles: [Int: SnowPile] = [:]
    private var dockPile: SnowPile?
    private var hosts: [Host] = []
    private var visible: [Key: [Range<Int>]] = [:]
    private var timer: Timer?
    private let startTime = CACurrentMediaTime()

    func start() {
        updateScreens()
        updateTimer()
    }

    func stop() {
        timer?.invalidate()
        timer = nil
    }

    func updateScreens() {
        let frames = NSScreen.screens.map(\.frame)
        if frames != screens {
            screens = frames
            groundPiles.removeAll()
        }
        dockEdge = DockGeometry.topEdge(screens: NSScreen.screens, dockWindows: snapshot.dockWindows)
        rebuild()
    }

    func update(snapshot: WindowSnapshot) {
        self.snapshot = snapshot
        let dock = DockGeometry.topEdge(screens: NSScreen.screens, dockWindows: snapshot.dockWindows)
        if dock?.width != dockEdge?.width || dock?.minX != dockEdge?.minX { dockPile = nil }
        dockEdge = dock
        rebuild()
    }

    private func updateTimer() {
        if snowing, timer == nil {
            let timer = Timer(timeInterval: SettledSnow.tickInterval, repeats: true) { [weak self] _ in self?.tick() }
            timer.tolerance = 0.02
            RunLoop.main.add(timer, forMode: .common)
            self.timer = timer
        } else if !snowing {
            timer?.invalidate()
            timer = nil
        }
    }

    private func tick() {
        let now = CACurrentMediaTime()
        let boost = now - startTime < SettledSnow.launchBoostDuration ? SettledSnow.launchBoost : 1
        let rate = SettledSnow.baseRate * Float(intensity) * boost
        let dt = Float(SettledSnow.tickInterval)

        for host in hosts {
            guard let segments = visible[host.key], !segments.isEmpty else { continue }
            switch host.key {
            case .window(let id):
                windowPiles[id]?.pile.accumulate(dt: dt, rate: rate * SettledSnow.windowKind.rateScale, visible: segments)
            case .ground(let index):
                groundPiles[index]?.accumulate(dt: dt, rate: rate * SettledSnow.groundKind.rateScale, visible: segments)
            case .dock:
                dockPile?.accumulate(dt: dt, rate: rate * SettledSnow.dockKind.rateScale, visible: segments)
            }
        }
        windowPiles = windowPiles.filter { now - $0.value.lastSeen < SettledSnow.forgetAfter }
        publish()
    }

    /// Recompute hosts, attach or resize piles, and work out what is visible.
    private func rebuild() {
        let now = CACurrentMediaTime()
        var hosts: [Host] = []
        let windows = snapshot.windows

        // Window tops. Behind-windows mode draws under every window, so their tops cannot hold snow.
        if pileOnWindows && !behindWindows {
            for (index, window) in windows.enumerated() where window.layer == 0 {
                let frame = window.frame
                // A full-screen window's top is the screen's top edge: no room above it for snow.
                guard !touchesScreenTop(frame) else { continue }
                if var entry = windowPiles[window.id] {
                    if entry.frame.width != frame.width {
                        let anchor: SnowPile.ResizeAnchor =
                            entry.frame.minX == frame.minX ? .leading : (entry.frame.maxX == frame.maxX ? .trailing : .stretch)
                        entry.pile.resize(toWidth: Double(frame.width), anchor: anchor)
                    }
                    let speed = (window.velocity.dx * window.velocity.dx + window.velocity.dy * window.velocity.dy).squareRoot()
                    if Double(speed) > SettledSnow.knockOffSpeed { entry.pile.clear() }
                    entry.frame = frame
                    entry.lastSeen = now
                    windowPiles[window.id] = entry
                } else {
                    let kind = SettledSnow.windowKind
                    let pile = SnowPile(width: Double(frame.width), maxHeight: kind.maxHeight,
                                        cornerRadius: kind.cornerRadius, seed: UInt64(window.id) &* 0x9E37_79B9)
                    windowPiles[window.id] = (pile, frame, now)
                }
                hosts.append(Host(key: .window(window.id), minX: Double(frame.minX), edgeY: Double(frame.maxY),
                                  width: Double(frame.width), occluders: windows[..<index].map(\.frame),
                                  velocity: SIMD2(Float(window.velocity.dx), Float(window.velocity.dy))))
            }
        }

        // The Dock's top edge, when its width is known.
        if let dock = dockEdge {
            if dockPile == nil {
                let kind = SettledSnow.dockKind
                dockPile = SnowPile(width: Double(dock.width), maxHeight: kind.maxHeight,
                                    cornerRadius: kind.cornerRadius, seed: 0xD0C)
            }
            hosts.append(Host(key: .dock, minX: Double(dock.minX), edgeY: Double(dock.y),
                              width: Double(dock.width), occluders: []))
        }

        // The bottom of each screen. It sits in front of windows, so full-screen and maximised apps
        // get settled snow too; only the Dock (when its width is known) keeps it clear.
        for (index, screen) in screens.enumerated() {
            if groundPiles[index] == nil {
                let kind = SettledSnow.groundKind
                groundPiles[index] = SnowPile(width: Double(screen.width), maxHeight: kind.maxHeight,
                                              cornerRadius: kind.cornerRadius, seed: UInt64(index) + 0x6A0)
            }
            var occluders: [CGRect] = []
            if !behindWindows, let dock = dockEdge {
                occluders.append(CGRect(x: dock.minX, y: screen.minY, width: dock.width, height: dock.y - screen.minY))
            }
            hosts.append(Host(key: .ground(index), minX: Double(screen.minX), edgeY: Double(screen.minY),
                              width: Double(screen.width), occluders: occluders))
        }

        var visible: [Key: [Range<Int>]] = [:]
        for host in hosts {
            guard let pile = pile(for: host.key) else { continue }
            visible[host.key] = EdgeVisibility.visibleCells(
                edgeMinX: host.minX, edgeY: host.edgeY, cellCount: pile.heights.count,
                cellWidth: Double(pile.cellWidth), bandHeight: Double(pile.maxHeight), occluders: host.occluders)
        }
        self.hosts = hosts
        self.visible = visible
        publish()
    }

    private func touchesScreenTop(_ frame: CGRect) -> Bool {
        screens.contains { screen in
            frame.midX >= screen.minX && frame.midX <= screen.maxX && frame.maxY >= screen.maxY - 1
        }
    }

    private func pile(for key: Key) -> SnowPile? {
        switch key {
        case .window(let id): return windowPiles[id]?.pile
        case .ground(let index): return groundPiles[index]
        case .dock: return dockPile
        }
    }

    private func publish() {
        drawables = hosts.compactMap { host in
            guard let pile = pile(for: host.key), let segments = visible[host.key], !segments.isEmpty else { return nil }
            return PileDrawable(originX: host.minX, baselineY: host.edgeY, cellWidth: Double(pile.cellWidth),
                                heights: pile.heights, segments: segments,
                                velocity: host.velocity, timestamp: snapshot.timestamp)
        }
        version &+= 1
    }
}
