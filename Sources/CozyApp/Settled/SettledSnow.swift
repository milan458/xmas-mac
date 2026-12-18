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
/// Dock, plus clumps falling between them. Runs on the main thread. Renderers read `drawables`
/// (redrawn when `version` changes) and `chunks` (every frame), and drive the clumps with `step(now:)`.
final class SettledSnow {
    private enum Key: Hashable {
        case window(CGWindowID)
        case ground(Int)
        case dock

        /// Stable id for landing surfaces.
        var surfaceID: Int {
            switch self {
            case .window(let id): return Int(id)
            case .ground(let index): return -1 - index
            case .dock: return SettledSnow.dockSurfaceID
            }
        }
    }

    /// The Dock's landing surface id. Window tops use their window id; the bottoms of the screens
    /// use -1 - screen index.
    static let dockSurfaceID = -1000

    /// Whether a landing surface is the bottom of a screen.
    static func isGround(surface id: Int) -> Bool {
        id < 0 && id > dockSurfaceID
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

    private struct WindowEntry {
        var pile: SnowPile
        var frame: CGRect
        var lastSeen: CFTimeInterval
        /// The cells in view when the window was last on screen (its snow falls from these if it closes).
        var shown: [Range<Int>] = []
        /// For shake detection: last direction of fast movement on each axis, and recent reversals.
        var lastSign = SIMD2<Int>(0, 0)
        var reversals: [CFTimeInterval] = []
    }

    private static let windowKind = Kind(maxHeight: 5, cornerRadius: 12, rateScale: 1)
    /// The bottom of the screen keeps filling into a real drift for the plough to clear.
    private static let groundKind = Kind(maxHeight: 80, cornerRadius: 0, rateScale: 1.3)
    private static let dockKind = Kind(maxHeight: 6, cornerRadius: 14, rateScale: 1)

    /// Mean height gained per second on an empty pile at full intensity, in points.
    static let baseRate: Float = 0.45
    /// Snow lands faster for the first seconds after launch, so windows are white almost at once.
    static let launchBoost: Float = 3
    static let launchBoostDuration: CFTimeInterval = 15
    /// Piles of windows that vanish (minimised, other Space) are kept this long in case they return.
    static let forgetAfter: CFTimeInterval = 600
    static let tickInterval: TimeInterval = 0.1

    // Shaking and dragging (points per second).
    /// Faster than this, all of a window's snow comes off at once.
    static let knockOffSpeed: Double = 1400
    /// Faster than this, a few crumbs come off; slower drags carry the snow.
    static let crumbleSpeed: Double = 450
    /// A direction change only counts towards a shake above this speed.
    static let shakeSpeed: Double = 250
    /// This many direction changes within `shakeWindow` seconds is a shake.
    static let shakeReversals = 2
    static let shakeWindow: CFTimeInterval = 0.9

    // Inputs
    var intensity: Double = 0.6
    /// "Keep the front window clear": no snow settles on the frontmost window (docs/CHANGE_PLAN.md, 2.7).
    var keepFrontWindowClear = false
    /// Windows shaken hard enough to knock their snow off since the toys last looked, with the
    /// window's velocity: snowballs resting on them come off too (ToySystem).
    private var pendingShakes: [(surface: Int, velocity: SIMD2<Double>)] = []
    /// Extra settling while nobody is at the Mac (PlaySystem's away mode).
    var rateBoost: Float = 1
    /// "Drift until Christmas": how deep the ground drift may get today, as a share of its full depth.
    var groundCeiling: Float = 1 {
        didSet {
            guard groundCeiling != oldValue else { return }
            for key in Array(groundPiles.keys) { groundPiles[key]?.setCeiling(scale: groundCeiling) }
        }
    }
    /// The drift's full depth, points (the marker sits at `groundCeiling` of it).
    static var groundFullDepth: Float { groundKind.maxHeight }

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
    /// Rain melts the piles instead of adding to them; no precipitation leaves them alone.
    var precipitation: Precipitation = .snow

    var behindWindows = false {
        didSet { if behindWindows != oldValue { rebuild() } }
    }

    // Output
    private(set) var drawables: [PileDrawable] = []
    private(set) var version = 0
    var chunks: [SnowChunk] { chunkSystem.chunks }

    private var snapshot = WindowSnapshot.empty
    private var screens: [CGRect] = []
    private var dockEdge: DockGeometry.Edge?
    /// The top of the Dock when it is at the bottom of a screen and showing (the campfire sits there).
    var dockTop: DockGeometry.Edge? { dockEdge }
    private var dockSettings: DockSettings.Reading?
    private var dockSettingsReadAt: CFTimeInterval = 0
    private static let dockSettingsInterval: CFTimeInterval = 2
    private var windowPiles: [CGWindowID: WindowEntry] = [:]
    private var groundPiles: [Int: SnowPile] = [:]
    private var dockPile: SnowPile?
    private var hosts: [Host] = []
    private var visible: [Key: [Range<Int>]] = [:]
    private var surfaces: [LandingSurface] = []
    private var surfaceKeys: [Int: Key] = [:]
    private var surfaceVelocities: [Int: SIMD2<Float>] = [:]
    private var chunkSystem = ChunkSystem()
    private var lastChunkStep: CFTimeInterval = 0
    private var rng = SplitMix64(seed: UInt64.random(in: 0...UInt64.max))
    private var timer: Timer?
    private var needsPublish = false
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
        updateDock(force: true)
        rebuild()
    }

    func update(snapshot: WindowSnapshot) {
        self.snapshot = snapshot
        if !snapshot.closed.isEmpty { dropClosed(snapshot.closed) }
        updateDock(force: false)
        rebuild()
    }

    /// Finds the Dock's top edge again. Its settings and the open apps are read at most every few
    /// seconds; minimised windows are counted on every look. When the Dock grows or shrinks (an app
    /// opens or quits, a window is minimised), its snow stretches to fit.
    private func updateDock(force: Bool) {
        let now = CACurrentMediaTime()
        if force || dockSettings == nil || now - dockSettingsReadAt > SettledSnow.dockSettingsInterval {
            dockSettings = DockSettings.read()
            dockSettingsReadAt = now
        }
        var settings = dockSettings
        if !(settings?.minimiseIntoApp ?? true) { settings?.contents.minimised = snapshot.minimisedCount }
        let dock = DockGeometry.topEdge(screens: NSScreen.screens, dockWindows: snapshot.dockWindows, settings: settings)
        if let dock, dockEdge != nil, var pile = dockPile {
            if dock.width != dockEdge?.width {
                pile.resize(toWidth: Double(dock.width), anchor: .stretch)
                dockPile = pile
            }
        } else {
            dockPile = nil
        }
        dockEdge = dock
    }

    /// Advances falling clumps to `now`. Every screen's renderer calls this each frame; only the
    /// first call per frame does anything.
    func step(now: CFTimeInterval) {
        let dt = now - lastChunkStep
        guard dt > 0.004 else { return }
        lastChunkStep = now
        guard !chunkSystem.isEmpty else { return }

        let floorY = (screens.map(\.minY).min() ?? 0) - 40
        let landings = chunkSystem.step(dt: min(dt, 1.0 / 30), surfaces: surfaces, surfaceTop: { [self] id, cell in
            guard let key = surfaceKeys[id], let pile = pile(for: key), pile.hasRoom(at: cell) else { return nil }
            return pile.heights[cell]
        }, floorY: Double(floorY))
        guard !landings.isEmpty else { return }
        for landing in landings where landing.volume > 0 {
            guard let key = surfaceKeys[landing.surface] else { continue }
            modifyPile(key) { $0.deposit(at: landing.cell, volume: landing.volume) }
        }
        publish()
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
        let rate = SettledSnow.baseRate * Float(intensity) * boost * rateBoost
        let dt = Float(SettledSnow.tickInterval)
        switch precipitation {
        case .snow: break
        case .rain:
            // About a point every two seconds in steady rain: a full ground drift melts in a few minutes.
            meltAll(0.5 * Float(max(intensity, 0.3)) * dt)
            publish()
            return
        case .none:
            return
        }

        for host in hosts {
            guard var segments = visible[host.key], let pile = pile(for: host.key) else { continue }
            // The drift keeps filling behind the Dock, so it is the same depth there when the Dock
            // shrinks (an app quits, a window comes back) and nothing moves.
            if case .ground = host.key { segments = [0..<pile.heights.count] }
            guard !segments.isEmpty else { continue }
            let scale: Float
            switch host.key {
            case .window: scale = SettledSnow.windowKind.rateScale
            case .ground: scale = SettledSnow.groundKind.rateScale
            case .dock: scale = SettledSnow.dockKind.rateScale
            }
            modifyPile(host.key) { $0.accumulate(dt: dt, rate: rate * scale, visible: segments) }
        }
        windowPiles = windowPiles.filter { now - $0.value.lastSeen < SettledSnow.forgetAfter }
        publish()
    }

    /// Recompute hosts, attach or resize piles, shake windows, and work out what is visible.
    private func rebuild() {
        let now = CACurrentMediaTime()
        var hosts: [Host] = []
        var shaken: [(id: CGWindowID, fraction: Float)] = []
        let windows = snapshot.windows
        // Only a window the user is dragging can be shaken. Windows also move when Spaces slide,
        // Mission Control or Stage Manager animate, or a window is tiled from the keyboard; none of
        // those hold the mouse button, and none of them should throw the snow off.
        let dragging = NSEvent.pressedMouseButtons & 1 != 0

        // Window tops. Behind-windows mode draws under every window, so their tops cannot hold snow.
        if pileOnWindows && !behindWindows {
            let front = keepFrontWindowClear ? windows.first(where: { $0.layer == 0 })?.id : nil
            for (index, window) in windows.enumerated() where window.layer == 0 && window.id != front {
                let frame = window.frame
                // A full-screen window's top is the screen's top edge: no room above it for snow.
                guard !touchesScreenTop(frame) else { continue }
                if var entry = windowPiles[window.id] {
                    if entry.frame.width != frame.width {
                        let anchor: SnowPile.ResizeAnchor =
                            entry.frame.minX == frame.minX ? .leading : (entry.frame.maxX == frame.maxX ? .trailing : .stretch)
                        entry.pile.resize(toWidth: Double(frame.width), anchor: anchor)
                    }
                    if let fraction = shakeFraction(&entry, velocity: window.velocity, dragging: dragging, now: now) {
                        shaken.append((window.id, fraction))
                    }
                    entry.frame = frame
                    entry.lastSeen = now
                    windowPiles[window.id] = entry
                } else {
                    let kind = SettledSnow.windowKind
                    let pile = SnowPile(width: Double(frame.width), maxHeight: kind.maxHeight,
                                        cornerRadius: kind.cornerRadius, seed: UInt64(window.id) &* 0x9E37_79B9)
                    windowPiles[window.id] = WindowEntry(pile: pile, frame: frame, lastSeen: now)
                }
                hosts.append(Host(key: .window(window.id), minX: Double(frame.minX), edgeY: Double(frame.maxY),
                                  width: Double(frame.width), occluders: windows[..<index].map(\.frame),
                                  velocity: SIMD2(Float(window.velocity.dx), Float(window.velocity.dy))))
            }
        }

        // The Dock's top edge, when its width is known.
        // A full-screen app on the Dock's screen hides the Dock (see `ScreenTakeover`): no snow on its
        // edge, and the drift closes up where it was. The Dock's snow is kept for when it shows again.
        let shownDock = dockEdge.flatMap { dock -> DockGeometry.Edge? in
            let centre = dock.minX + dock.width / 2
            guard let screen = screens.first(where: { $0.minX <= centre && centre < $0.maxX }) else { return dock }
            let dockWindows = snapshot.timestamp > 0 ? snapshot.dockWindows : nil
            return ScreenTakeover.hides(ScreenTakeover.dock, on: screen, screens: screens, windows: windows,
                                        dockWindows: dockWindows) ? nil : dock
        }
        if let dock = shownDock {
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
                var pile = SnowPile(width: Double(screen.width), maxHeight: kind.maxHeight,
                                    cornerRadius: kind.cornerRadius, seed: UInt64(index) + 0x6A0)
                pile.setCeiling(scale: groundCeiling)
                groundPiles[index] = pile
            }
            var occluders: [CGRect] = []
            if !behindWindows, let dock = shownDock {
                // The drift runs on behind the Dock: it is hidden only where the Dock is (a few points
                // more for an estimate), and meets its sides.
                let margin = dock.estimated ? CGFloat(DockLayout.groundMargin) : 0
                occluders.append(CGRect(x: dock.minX - margin, y: screen.minY, width: dock.width + 2 * margin,
                                        height: dock.y - screen.minY))
            }
            hosts.append(Host(key: .ground(index), minX: Double(screen.minX), edgeY: Double(screen.minY),
                              width: Double(screen.width), occluders: occluders))
        }

        var visible: [Key: [Range<Int>]] = [:]
        var surfaces: [LandingSurface] = []
        var surfaceKeys: [Int: Key] = [:]
        var surfaceVelocities: [Int: SIMD2<Float>] = [:]
        for host in hosts {
            guard let pile = pile(for: host.key) else { continue }
            let runs = EdgeVisibility.visibleCells(
                edgeMinX: host.minX, edgeY: host.edgeY, cellCount: pile.heights.count,
                cellWidth: Double(pile.cellWidth), bandHeight: Double(pile.maxHeight), occluders: host.occluders)
            visible[host.key] = runs
            let id = host.key.surfaceID
            surfaces.append(LandingSurface(id: id, minX: host.minX, y: host.edgeY, cellWidth: Double(pile.cellWidth),
                                           cellCount: pile.heights.count, visible: runs))
            surfaceKeys[id] = host.key
            if case .window(let windowID) = host.key { windowPiles[windowID]?.shown = runs }
            if host.velocity != .zero { surfaceVelocities[id] = host.velocity }
        }
        self.hosts = hosts
        self.visible = visible
        self.surfaces = surfaces
        self.surfaceKeys = surfaceKeys
        self.surfaceVelocities = surfaceVelocities

        for (id, fraction) in shaken {
            knockOff(window: id, fraction: fraction)
            if fraction >= 0.5, let host = hosts.first(where: { $0.key == .window(id) }) {
                pendingShakes.append((Key.window(id).surfaceID, SIMD2(Double(host.velocity.x), Double(host.velocity.y))))
            }
        }
        publish()
    }

    /// How much snow a window's latest movement knocks off: 1 for a shake or a very fast move,
    /// a small fraction for a brisk drag, nil for a slow drag (the snow rides along).
    private func shakeFraction(_ entry: inout WindowEntry, velocity: CGVector, dragging: Bool,
                               now: CFTimeInterval) -> Float? {
        guard dragging else {
            entry.reversals.removeAll()
            entry.lastSign = .zero
            return nil
        }
        let v = SIMD2(Double(velocity.dx), Double(velocity.dy))
        for axis in 0..<2 where abs(v[axis]) > SettledSnow.shakeSpeed {
            let sign = v[axis] > 0 ? 1 : -1
            if entry.lastSign[axis] != 0 && entry.lastSign[axis] != sign {
                entry.reversals.append(now)
            }
            entry.lastSign[axis] = sign
        }
        entry.reversals.removeAll { now - $0 > SettledSnow.shakeWindow }

        let speed = (v.x * v.x + v.y * v.y).squareRoot()
        if entry.reversals.count >= SettledSnow.shakeReversals || speed > SettledSnow.knockOffSpeed {
            entry.reversals.removeAll()
            return 1
        }
        if speed > SettledSnow.crumbleSpeed {
            return 0.012
        }
        return nil
    }

    /// Windows that were closed (or whose app quit): the snow that was in view on them falls,
    /// instead of vanishing with the window. A window last seen a while ago (closed on another
    /// Space, or while minimised) just loses its pile.
    private func dropClosed(_ ids: [CGWindowID]) {
        let now = CACurrentMediaTime()
        for id in ids {
            guard var entry = windowPiles.removeValue(forKey: id) else { continue }
            guard now - entry.lastSeen < 2, !entry.shown.isEmpty else { continue }
            let clumps = entry.pile.takeClumps(from: entry.shown, fraction: 1)
            guard !clumps.isEmpty else { continue }
            let frame = entry.frame
            let host = Host(key: .window(id), minX: Double(frame.minX), edgeY: Double(frame.maxY),
                            width: Double(frame.width), occluders: [])
            drop(clumps, from: host, cellWidth: Double(entry.pile.cellWidth), push: .zero, hop: 0...25,
                 source: Key.window(id).surfaceID)
        }
    }

    /// Turns some or all of a window's visible snow into falling clumps.
    private func knockOff(window id: CGWindowID, fraction: Float) {
        guard var entry = windowPiles[id], let host = hosts.first(where: { $0.key == .window(id) }),
              let segments = visible[.window(id)], !segments.isEmpty else { return }
        let clumps = entry.pile.takeClumps(from: segments, fraction: fraction)
        windowPiles[id] = entry
        guard !clumps.isEmpty else { return }

        // Snow breaks off and drops: a little of the window's sideways motion, a short hop, then
        // gravity takes it straight down onto whatever is below.
        let windowVelocity = SIMD2(Double(host.velocity.x), Double(host.velocity.y))
        drop(clumps, from: host, cellWidth: Double(entry.pile.cellWidth),
             push: SIMD2(min(max(windowVelocity.x * 0.12, -90), 90), 0), hop: 0...50,
             source: Key.window(id).surfaceID)
    }

    /// Turns clumps taken off a host's pile into falling snow. `push` is added to every clump's
    /// velocity, with a random upward `hop`. A clump never lands back on `source`. `under` is how
    /// much snow is left under a clump (it came off the top of the drift); none for a clump taken
    /// down to the edge.
    private func drop(_ clumps: [SnowPile.Clump], from host: Host, cellWidth: Double, push: SIMD2<Double>,
                      hop: ClosedRange<Double>, source: Int?, under: (SnowPile.Clump) -> Double = { _ in 0 }) {
        for clump in clumps {
            let x = host.minX + Double(clump.centre) * cellWidth
            let y = host.edgeY + under(clump) + Double(clump.meanHeight) / 2
            let radius = min(6, max(0.9, (clump.volume / .pi).squareRoot()))
            let velocity = push + SIMD2(Double.random(in: -35...35, using: &rng), Double.random(in: hop, using: &rng))
            chunkSystem.add(SnowChunk(position: SIMD2(x, y), velocity: velocity, radius: radius,
                                      seed: Float.random(in: 0..<1, using: &rng), volume: clump.volume,
                                      source: source))
            // A few loose crumbs with each clump read as powder breaking up.
            if Float.random(in: 0..<1, using: &rng) < 0.5 {
                let crumbVelocity = velocity + SIMD2(Double.random(in: -25...25, using: &rng),
                                                     Double.random(in: -10...30, using: &rng))
                chunkSystem.add(SnowChunk(position: SIMD2(x + Double.random(in: -3...3, using: &rng), y),
                                          velocity: crumbVelocity, radius: Float.random(in: 0.6...1.2, using: &rng),
                                          seed: Float.random(in: 0..<1, using: &rng), volume: 0,
                                          source: source))
            }
        }
        lastChunkStep = CACurrentMediaTime()
    }

    /// A snowball breaking apart (the plough reached it, it fell off a window, a snowman was knocked
    /// down): clumps and crumbs burst out of it, most of them forward and up. `snow` is how much snow
    /// the clumps carry between them (square points), settling where they land; with none given each
    /// big clump carries a little.
    func shatter(centre: SIMD2<Double>, radius: Double, push: SIMD2<Double>, snow: Double? = nil) {
        let count = min(46, 8 + Int(radius))
        let each = snow.map { Float($0 / (Double(count) * 0.6)) } ?? 6
        for _ in 0..<count {
            let angle = Double.random(in: 0..<(2 * .pi), using: &rng)
            let offset = SIMD2(cos(angle), sin(angle)) * radius * Double.random(in: 0.2...0.95, using: &rng)
            let speed = Double.random(in: 50...200, using: &rng)
            let velocity = push + SIMD2(cos(angle) * speed, abs(sin(angle)) * speed + 60)
            let big = Float.random(in: 0..<1, using: &rng) < 0.6
            chunkSystem.add(SnowChunk(position: centre + offset, velocity: velocity,
                                      radius: big ? Float.random(in: 2.5...5.5, using: &rng) : Float.random(in: 0.8...1.6, using: &rng),
                                      seed: Float.random(in: 0..<1, using: &rng), volume: big ? each : 0, source: nil))
        }
        lastChunkStep = CACurrentMediaTime()
    }

    // MARK: The pointer

    /// The pointer moving from `from` to `to` (global points) plays with the settled snow: where it
    /// passes through the snow on a window top or the Dock, that snow falls off onto whatever is
    /// below; a quick sweep through the drift at the bottom kicks some of it up ahead of it.
    func brush(from: SIMD2<Double>, to: SIMD2<Double>, velocity: SIMD2<Double>, kick: Bool) {
        guard from != to else { return }
        var changed = false
        for host in hosts {
            guard let segments = visible[host.key], !segments.isEmpty else { continue }
            switch host.key {
            case .window(let id):
                guard var entry = windowPiles[id] else { continue }
                let cells = PointerBrush.cells(from: from, to: to, edgeMinX: host.minX, edgeY: host.edgeY,
                                               cellWidth: Double(entry.pile.cellWidth), cellCount: entry.pile.heights.count,
                                               snowHeight: Double(entry.pile.maxHeight), visible: segments)
                guard !cells.isEmpty else { continue }
                let clumps = entry.pile.takeClumps(from: cells, fraction: 1)
                windowPiles[id] = entry
                changed = true
                drop(clumps, from: host, cellWidth: Double(entry.pile.cellWidth), push: nudge(velocity), hop: 0...40,
                     source: host.key.surfaceID)
            case .dock:
                guard var pile = dockPile else { continue }
                let cells = PointerBrush.cells(from: from, to: to, edgeMinX: host.minX, edgeY: host.edgeY,
                                               cellWidth: Double(pile.cellWidth), cellCount: pile.heights.count,
                                               snowHeight: Double(pile.maxHeight), visible: segments)
                guard !cells.isEmpty else { continue }
                let clumps = pile.takeClumps(from: cells, fraction: 1)
                dockPile = pile
                changed = true
                drop(clumps, from: host, cellWidth: Double(pile.cellWidth), push: nudge(velocity), hop: 0...40,
                     source: host.key.surfaceID)
            case .ground(let index):
                guard kick, var pile = groundPiles[index] else { continue }
                let cells = PointerBrush.kickCells(pointer: to, edgeMinX: host.minX, edgeY: host.edgeY,
                                                   cellWidth: Double(pile.cellWidth), heights: pile.heights,
                                                   visible: segments)
                guard !cells.isEmpty else { continue }
                var clumps: [SnowPile.Clump] = []
                for run in cells { clumps += pile.skim(run, depth: PointerBrush.kickDepth) }
                groundPiles[index] = pile
                changed = true
                // Thrown up and along the way the pointer went; it may land back on the drift further on.
                let along = min(max(velocity.x * 0.45, -480), 480)
                let left = pile.heights
                drop(clumps, from: host, cellWidth: Double(pile.cellWidth), push: SIMD2(along, 110), hop: 0...190,
                     source: nil) { clump in
                    Double(left[min(left.count - 1, max(0, Int(clump.centre)))])
                }
            }
        }
        if changed { publish() }
    }

    /// A little of the pointer's sideways motion for snow it knocks off.
    private func nudge(_ velocity: SIMD2<Double>) -> SIMD2<Double> {
        SIMD2(min(max(velocity.x * 0.15, -110), 110), 0)
    }

    // MARK: Toys

    /// Height of the ground drift at a global x, or nil if no screen's bottom is there.
    func groundHeight(atGlobalX x: Double) -> Double? {
        guard let index = screens.firstIndex(where: { Double($0.minX) <= x && x < Double($0.maxX) }),
              let pile = groundPiles[index] else { return nil }
        let cell = Int((x - Double(screens[index].minX)) / Double(pile.cellWidth))
        guard pile.heights.indices.contains(cell) else { return nil }
        return Double(pile.heights[cell])
    }

    /// Melts the ground drift around a global x (a campfire). Returns true if anything changed.
    @discardableResult
    func meltGround(atGlobalX x: Double, halfWidth: Double, amount: Float) -> Bool {
        guard let index = screens.firstIndex(where: { Double($0.minX) <= x && x < Double($0.maxX) }),
              let pile = groundPiles[index] else { return false }
        let cell = Int((x - Double(screens[index].minX)) / Double(pile.cellWidth))
        let radius = max(1, Int(halfWidth / Double(pile.cellWidth)))
        let lower = max(0, cell - radius), upper = min(pile.heights.count, cell + radius)
        guard lower < upper, pile.heights[lower..<upper].contains(where: { $0 > 0 }) else { return false }
        groundPiles[index]?.melt(around: cell, radius: radius, amount: amount)
        publish()
        return true
    }

    /// Edges a snowball can stand on, and the snow on them.
    var landingSurfaces: [LandingSurface] { surfaces }

    /// The shakes since the last call, once each.
    func takeShakes() -> [(surface: Int, velocity: SIMD2<Double>)] {
        defer { pendingShakes.removeAll() }
        return pendingShakes
    }

    /// How fast a landing surface's window is moving (points per second), as of the latest snapshot.
    func velocity(surface id: Int) -> SIMD2<Double> {
        guard let v = surfaceVelocities[id] else { return .zero }
        return SIMD2(Double(v.x), Double(v.y))
    }

    func snowHeight(surface id: Int, cell: Int) -> Float? {
        guard let key = surfaceKeys[id], let pile = pile(for: key), pile.heights.indices.contains(cell) else { return nil }
        return pile.heights[cell]
    }

    /// A rolling snowball takes some of the snow in `from..<to` of a surface. Returns the area taken.
    func collectSnow(surface id: Int, from: Int, to: Int) -> Float {
        guard let key = surfaceKeys[id], let cellWidth = pile(for: key)?.cellWidth else { return 0 }
        var taken: Float = 0
        modifyPile(key) { taken = $0.take(from..<to, fraction: SnowballSystem.pickUp) }
        if taken > 0 { needsPublish = true }
        return taken * cellWidth
    }

    /// Publishes pile changes made by toys since the last call (at most once a frame).
    func flushToyChanges() {
        guard needsPublish else { return }
        needsPublish = false
        publish()
    }

    /// Clears the bottom of every screen (the plough) between two global x positions; returns the
    /// area removed so the plough can push a mound.
    @discardableResult
    func clearGround(fromGlobalX x0: Double, toGlobalX x1: Double) -> Float {
        var removed: Float = 0
        for (index, screen) in screens.enumerated() {
            guard let pile = groundPiles[index] else { continue }
            let lower = max(0, Int((min(x0, x1) - Double(screen.minX)) / Double(pile.cellWidth)))
            let upper = min(pile.heights.count, Int((max(x0, x1) - Double(screen.minX)) / Double(pile.cellWidth)) + 1)
            guard lower < upper else { continue }
            // Only the snow you can see goes into the plough's mound: the drift behind the Dock is
            // hidden, and its cells are cleared without adding to it (owner's recording, 19 Dec 2026).
            let shown = surfaces.first { $0.id == Key.ground(index).surfaceID }?.visible ?? [0..<pile.heights.count]
            for run in shown {
                let a = max(lower, run.lowerBound), b = min(upper, run.upperBound)
                guard a < b, let taken = groundPiles[index]?.take(a..<b, fraction: 1) else { continue }
                removed += taken * pile.cellWidth
            }
            _ = groundPiles[index]?.take(lower..<upper, fraction: 1)
        }
        if removed > 0 { publish() }
        return removed
    }

    /// The surface a toy driving at the pointer stands on: the highest one at `x` whose top is at or
    /// below `y + slack` (a window top or the bottom of a screen).
    func surface(under point: SIMD2<Double>, slack: Double) -> LandingSurface? {
        var best: LandingSurface?
        for surface in surfaces where surface.cell(at: point.x) != nil && surface.y <= point.y + slack {
            if best.map({ surface.y > $0.y }) ?? true { best = surface }
        }
        return best
    }

    /// Removes `fraction` of the snow on one surface between two global x positions (the driven
    /// plough, the snowblower). Returns the area removed, square points.
    @discardableResult
    func clearSurface(id: Int, fromGlobalX x0: Double, toGlobalX x1: Double, fraction: Float = 1) -> Float {
        guard let key = surfaceKeys[id], let surface = surfaces.first(where: { $0.id == id }),
              let count = pile(for: key)?.heights.count else { return 0 }
        let lower = max(0, Int((min(x0, x1) - surface.minX) / surface.cellWidth))
        let upper = min(count, Int((max(x0, x1) - surface.minX) / surface.cellWidth) + 1)
        guard lower < upper else { return 0 }
        var taken: Float = 0
        modifyPile(key) { taken = $0.take(lower..<upper, fraction: fraction) }
        if taken > 0 { needsPublish = true }
        return taken * Float(surface.cellWidth)
    }

    /// Removes every pile's snow (after the bury effect, or Clear).
    func clearAll() {
        for id in windowPiles.keys { windowPiles[id]?.pile.clear() }
        for index in groundPiles.keys { groundPiles[index]?.clear() }
        dockPile?.clear()
        publish()
    }

    /// Melts every pile by `amount` points (rain).
    func meltAll(_ amount: Float) {
        for id in windowPiles.keys { windowPiles[id]?.pile.remove(amount) }
        for index in groundPiles.keys { groundPiles[index]?.remove(amount) }
        dockPile?.remove(amount)
        needsPublish = true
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

    private func modifyPile(_ key: Key, _ change: (inout SnowPile) -> Void) {
        switch key {
        case .window(let id):
            if windowPiles[id] != nil { change(&windowPiles[id]!.pile) }
        case .ground(let index):
            if groundPiles[index] != nil { change(&groundPiles[index]!) }
        case .dock:
            if dockPile != nil { change(&dockPile!) }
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
