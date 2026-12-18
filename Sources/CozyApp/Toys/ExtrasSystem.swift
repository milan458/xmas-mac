import AppKit
import CozyKit
import Metal
import QuartzCore

/// The smaller seasonal touches, shared by every screen's renderer:
/// - snow along the bottom of the notch (or the middle of the menu bar) with stockings hanging from
///   it, and a puff of snow from it when the Mac wakes;
/// - the advent surprise, sitting on a window top or in the drift;
/// - Seasons mode: autumn leaves and spring petals, which settle on window tops and the Dock as well
///   as the bottom of the screen; summer fireflies;
/// - New Year fireworks;
/// - the pointer: a quick move parts the falling snow; passing over snow, leaves or petals on a
///   window top or the Dock knocks them off, and a quick sweep kicks up the fallen ones; a resting
///   pointer melts the drift under it.
/// Runs on the main thread. Positions are global Cocoa coordinates unless noted.
final class ExtrasSystem {
    var showStockings = false
    /// The season's pictures (Seasons mode, out of winter).
    var showSeasonPictures = true
    var advent: (file: String, title: String)?
    var season: Season? {
        didSet { if season != oldValue { falls.removeAll() } }
    }
    var intensity: Double = 0.6
    var cursorPlay = true
    /// Fireworks are launching (the first minutes of New Year, or a preview).
    var fireworksOn = false
    /// Whether flakes are falling at all (the pointer only parts snow that is there).
    var snowing = true
    /// Rain is falling: it splashes on window tops, the Dock and the bottom of the screen, and drips
    /// off the ends of window tops.
    var raining = false

    private let settled: SettledSnow
    private var screens: [NSScreen] = []
    private var snapshot = WindowSnapshot.empty
    private var lastStep: CFTimeInterval = 0
    private let startTime = CACurrentMediaTime()

    // Pointer.
    private(set) var pointer = SIMD2<Double>.zero
    private var pointerSpeed = 0.0
    private var pointerVelocity = SIMD2<Double>.zero
    private(set) var pushStrength: Float = 0
    private var restingSince: CFTimeInterval = 0
    private var lastMelt: CFTimeInterval = 0

    // Notch snow and the wake puff.
    private struct Puff {
        var position: SIMD2<Double>
        var velocity: SIMD2<Double>
        var age: Double
        var size: Float
    }
    private var puffs: [Puff] = []
    private var stockingsShownAt: CFTimeInterval?

    // Advent.
    private var adventHost: CGWindowID?
    private var adventAlpha = 0.0

    // Seasons, one per screen (index into `screens`).
    private var falls: [Int: FlutterFall] = [:]
    private var fireworks = Fireworks(seed: UInt64.random(in: 0...UInt64.max))
    private var splashes = RainSplashes(seed: UInt64.random(in: 0...UInt64.max))

    init(settled: SettledSnow) {
        self.settled = settled
    }

    func updateScreens() {
        screens = NSScreen.screens
        falls.removeAll()
    }

    func update(snapshot: WindowSnapshot) {
        self.snapshot = snapshot
    }

    var isActive: Bool {
        showStockings || advent != nil || season != nil || fireworksOn || !fireworks.sparks.isEmpty || !puffs.isEmpty
            || (cursorPlay && snowing) || raining || !splashes.isEmpty
    }

    // MARK: Notch

    /// Where snow sits along the top of a screen: the bottom edge of the notch, or a short stretch
    /// under the middle of the menu bar on screens without one. Global coordinates.
    static func notchEdge(of screen: NSScreen) -> (minX: Double, maxX: Double, y: Double, isNotch: Bool) {
        let frame = screen.frame
        if screen.safeAreaInsets.top > 0, let left = screen.auxiliaryTopLeftArea, let right = screen.auxiliaryTopRightArea {
            let minX = Double(frame.minX + left.width), maxX = Double(frame.maxX - right.width)
            if maxX - minX > 40 {
                return (minX, maxX, Double(frame.maxY - screen.safeAreaInsets.top), true)
            }
        }
        // No notch: hang from the top edge of the screen (owner, 17 Dec 2026). The menu bar is
        // transparent from macOS 26, so they hang through it from the very top. Earlier, the bar is
        // opaque, so they hang from its bottom edge instead, with no gap.
        let width = 190.0
        var top = Double(frame.maxY)
        let menuBarShown = screen.visibleFrame.maxY < frame.maxY - 1
        if menuBarShown, !ProcessInfo.processInfo.isOperatingSystemAtLeast(OperatingSystemVersion(majorVersion: 26, minorVersion: 0, patchVersion: 0)) {
            top -= Double(NSStatusBar.system.thickness)
        }
        return (Double(frame.midX) - width / 2, Double(frame.midX) + width / 2, top, false)
    }

    /// A puff of snow falls out of the notch (on wake and unlock).
    func puffFromNotch() {
        guard showStockings || snowing, let screen = screens.first else { return }
        let edge = ExtrasSystem.notchEdge(of: screen)
        for _ in 0..<34 {
            let x = Double.random(in: edge.minX...edge.maxX)
            puffs.append(Puff(position: SIMD2(x, edge.y - 2),
                              velocity: SIMD2(Double.random(in: -40...40), Double.random(in: -60...20)),
                              age: 0, size: Float.random(in: 2.5...6)))
        }
    }

    // MARK: Step

    /// Every screen's renderer calls this each frame; only the first call per frame does anything.
    func step(now: CFTimeInterval) {
        let dt = min(now - lastStep, 0.1)
        guard dt > 0.004 else { return }
        lastStep = now

        stepPointer(dt: dt, now: now)

        if !puffs.isEmpty {
            for i in puffs.indices {
                puffs[i].age += dt
                puffs[i].velocity.y -= 260 * dt
                puffs[i].velocity.x *= max(0, 1 - 0.8 * dt)
                puffs[i].position += puffs[i].velocity * dt
            }
            puffs.removeAll { $0.age > 2.4 }
        }
        if showStockings {
            if stockingsShownAt == nil { stockingsShownAt = now }
        } else {
            stockingsShownAt = nil
        }

        let adventTarget: Double = advent == nil ? 0 : 1
        adventAlpha = adventTarget > adventAlpha ? min(1, adventAlpha + dt) : max(0, adventAlpha - dt * 2)

        if let season, season != .winter, season != .summer {
            let surfaces = settled.landingSurfaces
            // Only a window the user is dragging shakes its leaves off (not Spaces or Mission Control).
            let dragging = NSEvent.pressedMouseButtons & 1 != 0
            for (index, screen) in screens.enumerated() {
                let frame = screen.frame
                var fall = falls[index] ?? ExtrasSystem.makeFall(for: season)
                fall.step(dt: dt, width: Double(frame.width), height: Double(frame.height),
                          wind: 18 * sin(now * 0.05), density: intensity,
                          ledges: leafLedges(surfaces, on: frame, dragging: dragging),
                          floor: leafFloor(surfaces, screenIndex: index, frame: frame))
                falls[index] = fall
            }
        }
        if raining || !splashes.isEmpty {
            // Window tops count when they are window surfaces (ids from 0 up); the Dock and the
            // bottoms of the screens splash but have no corners to drip from.
            let edges = raining ? RainSplashes.edges(from: settled.landingSurfaces, isWindow: { $0 >= 0 }) : []
            let floorY = Double(screens.map(\.frame.minY).min() ?? 0) - 20
            splashes.step(dt: dt, edges: edges, intensity: intensity, raining: raining, floorY: floorY)
        }
        if fireworksOn || !fireworks.sparks.isEmpty, let main = screens.first {
            fireworks.step(dt: dt, width: Double(main.frame.width), height: Double(main.frame.height), launching: fireworksOn)
        }
    }

    /// The leaf blower's nozzle (global point): the fallen leaves ahead of it lift and tumble away.
    func blowLeaves(nozzle: SIMD2<Double>, direction: Double) {
        guard season == .autumn else { return }
        for (index, screen) in screens.enumerated() {
            let frame = screen.frame
            guard nozzle.x > Double(frame.minX) - 200, nozzle.x < Double(frame.maxX) + 200,
                  nozzle.y >= Double(frame.minY) - 10, nozzle.y < Double(frame.maxY),
                  var fall = falls[index] else { continue }
            let local = nozzle - SIMD2(Double(frame.minX), Double(frame.minY))
            fall.blow(nozzle: local, direction: direction, reach: 170, strength: 240)
            falls[index] = fall
        }
    }

    /// The window tops and the Dock that leaves and petals can land on over one screen, moved into
    /// that screen's coordinates.
    private func leafLedges(_ surfaces: [LandingSurface], on frame: CGRect, dragging: Bool) -> [FlutterFall.Ledge] {
        // A window top hidden behind others stays in: the leaves on it wait, unseen, until it shows again.
        surfaces.compactMap { surface -> FlutterFall.Ledge? in
            guard !SettledSnow.isGround(surface: surface.id),
                  surface.y >= Double(frame.minY), surface.y < Double(frame.maxY) - 4,
                  surface.minX < Double(frame.maxX),
                  surface.minX + Double(surface.cellCount) * surface.cellWidth > Double(frame.minX) else { return nil }
            let isDock = surface.id == SettledSnow.dockSurfaceID
            return FlutterFall.Ledge(surface: ExtrasSystem.screenLocal(surface, frame: frame),
                                     catches: isDock ? FlutterFall.dockCatch : FlutterFall.windowCatch,
                                     velocity: dragging && !isDock ? settled.velocity(surface: surface.id) : .zero)
        }
    }

    /// Where the bottom of a screen holds a fallen leaf: all of it, except in front of the Dock.
    private func leafFloor(_ surfaces: [LandingSurface], screenIndex: Int, frame: CGRect) -> LandingSurface? {
        guard let ground = surfaces.first(where: { $0.id == -1 - screenIndex }),
              abs(ground.minX - Double(frame.minX)) < 1, abs(ground.y - Double(frame.minY)) < 1 else { return nil }
        return ExtrasSystem.screenLocal(ground, frame: frame)
    }

    private static func screenLocal(_ surface: LandingSurface, frame: CGRect) -> LandingSurface {
        LandingSurface(id: surface.id, minX: surface.minX - Double(frame.minX), y: surface.y - Double(frame.minY),
                       cellWidth: surface.cellWidth, cellCount: surface.cellCount, visible: surface.visible)
    }

    /// The pointer passing over leaves or petals on a window top or the Dock knocks them off; a quick
    /// sweep along the bottom kicks up the fallen ones. Global points.
    private func brushLeaves(from: SIMD2<Double>, to: SIMD2<Double>, fast: Bool) {
        guard let season, season == .autumn || season == .spring else { return }
        for (index, screen) in screens.enumerated() {
            let frame = screen.frame.insetBy(dx: -40, dy: -40)
            guard frame.contains(CGPoint(x: from.x, y: from.y)) || frame.contains(CGPoint(x: to.x, y: to.y)),
                  var fall = falls[index] else { continue }
            let origin = SIMD2(Double(screen.frame.minX), Double(screen.frame.minY))
            if fall.brush(from: from - origin, to: to - origin, velocity: pointerVelocity, fast: fast) > 0 {
                falls[index] = fall
            }
        }
    }

    private static func makeFall(for season: Season) -> FlutterFall {
        switch season {
        case .autumn:
            return FlutterFall(maxCount: 55, kinds: 8, sizes: 22...38, fallSpeed: 55, seed: UInt64.random(in: 0...UInt64.max))
        default:
            return FlutterFall(maxCount: 80, kinds: 7, sizes: 12...22, fallSpeed: 38, seed: UInt64.random(in: 0...UInt64.max))
        }
    }

    private func stepPointer(dt: Double, now: CFTimeInterval) {
        let mouse = NSEvent.mouseLocation
        let current = SIMD2(Double(mouse.x), Double(mouse.y))
        let previous = pointer
        let moved = current - pointer
        let instant = (moved.x * moved.x + moved.y * moved.y).squareRoot() / dt
        pointerSpeed = pointerSpeed * 0.5 + instant * 0.5
        pointerVelocity = pointerVelocity * 0.5 + moved / dt * 0.5
        pointer = current
        guard cursorPlay else {
            pushStrength = 0
            return
        }
        let target = snowing ? CursorPush.strength(speed: pointerSpeed) : 0
        pushStrength = max(target, pushStrength - Float(dt) * 2.2)

        // Passing through settled snow, leaves or petals knocks them off a window top or the Dock, and
        // a quick sweep kicks up the drift and the fallen leaves. Not while a button is down (dragging a
        // window or a snowball, selecting), nor with Option (rolling a snowball out of the drift) or
        // Shift (the snowblower). A jump of more than a screen's width is the pointer arriving from
        // elsewhere, not a sweep.
        let flags = NSEvent.modifierFlags
        if NSEvent.pressedMouseButtons == 0, !flags.contains(.option), !flags.contains(.shift),
           moved != .zero, abs(moved.x) < 1500, abs(moved.y) < 1500 {
            let fast = pointerSpeed > PointerBrush.kickSpeed
            settled.brush(from: previous, to: current, velocity: pointerVelocity, kick: fast)
            brushLeaves(from: previous, to: current, fast: fast)
        }

        // A pointer resting in the drift melts a little dip under it.
        if pointerSpeed > 25 { restingSince = now }
        guard now - restingSince > 1.2, now - lastMelt > 0.2,
              let depth = settled.groundHeight(atGlobalX: current.x), depth > 2,
              let screen = screens.first(where: { $0.frame.minX <= mouse.x && mouse.x < $0.frame.maxX }),
              current.y < Double(screen.frame.minY) + depth + 4 else { return }
        let meltDt = min(now - lastMelt, 0.5)
        lastMelt = now
        _ = settled.meltGround(atGlobalX: current.x, halfWidth: 16, amount: Float(3.5 * meltDt))
    }

    /// The pointer for the flake shader on one screen: x, y (screen-local), radius, strength.
    func cursorUniform(screen: CGRect) -> SIMD4<Float> {
        guard cursorPlay, pushStrength > 0 else { return .zero }
        return SIMD4(Float(pointer.x - Double(screen.minX)), Float(pointer.y - Double(screen.minY)), 80, pushStrength)
    }

    // MARK: Drawing

    /// Adds this screen's sprites. `screen` is the screen's frame in global coordinates.
    func appendSprites(into sprites: SpriteBatch, screen: CGRect, now: CFTimeInterval, textures: TextureLibrary) {
        guard let index = screens.firstIndex(where: { $0.frame == screen }) else { return }
        let nsScreen = screens[index]
        func local(_ p: SIMD2<Double>) -> SIMD2<Float> {
            SIMD2(Float(p.x - Double(screen.minX)), Float(p.y - Double(screen.minY)))
        }

        appendSeason(index: index, screen: screen, now: now, textures: textures, into: sprites)
        appendSplashes(screen: screen, local: local, into: sprites)

        if index == 0 {
            if showSeasonPictures {
                appendSeasonDecor(screen: screen, now: now, textures: textures, local: local, into: sprites)
            }
            if season == .summer {
                appendButterflies(screen: screen, now: now, textures: textures, into: sprites)
            }
            appendAdvent(screen: screen, now: now, textures: textures, local: local, into: sprites)
            for spark in fireworks.sparks {
                let colour = Fireworks.palette[spark.hue % Fireworks.palette.count]
                let b = Fireworks.brightness(spark)
                sprites.add(SpriteInstance(center: local(spark.position), size: SIMD2(repeating: 10 + 8 * b), mode: .glow,
                                           color: SIMD4(colour.x, colour.y, colour.z, b)))
                sprites.add(SpriteInstance(center: local(spark.position), size: SIMD2(repeating: 2.4), mode: .disc,
                                           color: SIMD4(1, 1, 0.95, b)))
            }
            for puff in puffs {
                let alpha = Float(max(0, 1 - puff.age / 2.4))
                sprites.add(SpriteInstance(center: local(puff.position), size: SIMD2(repeating: puff.size), mode: .disc,
                                           color: SIMD4(1, 1, 1, 0.9 * alpha)))
            }
            if showStockings, let shownAt = stockingsShownAt {
                appendNotch(nsScreen, now: now, since: now - shownAt, textures: textures, local: local, into: sprites)
            }
        }
    }

    /// Rain splashes and drips over one screen.
    private func appendSplashes(screen: CGRect, local: (SIMD2<Double>) -> SIMD2<Float>, into sprites: SpriteBatch) {
        guard !splashes.isEmpty else { return }
        let minX = Double(screen.minX) - 10, maxX = Double(screen.maxX) + 10
        let minY = Double(screen.minY) - 10, maxY = Double(screen.maxY) + 10
        func onScreen(_ p: SIMD2<Double>) -> Bool { p.x >= minX && p.x < maxX && p.y >= minY && p.y < maxY }
        let water = SIMD3<Float>(0.8, 0.86, 0.95)
        for ring in splashes.rings where onScreen(ring.position) {
            let t = Float(ring.age / ring.life)
            sprites.add(SpriteInstance(center: local(ring.position), size: SIMD2(ring.width * (0.5 + t), 2.2), mode: .disc,
                                       color: SIMD4(water, 0.55 * (1 - t))))
        }
        for drop in splashes.droplets where onScreen(drop.position) {
            let fade = Float(max(0, 1 - drop.age / drop.life))
            let alpha = drop.isDrip ? 0.75 * min(1, fade * 4) : 0.7 * fade
            let tail = drop.velocity * (drop.isDrip ? 0.022 : 0.016)
            let length = (tail.x * tail.x + tail.y * tail.y).squareRoot()
            let head = local(drop.position)
            if length < 1.5 {
                sprites.add(SpriteInstance(center: head, size: SIMD2(repeating: drop.size * 1.3), mode: .disc,
                                           color: SIMD4(water, alpha)))
            } else {
                sprites.add(.line(from: local(drop.position - tail), to: head, width: drop.size,
                                  color: SIMD4(water, alpha)))
            }
        }
    }

    private func appendNotch(_ screen: NSScreen, now: CFTimeInterval, since: Double, textures: TextureLibrary,
                             local: (SIMD2<Double>) -> SIMD2<Float>, into sprites: SpriteBatch) {
        let edge = ExtrasSystem.notchEdge(of: screen)
        let width = Float(edge.maxX - edge.minX)
        // The snow builds up over the first minute, then stays.
        let grow = Float(min(1, 0.35 + since / 60))
        let rimHeight: Float = 9 * grow
        let centre = local(SIMD2((edge.minX + edge.maxX) / 2, edge.y))
        let wavyBottom = Float(SpriteInstance.WavyEdges.bottom.rawValue)

        // Stockings hang from hooks just under the snow, swinging a little.
        let files = ["stocking_red", "stocking_green", "stocking_stripe"]
        let height: Float = edge.isNotch ? 52 : 46
        for (i, file) in files.enumerated() {
            guard let texture = textures.texture(named: file) else { continue }
            let aspect = Float(texture.width) / Float(texture.height)
            let size = SIMD2(height * aspect, height)
            let fraction = Float(i + 1) / Float(files.count + 1)
            let hook = SIMD2(centre.x - width / 2 + width * fraction, centre.y - 2)
            let angle = Float(sin(now * (0.9 + Double(i) * 0.17) + Double(i) * 2.1)) * 0.06
            // Rotate about the hook: the centre is half a stocking below it.
            let offset = SIMD2(sin(angle) * size.y / 2, -cos(angle) * size.y / 2)
            sprites.add(SpriteInstance(center: hook + offset, size: size, mode: .texture, rotation: angle), texture: texture)
        }
        sprites.add(SpriteInstance(center: SIMD2(centre.x, centre.y - rimHeight / 2 + 2), size: SIMD2(width + 10, rimHeight + 4),
                                   mode: .snowSheet, color: SIMD4(1, 1, 1, 1), p2: 0.73, p3: wavyBottom))
    }

    private func appendAdvent(screen: CGRect, now: CFTimeInterval, textures: TextureLibrary,
                              local: (SIMD2<Double>) -> SIMD2<Float>, into sprites: SpriteBatch) {
        guard adventAlpha > 0, let item = advent, let texture = textures.texture(named: "advent_\(item.file)") else { return }
        let aspect = Float(texture.width) / Float(texture.height)
        var h: Float = 60, w = h * aspect
        if w > 84 { w = 84; h = w / aspect }

        var base: SIMD2<Double>
        var velocity = SIMD2<Float>.zero
        let windows = snapshot.windows
        if let host = adventHostWindow(in: windows, screen: screen) {
            let frame = host.frame
            base = SIMD2(Double(frame.maxX) - max(70, Double(frame.width) * 0.16), Double(frame.maxY) - 1)
            velocity = SIMD2(Float(host.velocity.dx), Float(host.velocity.dy))
        } else {
            let x = Double(screen.minX) + Double(screen.width) * 0.62
            base = SIMD2(x, Double(screen.minY) + (settled.groundHeight(atGlobalX: x) ?? 0) * 0.6)
        }
        var b = local(base)
        if velocity != .zero {
            let age = now - snapshot.timestamp
            if age < 0.12 { b += velocity * Float(age + 1.0 / 60) }
        }
        let alpha = Float(adventAlpha)
        let breathe = 1 + Float(sin(now * 1.7)) * 0.008
        sprites.add(SpriteInstance(center: SIMD2(b.x, b.y + 2), size: SIMD2(w * 0.95, 7), mode: .shadow,
                                   color: SIMD4(0, 0, 0, 0.35 * alpha)))
        sprites.add(SpriteInstance(center: SIMD2(b.x, b.y + h * breathe / 2), size: SIMD2(w, h * breathe), mode: .texture,
                                   color: SIMD4(1, 1, 1, alpha)), texture: texture)
    }

    // MARK: Season pictures

    /// One picture on the front window's top (left side) and one in the bottom-left corner, changing
    /// daily. Winter has its Christmas decorations instead.
    private static let seasonDecor: [Season: (window: [String], ground: [String])] = [
        .spring: (["season_bluebird", "season_nest", "season_ladybird"], ["season_tulips", "season_bunny", "season_daisies"]),
        .summer: (["season_lemonade", "season_icecream", "season_sunhat"], ["season_sunflower", "season_watermelon", "season_beachball"]),
        .autumn: (["season_acorns", "season_mushrooms", "season_squirrel"], ["season_pumpkin", "season_hedgehog", "season_leafpile"]),
    ]

    private func appendSeasonDecor(screen: CGRect, now: CFTimeInterval, textures: TextureLibrary,
                                   local: (SIMD2<Double>) -> SIMD2<Float>, into sprites: SpriteBatch) {
        guard let season, let decor = ExtrasSystem.seasonDecor[season] else { return }
        let day = Calendar.current.ordinality(of: .day, in: .year, for: Date()) ?? 0
        func size(_ texture: MTLTexture, height: Float, maxWidth: Float) -> SIMD2<Float> {
            let aspect = Float(texture.width) / Float(texture.height)
            var h = height, w = h * aspect
            if w > maxWidth { w = maxWidth; h = w / aspect }
            return SIMD2(w, h)
        }
        func place(_ texture: MTLTexture, base: SIMD2<Float>, size: SIMD2<Float>) {
            sprites.add(SpriteInstance(center: SIMD2(base.x, base.y + 2), size: SIMD2(size.x * 0.95, 7), mode: .shadow,
                                       color: SIMD4(0, 0, 0, 0.35)))
            sprites.add(SpriteInstance(center: SIMD2(base.x, base.y + size.y / 2), size: size, mode: .texture), texture: texture)
        }

        // On the window: left part of the front window's top, riding with it.
        if let texture = textures.texture(named: decor.window[day % decor.window.count]),
           let host = hostWindow(in: snapshot.windows, screen: screen, spotX: { $0.minX + max(70, $0.width * 0.2) }) {
            let frame = host.frame
            var b = local(SIMD2(Double(frame.minX) + max(70, Double(frame.width) * 0.2), Double(frame.maxY) - 1))
            let v = SIMD2(Float(host.velocity.dx), Float(host.velocity.dy))
            if v != .zero, now - snapshot.timestamp < 0.12 { b += v * Float(now - snapshot.timestamp + 1.0 / 60) }
            place(texture, base: b, size: size(texture, height: 56, maxWidth: 80))
        }
        // In the bottom-left corner of the main screen.
        if let texture = textures.texture(named: decor.ground[day % decor.ground.count]) {
            let x = Double(screen.minX) + Double(screen.width) * 0.12
            place(texture, base: local(SIMD2(x, Double(screen.minY) + 4)), size: size(texture, height: 84, maxWidth: 110))
        }
    }

    /// Summer butterflies wandering across the main screen, flapping. Not part of the season pictures.
    private func appendButterflies(screen: CGRect, now: CFTimeInterval, textures: TextureLibrary,
                                   into sprites: SpriteBatch) {
        let day = Calendar.current.ordinality(of: .day, in: .year, for: Date()) ?? 0
        // Butterflies wander across, flapping.
        let w = Float(screen.width), h = Float(screen.height)
        let t = now - startTime
        for i in 0..<3 {
            guard let texture = textures.texture(named: "butterfly_\((i + day) % 6 + 1)") else { continue }
            let at = ExtrasSystem.butterfly(i, time: t, width: Double(w), height: Double(h))
            let x = Float(at.x), y = Float(at.y)
            let flap = Float(0.25 + 0.75 * abs(cos(t * 11 + Double(i) * 1.3)))
            let side: Float = 30
            let aspect = Float(texture.width) / Float(texture.height)
            sprites.add(SpriteInstance(center: SIMD2(x, y), size: SIMD2(side * aspect * flap, side), mode: .texture,
                                       rotation: -0.35 + Float(sin(t * 0.7 + Double(i))) * 0.15), texture: texture)
        }
    }

    /// Where butterfly `i` is (screen-local points) `time` seconds in.
    private static func butterfly(_ i: Int, time t: Double, width w: Double, height h: Double) -> SIMD2<Double> {
        let speed = 38.0 + Double(i) * 11
        let x = (t * speed + Double(i) * 700).truncatingRemainder(dividingBy: w + 200) - 100
        let y = h * (0.25 + 0.18 * Double(i)) + sin(t * 0.7 + Double(i) * 2) * 60 + sin(t * 2.3 + Double(i)) * 14
        return SIMD2(x, y)
    }

    // MARK: For the fox

    /// What the fox can chase or watch (global points): butterflies, leaves and petals on their way
    /// down, glowing fireflies. Ids stay the same while each one lives.
    func foxThings(now: CFTimeInterval) -> [Companion.Thing] {
        guard let season, let main = screens.first?.frame else { return [] }
        let origin = SIMD2(Double(main.minX), Double(main.minY))
        let t = now - startTime
        var out: [Companion.Thing] = []
        switch season {
        case .summer:
            for i in 0..<3 {
                let p = ExtrasSystem.butterfly(i, time: t, width: Double(main.width), height: Double(main.height))
                out.append(Companion.Thing(id: 1 + i, kind: .butterfly, position: origin + p))
            }
            for i in 0..<(3 + Int(intensity * 37)) {
                let state = Fireflies.state(index: i, time: t + 1000)
                guard state.glow > 0.3 else { continue }
                let p = SIMD2(state.position.x * Double(main.width), state.position.y * Double(main.height))
                out.append(Companion.Thing(id: 100 + i, kind: .firefly, position: origin + p))
            }
        case .autumn, .spring:
            for (index, fall) in falls {
                guard index < screens.count else { continue }
                let frame = screens[index].frame
                let o = SIMD2(Double(frame.minX), Double(frame.minY))
                for p in fall.particles where p.restingFor == nil && !p.blown && p.position.y < Double(frame.height) * 0.6 {
                    out.append(Companion.Thing(id: 10_000 + index * 1_000_000 + p.id,
                                               kind: season == .autumn ? .leaf : .petal, position: o + p.position))
                }
            }
        case .winter:
            break
        }
        return out
    }

    /// How many fallen leaves or petals lie within a fox's length of `x` on an edge (global).
    func fallenLeaves(surface: Int, nearGlobalX x: Double) -> Int {
        guard season == .autumn || season == .spring else { return 0 }
        var count = 0
        for (index, fall) in falls {
            guard index < screens.count else { continue }
            let frame = screens[index].frame
            guard x >= Double(frame.minX) - 60, x < Double(frame.maxX) + 60 else { continue }
            let local = x - Double(frame.minX)
            let ground = SettledSnow.isGround(surface: surface)
            for p in fall.particles where p.restingFor != nil && !p.covered && abs(p.position.x - local) < 60 {
                if ground ? p.perch == nil : p.perch == surface { count += 1 }
            }
        }
        return count
    }

    /// The fox picks up a fallen leaf near `point` (global): it leaves the ground. Its kind, or nil.
    func takeLeaf(near point: SIMD2<Double>) -> Int? {
        guard let (index, frame) = fallScreen(at: point), var fall = falls[index] else { return nil }
        let kind = fall.take(near: point - SIMD2(Double(frame.minX), Double(frame.minY)), reach: 90)
        falls[index] = fall
        return kind
    }

    /// The fox lets go of a leaf at `point` (global): it flutters down from his mouth.
    func dropLeaf(at point: SIMD2<Double>, kind: Int) {
        guard let (index, frame) = fallScreen(at: point) else { return }
        var fall = falls[index] ?? ExtrasSystem.makeFall(for: season ?? .autumn)
        fall.drop(at: point - SIMD2(Double(frame.minX), Double(frame.minY)), kind: kind)
        falls[index] = fall
    }

    /// The fox dives into the fallen leaves or shakes them off: a small, short gust from `point`.
    func kickLeaves(at point: SIMD2<Double>, direction: Double, reach: Double = 70, strength: Double = 110) {
        guard season == .autumn || season == .spring, let (index, frame) = fallScreen(at: point),
              var fall = falls[index] else { return }
        let local = point - SIMD2(Double(frame.minX), Double(frame.minY))
        if direction == 0 {
            // Both ways: up and out to each side.
            _ = fall.blow(nozzle: local, direction: 1, reach: reach * 0.6, strength: strength * 0.7)
            _ = fall.blow(nozzle: local, direction: -1, reach: reach * 0.6, strength: strength * 0.7)
        } else {
            _ = fall.blow(nozzle: local - SIMD2(direction * 20, 0), direction: direction, reach: reach, strength: strength)
        }
        falls[index] = fall
    }

    private func fallScreen(at point: SIMD2<Double>) -> (Int, CGRect)? {
        for (index, screen) in screens.enumerated() {
            let f = screen.frame
            if point.x >= Double(f.minX), point.x < Double(f.maxX), point.y >= Double(f.minY) - 20, point.y < Double(f.maxY) {
                return (index, f)
            }
        }
        return nil
    }

    /// The front window with room above it at `spotX`, not hidden there by a window in front.
    private func hostWindow(in windows: [TrackedWindow], screen: CGRect, spotX: (CGRect) -> CGFloat) -> TrackedWindow? {
        for (index, window) in windows.enumerated() {
            let frame = window.frame
            guard window.layer == 0, frame.width >= 300, frame.height >= 120,
                  frame.midX >= screen.minX, frame.midX < screen.maxX,
                  frame.maxY + 90 <= screen.maxY, frame.maxY > screen.minY + 60 else { continue }
            let spot = CGPoint(x: spotX(frame), y: frame.maxY + 20)
            if windows[..<index].contains(where: { $0.frame.contains(spot) }) { continue }
            return window
        }
        return nil
    }

    /// The front window with room above it, kept while it stays usable so the picture does not jump.
    private func adventHostWindow(in windows: [TrackedWindow], screen: CGRect) -> TrackedWindow? {
        func usable(_ index: Int) -> Bool {
            let window = windows[index]
            let frame = window.frame
            guard window.layer == 0, frame.width >= 300, frame.height >= 120,
                  frame.midX >= screen.minX, frame.midX < screen.maxX,
                  frame.maxY + 90 <= screen.maxY, frame.maxY > screen.minY + 60 else { return false }
            let spot = CGPoint(x: frame.maxX - max(70, frame.width * 0.16), y: frame.maxY + 20)
            return !windows[..<index].contains { $0.frame.contains(spot) }
        }
        if let id = adventHost, let index = windows.firstIndex(where: { $0.id == id }), usable(index) {
            return windows[index]
        }
        let index = windows.indices.first(where: usable)
        adventHost = index.map { windows[$0].id }
        return index.map { windows[$0] }
    }

    private func appendSeason(index: Int, screen: CGRect, now: CFTimeInterval, textures: TextureLibrary,
                              into sprites: SpriteBatch) {
        guard let season else { return }
        switch season {
        case .winter:
            return
        case .summer:
            // Fireflies, on the main screen.
            guard index == 0 else { return }
            let w = Float(screen.width), h = Float(screen.height)
            let t = now - startTime
            for i in 0..<(3 + Int(intensity * 37)) {
                let state = Fireflies.state(index: i, time: t + 1000)
                guard state.glow > 0.02 else { continue }
                let p = SIMD2(Float(state.position.x) * w, Float(state.position.y) * h)
                let g = Float(state.glow)
                sprites.add(SpriteInstance(center: p, size: SIMD2(repeating: 34), mode: .glow, color: SIMD4(0.75, 1, 0.35, 0.55 * g)))
                sprites.add(SpriteInstance(center: p, size: SIMD2(repeating: 3.2), mode: .disc, color: SIMD4(0.95, 1, 0.7, g)))
            }
        case .autumn, .spring:
            guard let fall = falls[index] else { return }
            let names: [String] = season == .autumn
                ? (1...8).map { "leaf_\($0)" }
                : (1...4).map { "petal_\($0)" } + (1...3).map { "blossom_\($0)" }
            for p in fall.particles where !p.covered {
                guard let texture = textures.texture(named: names[p.kind % names.count]) else { continue }
                let aspect = Float(texture.width) / Float(texture.height)
                let side = Float(p.size)
                let size = aspect >= 1 ? SIMD2(side, side / aspect) : SIMD2(side * aspect, side)
                // Turning over in the air: squash one axis with the flutter.
                let turn = p.restingFor == nil ? Float(0.55 + 0.45 * abs(cos(p.phase * 0.7))) : 1
                let alpha = Float(FlutterFall.alpha(p))
                sprites.add(SpriteInstance(center: SIMD2(Float(p.position.x), Float(p.position.y)),
                                           size: SIMD2(size.x, size.y * turn), mode: .texture,
                                           color: SIMD4(1, 1, 1, alpha), rotation: Float(p.angle)), texture: texture)
            }
        }
    }
}
