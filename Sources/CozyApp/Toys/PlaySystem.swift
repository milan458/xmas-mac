import AppKit
import CozyKit
import CoreGraphics
import Metal
import QuartzCore

/// The winter toys you play with, shared by every screen's renderer (docs/PLAN.md, step 14):
/// - Control + a flick of the pointer throws a snowball; it bursts on what it hits;
/// - the fox comes for a snowman's scarf; hit it with a snowball and it drops it;
/// - Shift + moving over snow runs the snowblower;
/// - Drive: the plough follows the pointer along the window top or ground under it;
/// - the gingerbread man runs along the drift; touch him three times to catch him;
/// - a snowball fight between two snowmen;
/// - icicles grow along the menu bar and window tops while the Mac is left alone;
/// - an ice rink with skaters on the Spotify or Music window;
/// - what the snowman wears and holds.
/// Reads the pointer and modifier keys with `NSEvent` class properties and idle time with
/// `CGEventSource`: no permission is needed for either. Runs on the main thread; positions are
/// global Cocoa coordinates unless noted.
final class PlaySystem {
    // Settings.
    var foxEnabled = true
    var throwEnabled = true
    var snowblowerEnabled = true
    var iciclesEnabled = true
    var iceRinkEnabled = false
    var behindWindows = false
    var scarf: SnowmanScarf = .red
    var hat = true
    var holding: SnowmanHolding = .nothing

    /// Santa comes down a rope now and then (with the Santa decoration on).
    var santaVisits = false {
        didSet {
            guard santaVisits != oldValue else { return }
            nextRopeVisit = santaVisits ? CACurrentMediaTime() + Double.random(in: 150...300, using: &rng) : .infinity
        }
    }

    /// Called when a lasting toy (the drive, the fight, the gingerbread man) starts or stops.
    var onRunningChange: (() -> Void)?
    /// The companion fox, when he is about: he goes for the scarf himself (the snowman's id; false if he
    /// can't now), and is hit by snowballs (true if one hit him).
    var companionHeist: ((Int) -> Bool)?
    var companionHit: ((SIMD2<Double>) -> Bool)?

    private let settled: SettledSnow
    private let toys: ToySystem
    private var screens: [NSScreen] = []
    private var snapshot = WindowSnapshot.empty
    private var lastStep: CFTimeInterval = 0
    private var rng = SplitMix64(seed: UInt64.random(in: 0...UInt64.max))

    // Pointer.
    private var pointer = SIMD2<Double>.zero
    private var pointerVelocity = SIMD2<Double>.zero
    private var lastMove: CFTimeInterval = 0
    private var lastThrow: CFTimeInterval = 0

    // Thrown snowballs and the bits they burst into.
    private var projectiles: [Projectile] = []
    private struct Bit {
        var position: SIMD2<Double>
        var velocity: SIMD2<Double>
        var age: Double = 0
        var life: Double
        var size: Float
        var colour: SIMD4<Float>
        var glow = false
    }
    private var bits: [Bit] = []

    // The fox.
    private var fox: FoxRun?
    private var foxTarget: Int?
    private var nextFox: CFTimeInterval = .infinity
    /// When the fox was called by hand (the shortcut): he comes as soon as there is a snowman.
    private var foxCalledAt: CFTimeInterval?
    /// Snowmen (by bottom ball id) whose scarf the fox has, until when.
    private var scarfGone: [Int: CFTimeInterval] = [:]

    // The snowblower.
    private struct Blower {
        var position: SIMD2<Double>
        var direction: Double
        var scale: Double
        var alpha: Double
    }
    private var blower: Blower?

    // The driven plough.
    struct Drive {
        var x: Double
        var y: Double
        var direction: Double
        var scale: Double
    }
    private(set) var drive: Drive?

    // The gingerbread man.
    private var gingerbread: GingerbreadRun?
    private var gingerbreadBaseY = 0.0
    private static let gingerbreadSize = SIMD2<Double>(56, 70)
    private static let caughtKey = "gingerbreadCaught"

    // The snowball fight.
    private var fightUntil: CFTimeInterval?
    /// Whose turn it is and how many hits each snowman has taken.
    private var fight: SnowballFight?

    // The yeti and the raccoon (docs/COMPANION.md has the tree visits).
    private enum VisitKind { case yeti, thief }
    /// Asked for while the tree was still coming out: starts when it stands, or soon anyway.
    private var pendingVisit: VisitKind?
    private var pendingUntil: CFTimeInterval = 0
    /// Where a visitor's feet are, and how far he has walked (for the step pictures).
    private struct Body {
        var x: Double
        var y: Double
        var fall = 0.0
        var stride = 0.0
        var pose: String?
        var poseUntil: CFTimeInterval = 0
    }
    private var yeti: YetiRaid?
    private var yetiBody = Body(x: 0, y: 0)
    /// Snowmen the yeti's next ball will break when it lands.
    private var yetiBreaks: Set<Int> = []
    /// What he has picked up, carried on his back: a picture and its height in points.
    private var yetiLoot: [(picture: String, height: Double)] = []
    private var thief: ThiefRaid?
    private var thiefBody = Body(x: 0, y: 0)
    private var thiefTreeX = 0.0
    private var thiefTreeHeight = 170.0
    private var thiefSince: CFTimeInterval = 0
    /// The two snowmen who came to see him off (bottom ball ids), and when the next throws.
    private var helpers: [Int] = []
    private var nextHelperThrow: CFTimeInterval = 0
    private var helperTurn = 0
    /// Snowballs are the size of whoever throws them: the yeti's is the one in his paw in the pictures
    /// (about 55 of his 330 pixels); a snowman's is a bit over a third of its head.
    static let yetiBallRadius = 8.5
    private static func ballRadius(thrownBy stack: Stack) -> Double {
        min(11, max(3, stack.head.radius * 0.4))
    }
    /// Points tall per picture pixel.
    static let yetiScale = 100.0 / 330
    static let thiefScale = 66.0 / 300

    // Away: icicles.
    private var icicleGrowth = 0.0
    private var idleSeconds = 0.0
    private var lastIdleCheck: CFTimeInterval = 0
    private var icicleLayouts: [String: [Icicles.Spot]] = [:]
    /// Settings > Toys > Grow icicles now: full grown until then, whoever is at the Mac.
    private var iciclePreviewUntil: CFTimeInterval = 0

    // Santa on a rope. The rope in each picture runs to its top edge at this fraction of the width.
    private var ropeVisit: RopeVisit?
    private var nextRopeVisit: CFTimeInterval = .infinity
    private static let ropeX: [String: Double] = [
        "santa_rope_down": 0.275, "santa_rope_wave": 0.759, "santa_rope_give": 0.336, "santa_rope_up": 0.345,
    ]
    /// Where the present is in santa_rope_give, as fractions of its width and of its height from the top.
    private static let presentInHand = SIMD2<Double>(0.66, 0.52)

    // The ice rink.
    private var rink: Rink?
    private var rinkWindow: CGWindowID?
    private var rinkRect: CGRect?
    private var rinkAlpha = 0.0
    private var bundleIDs: [pid_t: String] = [:]
    private static let musicApps: Set<String> = ["com.spotify.client", "com.apple.Music"]
    private static let skaterFiles = ["skater_child", "skater_woman", "skater_man", "skater_penguin"]

    init(settled: SettledSnow, toys: ToySystem) {
        self.settled = settled
        self.toys = toys
    }

    func updateScreens() {
        screens = NSScreen.screens
        icicleLayouts.removeAll()
    }

    func update(snapshot: WindowSnapshot) {
        self.snapshot = snapshot
    }

    var isFighting: Bool { fightUntil != nil }
    /// The speed sliders: they apply at once, also to a visit under way.
    var yetiSpeed = 1.0 { didSet { yeti?.speed = yetiSpeed } }
    var thiefSpeed = 1.0 { didSet { thief?.speed = thiefSpeed } }
    var yetiVisiting: Bool { yeti != nil || pendingVisit == .yeti }
    var thiefVisiting: Bool { thief != nil || pendingVisit == .thief }
    var santaOnRope: Bool { ropeVisit != nil }
    var foxVisiting: Bool { fox != nil }

    /// Snowmen on the bottom of the main screen, for the companion fox.
    var snowmenForFox: [Companion.Snowman] {
        let ids = Set(groundSnowmen().map(\.id))
        return snowmanStacks().filter { ids.contains($0.bottom.id) }.map { stack in
            var on: Int?
            if case .surface(let id)? = stack.bottom.support { on = id }
            return Companion.Snowman(id: stack.bottom.id,
                                     ground: SIMD2(stack.bottom.position.x, stack.bottom.position.y - stack.bottom.radius),
                                     radius: stack.bottom.radius, hasScarf: scarf != .none && scarfGone[stack.bottom.id] == nil,
                                     surface: on)
        }
    }

    /// The companion took a snowman's scarf, or let go of it. Should he never let go (turned off, say),
    /// it goes back by itself after five minutes.
    func companionTookScarf(_ id: Int) { scarfGone[id] = CACurrentMediaTime() + 300 }
    func companionGaveScarfBack(_ id: Int) { scarfGone[id] = nil }

    /// Calls the fox now. He comes for a snowman's scarf; with no snowman on the ground, one is
    /// built for him first.
    func sendFox() {
        guard fox == nil else { return }
        let now = CACurrentMediaTime()
        scarfGone.removeAll()
        foxCalledAt = now
        if groundSnowmen().isEmpty { toys.buildSnowman() }
        nextFox = now + 1.5
    }
    var hasGingerbreadMan: Bool { gingerbread != nil }

    /// How many times the gingerbread man has been caught on this Mac.
    var gingerbreadCaught: Int { UserDefaults.standard.integer(forKey: PlaySystem.caughtKey) }

    // MARK: Actions

    /// Drive: the plough appears under the pointer and follows it. Again to park it.
    func toggleDrive() {
        if drive != nil {
            drive = nil
        } else {
            let mouse = NSEvent.mouseLocation
            let at = SIMD2(Double(mouse.x), Double(mouse.y))
            let surface = settled.surface(under: at, slack: 4)
            drive = Drive(x: at.x, y: surface?.y ?? groundTop(at: at.x), direction: 1,
                          scale: (surface?.id ?? -1) < 0 ? 1 : 0.6)
            lastMove = CACurrentMediaTime()
        }
        onRunningChange?()
    }

    /// Santa comes down a rope over the front window (or over the drift) and leaves a present.
    func callSanta() {
        guard ropeVisit == nil, let main = screens.first else { return }
        let frame = main.frame
        let top = Double(main.visibleFrame.maxY)
        var x = Double(frame.minX) + Double(frame.width) * Double.random(in: 0.55...0.75, using: &rng)
        var stop = groundTop(at: x) + RopeVisit.santaHeight + 4
        for (index, window) in snapshot.windows.enumerated() where window.layer == 0 {
            let w = window.frame
            guard w.width >= 300, w.height >= 160, w.midX >= frame.minX, w.midX < frame.maxX,
                  Double(w.maxY) + RopeVisit.santaHeight + 60 < top else { continue }
            let spotX = Double(w.minX) + Double(w.width) * Double.random(in: 0.55...0.8, using: &rng)
            let spot = CGPoint(x: spotX, y: w.maxY + 30)
            if snapshot.windows[..<index].contains(where: { $0.frame.contains(spot) }) { continue }
            x = spotX
            stop = Double(w.maxY) + RopeVisit.santaHeight - 4
            break
        }
        ropeVisit = RopeVisit(x: x, top: top, stop: stop)
        onRunningChange?()
    }

    /// Grows the icicles at once and keeps them for half a minute, then they melt as usual.
    func growIciclesNow() {
        iciclePreviewUntil = CACurrentMediaTime() + 30
        icicleGrowth = 1
    }

    func sendGingerbreadMan() {
        guard gingerbread == nil, let screen = screens.first?.frame else { return }
        gingerbread = GingerbreadRun(minX: Double(screen.minX), maxX: Double(screen.maxX))
        onRunningChange?()
    }

    /// Snowmen throw snowballs at each other by turns, wherever they stand (the ground, the Dock, a
    /// window top), until one has been hit three times and breaks, or a minute has gone. Builds two on
    /// the ground if there are not two already.
    func startFight() {
        if fightUntil != nil {
            endFight()
            return
        }
        let standing = standingSnowmen()
        guard let screen = screens.first?.frame else { return }
        if standing.isEmpty {
            toys.buildSnowman(atFraction: 0.22)
            toys.buildSnowman(atFraction: 0.78)
        } else if standing.count == 1 {
            let x = (standing[0].bottom.position.x - Double(screen.minX)) / Double(screen.width)
            toys.buildSnowman(atFraction: x < 0.5 ? min(0.85, x + 0.5) : max(0.15, x - 0.5))
        }
        let now = CACurrentMediaTime()
        fightUntil = now + 60
        fight = SnowballFight(now: now, rng: &rng)
        onRunningChange?()
    }

    private func endFight() {
        fightUntil = nil
        fight = nil
        onRunningChange?()
    }

    // MARK: Step

    /// Every screen's renderer calls this each frame; only the first call per frame does anything.
    func step(now: CFTimeInterval) {
        let dt = min(now - lastStep, 0.1)
        guard dt > 0.004 else { return }
        lastStep = now

        let mouse = NSEvent.mouseLocation
        let current = SIMD2(Double(mouse.x), Double(mouse.y))
        pointerVelocity = pointerVelocity * 0.35 + (current - pointer) / dt * 0.65
        if current != pointer { lastMove = now }
        pointer = current

        stepAway(now: now)
        stepThrowing(dt: dt, now: now)
        stepFox(dt: dt, now: now)
        stepBlower(dt: dt, now: now)
        stepDrive(dt: dt, now: now)
        stepGingerbread(dt: dt)
        stepFight(now: now)
        stepVisits(dt: dt, now: now)
        stepRink(dt: dt)
        stepRope(dt: dt, now: now)
        if !bits.isEmpty {
            for i in bits.indices {
                bits[i].age += dt
                bits[i].velocity.y -= 700 * dt
                bits[i].velocity.x *= max(0, 1 - 1.2 * dt)
                bits[i].position += bits[i].velocity * dt
            }
            bits.removeAll { $0.age > $0.life }
        }
        settled.flushToyChanges()
    }

    private func burst(at p: SIMD2<Double>, count: Int, colour: SIMD4<Float> = SIMD4(1, 1, 1, 0.95),
                       speed: ClosedRange<Double> = 60...220, glow: Bool = false) {
        for _ in 0..<count {
            let angle = Double.random(in: 0.15...(Double.pi - 0.15), using: &rng)
            let s = Double.random(in: speed, using: &rng)
            bits.append(Bit(position: p, velocity: SIMD2(cos(angle) * s, sin(angle) * s),
                            life: Double.random(in: 0.45...0.9, using: &rng),
                            size: Float.random(in: 2...4.5, using: &rng), colour: colour, glow: glow))
        }
        if bits.count > 400 { bits.removeFirst(bits.count - 400) }
    }

    /// A snowman has just been finished: a sparkle over its head and a puff of snow.
    func celebrateSnowman(head: SIMD2<Double>, radius: Double) {
        burst(at: head + SIMD2(0, radius * 0.7), count: 16, colour: SIMD4(1, 0.9, 0.55, 1), speed: 70...240, glow: true)
        burst(at: head, count: 10, speed: 50...170)
    }

    // MARK: Throwing

    private func stepThrowing(dt: Double, now: CFTimeInterval) {
        if throwEnabled, NSEvent.modifierFlags.contains(.control), now - lastThrow > 0.22,
           let velocity = Throwing.launch(pointerVelocity: pointerVelocity) {
            lastThrow = now
            projectiles.append(Projectile(position: pointer, velocity: velocity, radius: 7, owner: .pointer))
            if projectiles.count > 24 { projectiles.removeFirst() }
        }
        guard !projectiles.isEmpty else { return }
        let surfaces = settled.landingSurfaces
        let stacks = snowmanStacks()
        let floor = (screens.map { Double($0.frame.minY) }.min() ?? 0) - 200
        var kept: [Projectile] = []
        for var p in projectiles {
            let before = p.position
            Throwing.step(&p, dt: dt)
            if p.age > Throwing.maxAge || p.position.y < floor { continue }

            // The companion fox.
            if p.owner == .pointer, let companionHit, companionHit(p.position) {
                burst(at: p.position, count: 16)
                continue
            }
            // The fox.
            if p.owner == .pointer, var run = fox {
                let rect = foxRect(run)
                if Throwing.hits(p, minX: rect.minX, minY: rect.minY, width: rect.width, height: rect.height) {
                    burst(at: p.position, count: 16)
                    if run.hit() == .droppedScarf, let id = foxTarget { scarfGone[id] = nil }
                    fox = run
                    continue
                }
            }
            // The raccoon: the snowmen's balls and yours.
            if p.owner != .visitor, var run = thief, let rect = thiefRect(),
               Throwing.hits(p, minX: rect.minX, minY: rect.minY, width: rect.width, height: rect.height) {
                burst(at: p.position, count: 18)
                // Under the tree he flinches and keeps hold; otherwise he takes it on the head.
                thiefBody.pose = run.hasTree ? "thief_haul_hit" : "thief_hit"
                thiefBody.poseUntil = now + 0.45
                if run.hit() == [.droppedTree] { toys.returnTree() }
                thief = run
                continue
            }
            // The gingerbread man ducks: a hit makes him jump, not stop.
            // Snowmen: a thrown ball bursts on any snowman but the one that threw it.
            var hitSnowman: Stack?
            for stack in stacks {
                if case .snowman(let owner) = p.owner, owner == stack.bottom.id { continue }
                for ball in [stack.bottom, stack.middle, stack.head] {
                    let d = p.position - ball.position
                    if (d.x * d.x + d.y * d.y).squareRoot() < ball.radius + p.radius {
                        hitSnowman = stack
                        break
                    }
                }
                if hitSnowman != nil { break }
            }
            if let stack = hitSnowman {
                burst(at: p.position, count: 14)
                if p.owner == .visitor {
                    // The yeti's second ball breaks it.
                    if yetiBreaks.remove(stack.bottom.id) != nil {
                        toys.breakSnowman(stack.bottom.id)
                        yetiBody.pose = "yeti_laugh"
                        yetiBody.poseUntil = now + 0.9
                    }
                } else {
                    snowmanHit(stack)
                }
                continue
            }
            // Window tops, the Dock and the drift.
            var landed = false
            if p.velocity.y < 0 {
                for surface in surfaces {
                    guard let cell = surface.cell(at: p.position.x) else { continue }
                    let top = surface.y + Double(settled.snowHeight(surface: surface.id, cell: cell) ?? 0) * 0.6
                    if before.y - p.radius >= top - 1, p.position.y - p.radius <= top {
                        burst(at: SIMD2(p.position.x, top + 2), count: 12)
                        landed = true
                        break
                    }
                }
            }
            if !landed { kept.append(p) }
        }
        projectiles = kept
    }

    // MARK: Snowmen

    private struct Stack {
        var bottom: Snowball
        var middle: Snowball
        var head: Snowball
    }

    private func snowmanStacks() -> [Stack] {
        let balls = toys.snowballs.balls
        guard balls.count >= 3 else { return [] }
        var byID: [Int: Snowball] = [:]
        for ball in balls { byID[ball.id] = ball }
        return toys.snowballs.snowmen.compactMap { ids -> Stack? in
            guard let b = byID[ids[0]], let m = byID[ids[1]], let h = byID[ids[2]] else { return nil }
            return Stack(bottom: b, middle: m, head: h)
        }
    }

    /// Snowmen standing on an edge (the ground, the Dock or a window top), not carried or falling.
    private func standingSnowmen() -> [Stack] {
        snowmanStacks().filter { stack in
            if case .surface? = stack.bottom.support { return true }
            return false
        }
    }

    /// Snowmen standing on the bottom of the main screen.
    private func groundSnowmen() -> [(id: Int, x: Double)] {
        guard let screen = screens.first?.frame else { return [] }
        return snowmanStacks().compactMap { stack -> (id: Int, x: Double)? in
            guard case .surface(let id)? = stack.bottom.support, id < 0,
                  Double(screen.minX) <= stack.bottom.position.x, stack.bottom.position.x < Double(screen.maxX) else { return nil }
            return (id: stack.bottom.id, x: stack.bottom.position.x)
        }
    }

    // MARK: The fox

    private func stepFox(dt: Double, now: CFTimeInterval) {
        let men = groundSnowmen()
        let present = Set(men.map(\.id))
        scarfGone = scarfGone.filter { $0.value > now && present.contains($0.key) }
        guard foxEnabled else {
            fox = nil
            nextFox = .infinity
            return
        }
        guard var run = fox else {
            let candidates = men.filter { scarfGone[$0.id] == nil }
            guard !candidates.isEmpty, scarf != .none, let screen = screens.first?.frame else {
                // A snowman built for a called fox takes a moment to land.
                if let called = foxCalledAt, now - called < 10 { return }
                foxCalledAt = nil
                nextFox = .infinity
                return
            }
            if foxCalledAt != nil {
                nextFox = min(nextFox, now + 1.5)
                foxCalledAt = nil
            }
            // The first visit comes a little while after a snowman is built.
            if nextFox == .infinity { nextFox = now + Double.random(in: 20...45, using: &rng) }
            guard now >= nextFox, let target = candidates.randomElement(using: &rng) else { return }
            // The companion goes for it himself; if he can't just now (asleep, say), he tries again soon.
            if let companionHeist {
                nextFox = companionHeist(target.id) ? now + Double.random(in: 150...300, using: &rng) : now + 30
                return
            }
            fox = FoxRun(targetX: target.x, screenMinX: Double(screen.minX), screenMaxX: Double(screen.maxX))
            foxTarget = target.id
            onRunningChange?()
            return
        }
        let targetX = men.first { $0.id == foxTarget }?.x
        let event = run.step(dt: dt, targetX: targetX)
        switch event {
        case .grabbedScarf?:
            if let id = foxTarget { scarfGone[id] = .infinity }
        case .escaped(let withScarf)?:
            // Gets bored of it and gives it back after a couple of minutes.
            if withScarf, let id = foxTarget { scarfGone[id] = now + 120 }
            fox = nil
            foxTarget = nil
            nextFox = now + Double.random(in: 150...300, using: &rng)
            onRunningChange?()
            return
        default:
            break
        }
        fox = run
    }

    private struct FoxLook {
        var file: String
        var height: Double
        var spin: Double
    }

    private func foxLook(_ run: FoxRun) -> FoxLook {
        switch run.phase {
        case .sneaking: return FoxLook(file: "fox_sneak", height: 46, spin: 0)
        case .gloating: return FoxLook(file: "fox_smug", height: 76, spin: 0)
        case .fleeing(let withScarf): return FoxLook(file: withScarf ? "fox_run" : "fox_sneak", height: withScarf ? 52 : 46, spin: 0)
        case .tumbling: return FoxLook(file: "fox_hit", height: 62, spin: run.phaseTime * 7)
        }
    }

    private func foxRect(_ run: FoxRun) -> CGRect {
        let base = groundTop(at: run.x)
        return CGRect(x: run.x - 55, y: base, width: 110, height: 58)
    }

    // MARK: The snowblower

    private func stepBlower(dt: Double, now: CFTimeInterval) {
        let holding = snowblowerEnabled && NSEvent.modifierFlags.contains(.shift) && now - lastMove < 0.5
        if holding, let surface = settled.surface(under: pointer, slack: 8), pointer.y - surface.y < 70 {
            var b = blower ?? Blower(position: SIMD2(pointer.x, surface.y), direction: 1, scale: 1, alpha: 0)
            if pointerVelocity.x > 25 { b.direction = 1 } else if pointerVelocity.x < -25 { b.direction = -1 }
            b.position = SIMD2(pointer.x, surface.y)
            b.scale = surface.id < 0 ? 1 : 0.65
            b.alpha = min(1, b.alpha + dt * 6)
            let reach = 30 * b.scale
            let area = settled.clearSurface(id: surface.id, fromGlobalX: pointer.x - reach, toGlobalX: pointer.x + reach,
                                            fraction: Float(min(1, dt * 7)))
            if area > 0.5 {
                // Out of the chute, up and forward.
                let chute = b.position + SIMD2(b.direction * 30 * b.scale, 48 * b.scale)
                for _ in 0..<min(5, 1 + Int(area / 25)) {
                    bits.append(Bit(position: chute,
                                    velocity: SIMD2(b.direction * Double.random(in: 90...260, using: &rng),
                                                    Double.random(in: 180...360, using: &rng)),
                                    life: Double.random(in: 0.5...1.0, using: &rng),
                                    size: Float.random(in: 2...4, using: &rng), colour: SIMD4(1, 1, 1, 0.9)))
                }
            }
            blower = b
        } else if var b = blower {
            b.alpha -= dt * 5
            blower = b.alpha > 0 ? b : nil
        }
    }

    // MARK: The driven plough

    private func stepDrive(dt: Double, now: CFTimeInterval) {
        guard var d = drive else { return }
        // Parked and forgotten: put it away.
        if now - lastMove > 40 {
            drive = nil
            onRunningChange?()
            return
        }
        let surface = settled.surface(under: pointer, slack: 4)
        let targetY = surface?.y ?? groundTop(at: pointer.x)
        let targetScale = (surface?.id ?? -1) < 0 ? 1.0 : 0.6
        d.scale += (targetScale - d.scale) * min(1, dt * 6)
        let dx = pointer.x - d.x
        if abs(dx) > 6 { d.direction = dx > 0 ? 1 : -1 }
        d.x += max(-280 * dt, min(280 * dt, dx))
        let dy = targetY - d.y
        d.y += max(-900 * dt, min(900 * dt, dy))
        if let surface, abs(d.y - surface.y) < 3 {
            let half = ToySystem.ploughSize.x / 2 * d.scale
            let area = settled.clearSurface(id: surface.id, fromGlobalX: d.x - half * 0.8 * d.direction, toGlobalX: d.x + half * 1.1 * d.direction)
            if area > 1 {
                let blade = SIMD2(d.x + half * d.direction, d.y + 10 * d.scale)
                for _ in 0..<min(6, 1 + Int(area / 30)) {
                    bits.append(Bit(position: blade,
                                    velocity: SIMD2(d.direction * Double.random(in: 60...200, using: &rng),
                                                    Double.random(in: 80...240, using: &rng)),
                                    life: Double.random(in: 0.4...0.8, using: &rng),
                                    size: Float.random(in: 2.5...5, using: &rng), colour: SIMD4(1, 1, 1, 0.95)))
                }
            }
        }
        drive = d
    }

    // MARK: The gingerbread man

    private func stepGingerbread(dt: Double) {
        guard var man = gingerbread else { return }
        let base = groundTop(at: man.x)
        let event = man.step(dt: dt, pointer: pointer, baseY: base, size: PlaySystem.gingerbreadSize)
        gingerbreadBaseY = base
        switch event {
        case .caught?:
            let centre = SIMD2(man.x, base + man.lift + PlaySystem.gingerbreadSize.y / 2)
            burst(at: centre, count: 26, colour: SIMD4(1, 0.82, 0.35, 1), speed: 80...300, glow: true)
            burst(at: centre, count: 10, colour: SIMD4(0.62, 0.36, 0.16, 1), speed: 40...160)
            UserDefaults.standard.set(gingerbreadCaught + 1, forKey: PlaySystem.caughtKey)
            gingerbread = nil
            onRunningChange?()
            return
        case .left?:
            gingerbread = nil
            onRunningChange?()
            return
        case .touched?:
            burst(at: SIMD2(man.x, base + 20), count: 8, colour: SIMD4(0.62, 0.36, 0.16, 1), speed: 40...140)
        case nil:
            break
        }
        gingerbread = man
    }

    // MARK: The snowball fight

    private func stepFight(now: CFTimeInterval) {
        guard let until = fightUntil, var current = fight else { return }
        if now > until || current.isOver {
            endFight()
            return
        }
        let stacks = standingSnowmen()
        guard let id = current.thrower(among: stacks.map(\.bottom.id), now: now, rng: &rng),
              let stack = stacks.first(where: { $0.bottom.id == id }) else {
            fight = current
            return
        }
        fight = current
        // At the nearest other snowman, wherever it stands.
        guard let other = stacks.filter({ $0.bottom.id != id }).min(by: {
            let a = $0.bottom.position - stack.bottom.position, b = $1.bottom.position - stack.bottom.position
            return a.x * a.x + a.y * a.y < b.x * b.x + b.y * b.y
        }) else { return }
        let side: Double = other.bottom.position.x > stack.bottom.position.x ? 1 : -1
        let r = stack.middle.radius
        let hand = stack.middle.position + SIMD2(side * r * 2.0, r * 1.0)
        // Mostly on target; now and then wide or short.
        let wide = Double.random(in: 0..<1, using: &rng) < 0.25
        let spread = wide ? other.middle.radius * 2.6 : 6
        let aimAt = [other.head, other.middle].randomElement(using: &rng)!.position
            + SIMD2(Double.random(in: -spread...spread, using: &rng), Double.random(in: -spread...spread, using: &rng))
        let d = aimAt - hand
        let time = min(1.6, max(0.7, 0.55 + (d.x * d.x + d.y * d.y).squareRoot() / 1300))
        projectiles.append(Projectile(position: hand, velocity: Throwing.aim(from: hand, to: aimAt, time: time),
                                      radius: PlaySystem.ballRadius(thrownBy: stack), owner: .snowman(id)))
    }

    /// A snowball hit this snowman. In a fight, the third hit breaks it into snow, which settles on
    /// whatever it stands on; the one left standing gives a little cheer.
    private func snowmanHit(_ stack: Stack) {
        guard var current = fight else { return }
        let fighters = standingSnowmen().map(\.bottom.id)
        let breaks = current.hit(stack.bottom.id, fighters: fighters)
        fight = current
        guard breaks else { return }
        toys.breakSnowman(stack.bottom.id)
        if let winner = current.winner, let w = standingSnowmen().first(where: { $0.bottom.id == winner }) {
            celebrateSnowman(head: w.head.position, radius: w.head.radius)
        }
    }

    // MARK: The yeti and the raccoon

    /// The yeti comes: he breaks each snowman (missing once first) and fells the tree, then vanishes.
    func sendYeti() {
        // Pressed again while he's here: he goes at once.
        if yeti != nil {
            burst(at: SIMD2(yetiBody.x, yetiBody.y + 50), count: 40, speed: 80...300)
            yeti = nil
            yetiBreaks = []
            yetiLoot = []
            onRunningChange?()
            return
        }
        guard pendingVisit == nil else { return }
        pendingVisit = .yeti
        pendingUntil = CACurrentMediaTime() + 2.5
        onRunningChange?()
    }

    /// The raccoon comes for the tree; two snowmen chase him off.
    func sendTreeThief() {
        if let raid = thief {
            if raid.hasTree { toys.returnTree() }
            burst(at: SIMD2(thiefBody.x, thiefBody.y + 30), count: 30, speed: 80...260)
            thief = nil
            onRunningChange?()
            return
        }
        guard pendingVisit == nil else { return }
        pendingVisit = .thief
        pendingUntil = CACurrentMediaTime() + 2.5
        onRunningChange?()
    }

    /// Where a visitor sets off from: the edge of the screen nearer the tree on the ground, or the far end
    /// of the tree's window, where he pops up.
    private func entrance(for spot: (base: SIMD2<Double>, height: Double, host: CGWindowID?)?) -> (x: Double, y: Double, popsUp: Bool)? {
        if let spot, let id = spot.host, let window = snapshot.windows.first(where: { $0.id == id }) {
            let frame = window.frame
            let left = spot.base.x - Double(frame.minX), right = Double(frame.maxX) - spot.base.x
            return (left > right ? Double(frame.minX) + 40 : Double(frame.maxX) - 40, spot.base.y, true)
        }
        guard let screen = (spot.flatMap { s in screens.first { Double($0.frame.minX) <= s.base.x && s.base.x < Double($0.frame.maxX) } }
                            ?? screens.first)?.frame else { return nil }
        let target = spot?.base.x ?? Double(screen.midX)
        let x = target < Double(screen.midX) ? Double(screen.minX) - 60 : Double(screen.maxX) + 60
        return (x, groundTop(at: min(max(x, Double(screen.minX) + 1), Double(screen.maxX) - 1)), false)
    }

    private func stepVisits(dt: Double, now: CFTimeInterval) {
        if let kind = pendingVisit, toys.treeSpot != nil || now > pendingUntil {
            pendingVisit = nil
            let spot = toys.treeSpot
            if let start = entrance(for: spot) {
                switch kind {
                case .yeti:
                    let near = spot?.base.x ?? start.x
                    let screen = (screens.first { Double($0.frame.minX) <= near && near < Double($0.frame.maxX) } ?? screens.first)?.frame ?? .zero
                    yeti = YetiRaid(x: start.x, screenMinX: Double(screen.minX), screenMaxX: Double(screen.maxX))
                    yeti?.speed = yetiSpeed
                    yetiBody = Body(x: start.x, y: start.y)
                    yetiBreaks = []
                    yetiLoot = []
                    if start.popsUp { burst(at: SIMD2(start.x, start.y + 40), count: 30, speed: 80...260) }
                case .thief:
                    if let spot, let screen = screens.first(where: { Double($0.frame.minX) <= spot.base.x && spot.base.x < Double($0.frame.maxX) })?.frame {
                        thief = ThiefRaid(x: start.x, screenMinX: Double(screen.minX), screenMaxX: Double(screen.maxX))
                        thief?.speed = thiefSpeed
                        thiefBody = Body(x: start.x, y: start.y)
                        thiefTreeX = spot.base.x
                        thiefTreeHeight = spot.height
                        thiefSince = now
                        helpers = []
                        if start.popsUp { burst(at: SIMD2(start.x, start.y + 30), count: 24, speed: 80...240) }
                    }
                }
            }
            onRunningChange?()
        }
        stepYeti(dt: dt, now: now)
        stepThief(dt: dt, now: now)
    }

    /// Keeps a visitor's feet on whatever is under him; off the end of a window he drops.
    private func settle(_ body: inout Body, dt: Double) {
        let top = toys.floorTop(x: body.x, below: body.y + 30)
        if top < body.y - 1 {
            body.fall -= 1600 * dt
            body.y = max(top, body.y + body.fall * dt)
        } else {
            body.y = top
            body.fall = 0
        }
    }

    private func stepYeti(dt: Double, now: CFTimeInterval) {
        guard var raid = yeti else { return }
        let snowmen = standingSnowmen().filter { !yetiBreaks.contains($0.bottom.id) }
        var treeX: Double?
        if let spot = toys.treeSpot, abs(spot.base.y - yetiBody.y) < 30 { treeX = spot.base.x }
        let before = raid.x
        var loot: [(id: Int, x: Double)] = []
        if case .looting = raid.phase { loot = toys.loot(near: yetiBody.x, floorY: yetiBody.y, reach: 420) }
        let events = raid.step(dt: dt, now: now, snowmen: snowmen.map { (id: $0.bottom.id, x: $0.bottom.position.x) }, treeX: treeX,
                               loot: loot)
        yetiBody.x = raid.x
        yetiBody.stride += abs(raid.x - before)
        settle(&yetiBody, dt: dt)
        let facing = raid.facing
        for event in events {
            switch event {
            case .throwAt(let id, let hits):
                guard let stack = snowmen.first(where: { $0.bottom.id == id }) else { break }
                let hand = SIMD2(yetiBody.x + facing * 26, yetiBody.y + 84)
                // The first sails over its head; the second goes home.
                let target = hits ? stack.middle.position
                    : stack.head.position + SIMD2(facing * stack.head.radius * 2, stack.head.radius * 2.5 + 34)
                let d = target - hand
                let time = min(1.3, max(0.55, 0.5 + (d.x * d.x + d.y * d.y).squareRoot() / 1300))
                // The size of the one in his paw in the pictures.
                projectiles.append(Projectile(position: hand, velocity: Throwing.aim(from: hand, to: target, time: time),
                                              radius: PlaySystem.yetiBallRadius, owner: .visitor))
                if hits { yetiBreaks.insert(id) }
                yetiBody.pose = "yeti_throw"
                yetiBody.poseUntil = now + 0.35
            case .chop(_, let fells):
                yetiBody.pose = "yeti_chop"
                yetiBody.poseUntil = now + 0.3
                if let spot = toys.treeSpot {
                    let cut = SIMD2(spot.base.x - facing * 8, spot.base.y + spot.height * 0.08)
                    burst(at: cut, count: 10, colour: SIMD4(0.62, 0.42, 0.22, 1), speed: 60...200)
                    burst(at: cut + SIMD2(0, spot.height * 0.5), count: 8, speed: 40...140)
                    toys.knockTree(facing * 1.6)
                }
                if fells {
                    toys.fellTree(direction: facing)
                    yetiLootStride = yetiBody.stride
                }
            case .pickUp(let id):
                if let item = toys.takeLoot(id) {
                    yetiLoot.append(item)
                    burst(at: SIMD2(yetiBody.x + facing * 10, yetiBody.y + 10), count: 8, colour: SIMD4(1, 0.9, 0.55, 1),
                          speed: 40...140, glow: true)
                }
            case .escaped:
                yetiLoot = []
            case .vanish:
                let middle = SIMD2(yetiBody.x, yetiBody.y + 50)
                burst(at: middle, count: 44, speed: 80...300)
                burst(at: middle, count: 14, colour: SIMD4(0.75, 0.88, 1, 1), speed: 60...220, glow: true)
            }
        }
        yeti = raid.isGone ? nil : raid
        if raid.isGone {
            yetiBreaks = []
            yetiLoot = []
            onRunningChange?()
        }
    }

    private func stepThief(dt: Double, now: CFTimeInterval) {
        guard var raid = thief else { return }
        let before = raid.x
        let events = raid.step(dt: dt, now: now, treeX: thiefTreeX)
        thiefBody.x = raid.x
        thiefBody.stride += abs(raid.x - before)
        settle(&thiefBody, dt: dt)
        for event in events {
            switch event {
            case .grabbed:
                // Two snowmen pop up, one ahead of him and one by the tree's place.
                let screen = screens.first { Double($0.frame.minX) <= raid.x && raid.x < Double($0.frame.maxX) }?.frame
                    ?? screens.first?.frame ?? .zero
                let ahead = min(max(raid.x + raid.facing * 260, Double(screen.minX) + 60), Double(screen.maxX) - 60)
                let behind = min(max(thiefTreeX - raid.facing * 150, Double(screen.minX) + 60), Double(screen.maxX) - 60)
                helpers = [ahead, behind].map { x in
                    burst(at: SIMD2(x, thiefBody.y + 60), count: 16, colour: SIMD4(1, 0.9, 0.55, 1), speed: 60...200, glow: true)
                    return toys.buildSnowman(atX: x, above: thiefBody.y + 20, size: 0.75)
                }
                nextHelperThrow = now + 1.4
                thiefBody.pose = "thief_startled"
                thiefBody.poseUntil = now + 0.6
            case .droppedTree:
                toys.returnTree()
            case .gone:
                break
            }
        }
        if raid.hasTree {
            // Over his shoulder, leaning back the way he came.
            let tilt = -raid.facing * 0.95
            let height = thiefTreeHeight
            let width = height * ToySystem.treeAspect
            // In his raised fists: those of the pose he is in, or the first hauling pose's.
            let pose = RaidArt.picture(thiefPicture(raid, now: now))
            let haul = RaidArt.picture("thief_haul1")
            let grip = pose.grip ?? haul.grip ?? SIMD2(0.9, 0.95)
            let frame = pose.grip != nil ? pose : haul
            let size = frame.size * PlaySystem.thiefScale
            let paws = SIMD2(thiefBody.x + (grip.x - frame.anchor.x) * size.x * raid.facing, thiefBody.y + grip.y * size.y)
            // Held by the trunk, just above the stand.
            let offset = ToySprites.treePoint(SIMD2(0.5, 0.1), base: .zero, size: SIMD2(Float(width), Float(height)), tilt: Float(tilt))
            toys.carryTree(base: paws - SIMD2(Double(offset.x), Double(offset.y)), tilt: tilt)
            // The snowmen pelt him, taking turns.
            let standing = standingSnowmen().filter { helpers.contains($0.bottom.id) }
            if now >= nextHelperThrow, !standing.isEmpty {
                let stack = standing[helperTurn % standing.count]
                helperTurn += 1
                nextHelperThrow = now + 1.0
                let side: Double = raid.x > stack.bottom.position.x ? 1 : -1
                let hand = stack.middle.position + SIMD2(side * stack.middle.radius * 2, stack.middle.radius)
                let target0 = SIMD2(raid.x, thiefBody.y + 40)
                let d = target0 - hand
                let time = min(1.2, max(0.5, 0.45 + (d.x * d.x + d.y * d.y).squareRoot() / 1300))
                let target = target0 + SIMD2(raid.facing * raid.currentSpeed * time, 0)
                projectiles.append(Projectile(position: hand, velocity: Throwing.aim(from: hand, to: target, time: time),
                                              radius: PlaySystem.ballRadius(thrownBy: stack), owner: .snowman(stack.bottom.id)))
            }
            // If nothing gets him, he gives up the tree anyway.
            if now - thiefSince > 30 {
                for _ in 0..<ThiefRaid.hitsToDrop where raid.hit() == [.droppedTree] { toys.returnTree() }
            }
        } else if case .grabbing = raid.phase {
            toys.knockTree(sin(now * 18) * 6 * dt)
        }
        thief = raid.phase == .gone ? nil : raid
        if raid.phase == .gone { onRunningChange?() }
    }

    /// The raccoon's body, for snowballs to hit.
    private func thiefRect() -> CGRect? {
        guard thief != nil else { return nil }
        let h = PlaySystem.thiefScale * 300
        return CGRect(x: thiefBody.x - h * 0.4, y: thiefBody.y, width: h * 0.8, height: h)
    }

    private func yetiPicture(_ raid: YetiRaid, now: CFTimeInterval) -> String {
        if now < yetiBody.poseUntil, let pose = yetiBody.pose { return pose }
        switch raid.phase {
        case .walking: return Int(yetiBody.stride / 24) % 2 == 0 ? "yeti_walk1" : "yeti_walk2"
        case .throwing: return "yeti_windup"
        case .chopping: return "yeti_axe_up"
        case .lingering(let until): return until - now < 0.45 ? "yeti_startled" : "yeti_smug"
        case .looting: return raid.carried == 0 && yetiBody.stride == yetiLootStride ? "yeti_laugh"
            : Int(yetiBody.stride / 24) % 2 == 0 ? "yeti_sack_walk1" : "yeti_sack_walk2"
        // Down for it, then into the sack.
        case .pickingUp(let until): return until - now > YetiRaid.pickSeconds / 2 ? "yeti_stoop" : "yeti_stash"
        case .gloating: return "yeti_sack_gloat"
        case .running: return Int(yetiBody.stride / 34) % 2 == 0 ? "yeti_sack_run1" : "yeti_sack_run2"
        case .gone: return "yeti_smug"
        }
    }

    /// How far he had walked when the tree came down (he looks pleased until he sets off for the loot).
    private var yetiLootStride = -1.0

    private func thiefPicture(_ raid: ThiefRaid, now: CFTimeInterval) -> String {
        if now < thiefBody.poseUntil, let pose = thiefBody.pose { return pose }
        switch raid.phase {
        case .sneaking: return Int(thiefBody.stride / 18) % 2 == 0 ? "thief_tiptoe1" : "thief_tiptoe2"
        // A pleased look at the tree first, then a tug.
        case .grabbing(let until): return until - now > ThiefRaid.grabSeconds - 0.35 ? "thief_smug" : "thief_tug"
        case .carrying: return ["thief_haul1", "thief_haul3", "thief_haul2", "thief_haul3"][Int(thiefBody.stride / 12) % 4]
        case .fleeing, .gone: return Int(thiefBody.stride / 30) % 2 == 0 ? "thief_run1" : "thief_run2"
        }
    }

    /// One visitor's picture standing at `feet`, facing right in the art, flipped for left.
    private func appendVisitor(_ name: String, feet: SIMD2<Float>, facing: Double, scale: Double, bob: Float,
                               textures: TextureLibrary, into sprites: SpriteBatch) {
        guard let texture = textures.texture(named: name) else { return }
        let pic = RaidArt.picture(name)
        let size = SIMD2(Float(pic.size.x * scale), Float(pic.size.y * scale))
        let dx = Float(0.5 - pic.anchor.x) * size.x * Float(facing)
        sprites.add(SpriteInstance(center: SIMD2(feet.x, feet.y + 2), size: SIMD2(size.x * 0.6, 8), mode: .shadow,
                                   color: SIMD4(0, 0, 0, 0.35)))
        var sprite = SpriteInstance(center: SIMD2(feet.x + dx, feet.y + size.y / 2 + bob), size: size, mode: .texture)
        if facing < 0 { sprite.flipX() }
        sprites.add(sprite, texture: texture)
    }

    // MARK: Away

    private func stepAway(now: CFTimeInterval) {
        guard now - lastIdleCheck >= 1 else { return }
        let elapsed = min(now - lastIdleCheck, 5)
        lastIdleCheck = now
        guard iciclesEnabled || now < iciclePreviewUntil else {
            icicleGrowth = 0
            settled.rateBoost = 1
            return
        }
        idleSeconds = PlaySystem.secondsIdle()
        if now < iciclePreviewUntil {
            icicleGrowth = 1
            idleSeconds = Icicles.startAfter
        } else {
            icicleGrowth = Icicles.step(growth: icicleGrowth, idleSeconds: idleSeconds, dt: elapsed)
        }
        // While nobody is here, the snow settles faster too.
        settled.rateBoost = idleSeconds >= Icicles.startAfter ? 2.5 : 1
    }

    /// Seconds since the last keyboard, mouse or trackpad input. No permission needed.
    static func secondsIdle() -> Double {
        let types: [CGEventType] = [.mouseMoved, .keyDown, .leftMouseDown, .rightMouseDown, .scrollWheel,
                                    .flagsChanged, .leftMouseDragged, .otherMouseDown]
        return types.map { CGEventSource.secondsSinceLastEventType(.combinedSessionState, eventType: $0) }.min() ?? 0
    }

    // MARK: Santa on a rope

    private func ropeFile(_ phase: RopeVisit.Phase) -> String {
        switch phase {
        case .waving: return "santa_rope_wave"
        case .giving: return "santa_rope_give"
        case .climbingUp: return "santa_rope_up"
        default: return "santa_rope_down"
        }
    }

    private func stepRope(dt: Double, now: CFTimeInterval) {
        if ropeVisit == nil, now >= nextRopeVisit {
            nextRopeVisit = now + Double.random(in: 420...900, using: &rng)
            callSanta()
        }
        guard var visit = ropeVisit else { return }
        if visit.step(dt: dt) == .releasePresent, let top = visit.santaTop {
            // Let go of the present where it is in his hand.
            let h = RopeVisit.santaHeight
            let w = h * 146 / 420
            let hand = PlaySystem.presentInHand
            let ropeX = PlaySystem.ropeX["santa_rope_give"] ?? 0.5
            toys.dropPresent(at: SIMD2(visit.x + (hand.x - ropeX) * w, top - hand.y * h - ToySystem.presentHeight / 2))
        }
        if visit.phase == .done {
            ropeVisit = nil
            onRunningChange?()
        } else {
            ropeVisit = visit
        }
    }

    // MARK: The ice rink

    private func bundleID(_ pid: pid_t) -> String? {
        if let cached = bundleIDs[pid] { return cached }
        let id = NSRunningApplication(processIdentifier: pid)?.bundleIdentifier ?? ""
        bundleIDs[pid] = id
        return id
    }

    private func stepRink(dt: Double) {
        var found: (window: TrackedWindow, rect: CGRect)?
        if iceRinkEnabled && !behindWindows {
            let windows = snapshot.windows
            for (index, window) in windows.enumerated() where window.layer == 0 {
                guard let id = bundleID(window.pid), PlaySystem.musicApps.contains(id),
                      window.frame.width >= 320, window.frame.height >= 220 else { continue }
                let frame = window.frame
                let height = min(120, frame.height * 0.3)
                let rect = CGRect(x: frame.minX + 6, y: frame.minY + 6, width: frame.width - 12, height: height)
                if windows[..<index].contains(where: { $0.frame.intersects(rect) }) { continue }
                found = (window, rect)
                break
            }
        }
        guard let found else {
            rinkAlpha = max(0, rinkAlpha - dt * 1.5)
            if rinkAlpha == 0 { rink = nil; rinkWindow = nil; rinkRect = nil }
            return
        }
        if rinkWindow != found.window.id || rink == nil {
            rinkWindow = found.window.id
            rink = Rink(width: Double(found.rect.width), kinds: PlaySystem.skaterFiles.count,
                        seed: UInt64(found.window.id) &* 0x5EA7)
            rinkAlpha = 0
        }
        rinkRect = found.rect
        // Freezing over takes a couple of seconds.
        rinkAlpha = min(1, rinkAlpha + dt * 0.5)
        let rect = found.rect
        let skaterHeight = Double(rect.height) * 0.75
        var pointerX: Double?
        if pointer.y >= Double(rect.minY), pointer.y <= Double(rect.minY) + skaterHeight + 20,
           pointer.x >= Double(rect.minX), pointer.x <= Double(rect.maxX) {
            pointerX = pointer.x - Double(rect.minX)
        }
        rink?.step(dt: dt, width: Double(rect.width), pointerX: pointerX, pointerVelocityX: pointerVelocity.x,
                   skaterWidth: skaterHeight * 0.6)
    }

    // MARK: Helpers

    /// The top of the drift at a global x (where things on the ground stand).
    private func groundTop(at x: Double) -> Double {
        let screen = screens.first { Double($0.frame.minX) <= x && x < Double($0.frame.maxX) } ?? screens.first
        let minY = Double(screen?.frame.minY ?? 0)
        return minY + (settled.groundHeight(atGlobalX: x) ?? 0) * 0.6
    }

    // MARK: Drawing

    /// Adds this screen's sprites. `screen` is the screen's frame in global coordinates.
    func appendSprites(into sprites: SpriteBatch, screen: CGRect, now: CFTimeInterval, textures: TextureLibrary) {
        let origin = SIMD2(Double(screen.minX), Double(screen.minY))
        func local(_ p: SIMD2<Double>) -> SIMD2<Float> { SIMD2(Float(p.x - origin.x), Float(p.y - origin.y)) }
        func size(_ texture: MTLTexture, height: Double) -> SIMD2<Float> {
            SIMD2(Float(height) * Float(texture.width) / Float(texture.height), Float(height))
        }

        appendRink(screen: screen, now: now, textures: textures, local: local, into: sprites)
        appendRope(now: now, textures: textures, local: local, into: sprites)
        appendIcicles(screen: screen, now: now, textures: textures, local: local, into: sprites)
        appendClothes(now: now, textures: textures, local: local, into: sprites)

        if let man = gingerbread,
           let texture = textures.texture(named: man.leap != nil ? "gingerbread_leap" : "gingerbread_run") {
            let s = size(texture, height: PlaySystem.gingerbreadSize.y)
            let base = local(SIMD2(man.x, gingerbreadBaseY + man.lift))
            let gait: Float = man.leap == nil ? Float(sin(now * 16)) : 0
            sprites.add(SpriteInstance(center: SIMD2(base.x, local(SIMD2(man.x, gingerbreadBaseY)).y + 2),
                                       size: SIMD2(s.x * 0.8, 6), mode: .shadow, color: SIMD4(0, 0, 0, 0.35)))
            var sprite = SpriteInstance(center: SIMD2(base.x, base.y + s.y / 2 + abs(gait) * 3), size: s, mode: .texture,
                                        rotation: gait * 0.1 * Float(man.direction))
            if man.direction < 0 { sprite.flipX() }
            sprites.add(sprite, texture: texture)
        }

        if let run = fox {
            let look = foxLook(run)
            if let texture = textures.texture(named: look.file) {
                let s = size(texture, height: look.height)
                let groundY = groundTop(at: run.x)
                let moving: Bool
                switch run.phase {
                case .sneaking, .fleeing: moving = true
                default: moving = false
                }
                let bob = moving ? Float(abs(sin(now * (run.phase == .sneaking ? 14 : 18)))) * 2.5 : 0
                let base = local(SIMD2(run.x, groundY))
                sprites.add(SpriteInstance(center: SIMD2(base.x, base.y + 2), size: SIMD2(s.x * 0.85, 7), mode: .shadow,
                                           color: SIMD4(0, 0, 0, 0.35)))
                var sprite = SpriteInstance(center: SIMD2(base.x, base.y + s.y / 2 + bob), size: s, mode: .texture,
                                            rotation: Float(look.spin) * Float(-run.direction))
                if run.direction < 0 { sprite.flipX() }
                sprites.add(sprite, texture: texture)
            }
        }

        if let raid = yeti {
            let running = raid.phase == .running
            let moving = raid.phase == .walking || raid.phase == .looting || running
            let bob: Float = moving ? Float(abs(sin(yetiBody.stride / (running ? 34 : 24) * .pi))) * (running ? 6 : 3) : 0
            // The loot goes in his sack (it is in the pictures).
            appendVisitor(yetiPicture(raid, now: now), feet: local(SIMD2(yetiBody.x, yetiBody.y)), facing: raid.facing,
                          scale: PlaySystem.yetiScale, bob: bob, textures: textures, into: sprites)
        }
        if let raid = thief {
            appendVisitor(thiefPicture(raid, now: now), feet: local(SIMD2(thiefBody.x, thiefBody.y)), facing: raid.facing,
                          scale: PlaySystem.thiefScale, bob: 0, textures: textures, into: sprites)
        }

        if let d = drive, let texture = textures.texture(named: "plough") ?? ProceduralArt.plough(textures) {
            let s = SIMD2(Float(ToySystem.ploughSize.x * d.scale), Float(ToySystem.ploughSize.y * d.scale))
            let base = local(SIMD2(d.x, d.y))
            let bounce = Float(sin(now * 19) * 0.6)
            sprites.add(SpriteInstance(center: SIMD2(base.x, base.y + 3), size: SIMD2(s.x * 0.95, 10 * Float(d.scale)),
                                       mode: .shadow, color: SIMD4(0, 0, 0, 0.45)))
            var sprite = SpriteInstance(center: SIMD2(base.x, base.y + s.y / 2 + bounce), size: s, mode: .texture)
            if d.direction < 0 { sprite.flipX() }
            sprites.add(sprite, texture: texture)
            let flash = Float(max(0, sin(now * 6)))
            sprites.add(SpriteInstance(center: SIMD2(base.x - s.x * 0.31 * Float(d.direction), base.y + s.y * 0.96 + bounce),
                                       size: SIMD2(repeating: 46 * Float(d.scale)), mode: .glow,
                                       color: SIMD4(1, 0.62, 0.1, 0.9 * flash)))
        }

        if let b = blower, let texture = textures.texture(named: "snowblower") {
            let s = size(texture, height: 70 * b.scale)
            let base = local(b.position)
            let shake = Float(sin(now * 40)) * 0.8
            // The picture's machine sits in its left part; its spray goes off to the right.
            var sprite = SpriteInstance(center: SIMD2(base.x + s.x * 0.18 * Float(b.direction), base.y + s.y / 2 + shake),
                                        size: s, mode: .texture, color: SIMD4(1, 1, 1, Float(b.alpha)))
            if b.direction < 0 { sprite.flipX() }
            sprites.add(sprite, texture: texture)
        }

        for p in projectiles {
            sprites.add(SpriteInstance(center: local(p.position), size: SIMD2(repeating: Float(p.radius * 2)), mode: .snowBall,
                                       p2: Float(p.age * 9), p3: 0.37))
        }
        for bit in bits {
            let fade = Float(max(0, 1 - bit.age / bit.life))
            let c = bit.colour
            if bit.glow {
                sprites.add(SpriteInstance(center: local(bit.position), size: SIMD2(repeating: bit.size * 4), mode: .glow,
                                           color: SIMD4(c.x, c.y, c.z, c.w * fade * 0.7)))
            }
            sprites.add(SpriteInstance(center: local(bit.position), size: SIMD2(repeating: bit.size), mode: .disc,
                                       color: SIMD4(c.x, c.y, c.z, c.w * fade)))
        }
    }

    /// Scarf, hat and what each snowman holds, drawn after every ball.
    private func appendClothes(now: CFTimeInterval, textures: TextureLibrary, local: (SIMD2<Double>) -> SIMD2<Float>,
                               into sprites: SpriteBatch) {
        let stacks = snowmanStacks()
        guard !stacks.isEmpty else { return }
        let hatTexture = hat ? textures.texture(named: "hat") : nil
        let scarfTexture = scarf.file.flatMap { textures.texture(named: $0) }
        let heldTexture = holding.file.flatMap { textures.texture(named: $0) }
        for stack in stacks {
            let centre = local(stack.head.position)
            let r = Float(stack.head.radius)
            let wearing = scarfGone[stack.bottom.id] == nil ? scarfTexture : nil
            let appear = toys.snowmanAppear([stack.bottom.id, stack.middle.id, stack.head.id], now: now)
            ToySprites.appendSnowmanClothes(centre: centre, radius: r, hat: hatTexture, scarf: wearing, appear: appear,
                                            into: sprites)
            guard let held = heldTexture, appear > 0.02 else { continue }
            // In the right hand: the end of the right stick arm.
            let m = local(stack.middle.position)
            let rm = Float(stack.middle.radius) * appear
            let hand = m + SIMD2(Float(stack.middle.radius) * 0.8, Float(stack.middle.radius) * 0.25)
                + SIMD2(rm * 1.3, rm * 0.75)
            let aspect = Float(held.width) / Float(held.height)
            switch holding {
            case .broom:
                let h = rm * 2.8
                sprites.add(SpriteInstance(center: hand + SIMD2(rm * 0.1, -h * 0.12), size: SIMD2(h * aspect, h),
                                           mode: .texture, rotation: -0.22), texture: held)
            case .cocoa:
                let h = rm * 0.85
                sprites.add(SpriteInstance(center: hand + SIMD2(0, h * 0.35), size: SIMD2(h * aspect, h), mode: .texture),
                            texture: held)
            case .robin:
                let h = rm * 0.8
                sprites.add(SpriteInstance(center: hand + SIMD2(-rm * 0.05, h * 0.42), size: SIMD2(h * aspect, h),
                                           mode: .texture), texture: held)
            case .nothing:
                break
            }
        }
    }

    private func appendIcicles(screen: CGRect, now: CFTimeInterval, textures: TextureLibrary,
                               local: (SIMD2<Double>) -> SIMD2<Float>, into sprites: SpriteBatch) {
        guard iciclesEnabled || CACurrentMediaTime() < iciclePreviewUntil, icicleGrowth > 0.002,
              let index = screens.firstIndex(where: { $0.frame == screen }) else { return }
        let ns = screens[index]
        let kinds = (1...3).map { textures.texture(named: "icicles_\($0)") }
        let melting = idleSeconds < Icicles.startAfter

        func hang(edgeMinX: Double, edgeY: Double, width: Double, key: String, maxHeight: Double,
                  skip: (Double) -> Bool) {
            let spots: [Icicles.Spot]
            if let cached = icicleLayouts[key] {
                spots = cached
            } else {
                var hasher = Hasher()
                hasher.combine(key)
                spots = Icicles.layout(width: width, maxHeight: maxHeight, seed: UInt64(bitPattern: Int64(hasher.finalize())))
                icicleLayouts[key] = spots
            }
            for spot in spots {
                let grown = Icicles.size(spot, growth: icicleGrowth)
                guard grown > 0.04, let texture = kinds[spot.kind] else { continue }
                let x = edgeMinX + spot.x
                if skip(x) { continue }
                let h = Float(spot.height * (0.2 + 0.8 * grown))
                let w = h * Float(texture.width) / Float(texture.height)
                let top = local(SIMD2(x, edgeY))
                sprites.add(SpriteInstance(center: SIMD2(top.x, top.y - h / 2 + h * 0.1), size: SIMD2(w, h), mode: .texture,
                                           color: SIMD4(1, 1, 1, Float(min(1, grown * 3)))), texture: texture)
                if melting, spot.seed < 0.6 {
                    // Drips from the tip while they melt.
                    let phase = (now * 0.8 + spot.seed * 7).truncatingRemainder(dividingBy: 1)
                    let tip = top.y - h * 0.92
                    let fall = Float(phase * phase * 110)
                    sprites.add(SpriteInstance(center: SIMD2(top.x + w * 0.04, tip - fall), size: SIMD2(2.4, 3.4), mode: .disc,
                                               color: SIMD4(0.85, 0.93, 1, Float(0.85 * (1 - phase)))))
                }
            }
        }

        // Under the menu bar, leaving the notch (and the stockings under it) clear. When an app has this
        // screen full screen the menu bar is hidden, so they hang from the very top of the screen, which is
        // that window's top edge. (visibleFrame keeps the menu bar's room even then.)
        let windows = snapshot.windows
        let frontHere = windows.first { $0.layer == 0 && $0.frame.midX >= screen.minX && $0.frame.midX < screen.maxX }
        let fullScreen = (frontHere.map { PlaySystem.coversScreen($0.frame, screen) } ?? false)
            || ScreenTakeover.hides(ScreenTakeover.menuBar, on: screen, screens: screens.map(\.frame), windows: windows,
                                    dockWindows: ScreenTakeover.expectsDock(ns) && snapshot.timestamp > 0
                                        ? snapshot.dockWindows : nil)
        let notch = ExtrasSystem.notchEdge(of: ns)
        let menuY = fullScreen ? Double(screen.maxY) : Double(ns.visibleFrame.maxY)
        hang(edgeMinX: Double(screen.minX), edgeY: menuY, width: Double(screen.width),
             key: "menu\(index)-\(Int(screen.width))", maxHeight: 64) { x in
            x > notch.minX - 30 && x < notch.maxX + 30
        }

        // Along the top of the front windows on this screen. A window whose top is at the menu bar (zoomed,
        // or full screen) already has the row above.
        var hung = 0
        for (i, window) in windows.enumerated() where window.layer == 0 {
            guard hung < 3 else { break }
            let frame = window.frame
            guard frame.width >= 240, frame.height >= 140, frame.midX >= screen.minX, frame.midX < screen.maxX,
                  frame.maxY < CGFloat(menuY) - 30 else { continue }
            hung += 1
            let front = windows[..<i].map(\.frame)
            hang(edgeMinX: Double(frame.minX), edgeY: Double(frame.maxY), width: Double(frame.width),
                 key: "w\(window.id)-\(Int(frame.width))", maxHeight: 44) { x in
                let point = CGPoint(x: x, y: frame.maxY - 8)
                return front.contains { $0.contains(point) }
            }
        }
    }

    /// True when a window fills the screen: a full-screen app, whose Space hides the menu bar.
    static func coversScreen(_ frame: CGRect, _ screen: CGRect) -> Bool {
        frame.minX <= screen.minX + 1 && frame.maxX >= screen.maxX - 1 &&
            frame.minY <= screen.minY + 1 && frame.maxY >= screen.maxY - 1
    }

    private func appendRope(now: CFTimeInterval, textures: TextureLibrary, local: (SIMD2<Double>) -> SIMD2<Float>,
                            into sprites: SpriteBatch) {
        guard let visit = ropeVisit else { return }
        let rope = SIMD4<Float>(0.62, 0.47, 0.3, 1)
        let shade = SIMD4<Float>(0.42, 0.3, 0.18, 1)
        // A gentle sway while he hangs there.
        let hanging = visit.phase == .waving || visit.phase == .giving
        let sway = hanging ? sin(now * 1.7) * 5 : 0
        func drawRope(to bottom: Double, endX: Double) {
            let a = local(SIMD2(visit.x, visit.top + 4)), b = local(SIMD2(endX, bottom))
            guard a.y - b.y > 0.5 else { return }
            sprites.add(.line(from: a, to: b, width: 4.2, color: shade))
            sprites.add(.line(from: a + SIMD2(-0.7, 0), to: b + SIMD2(-0.7, 0), width: 1.6, color: rope))
        }
        guard let santaTop = visit.santaTop else {
            drawRope(to: visit.ropeEnd, endX: visit.x)
            return
        }
        let file = ropeFile(visit.phase)
        guard let texture = textures.texture(named: file) else {
            drawRope(to: visit.ropeEnd, endX: visit.x)
            return
        }
        let h = RopeVisit.santaHeight
        let w = h * Double(texture.width) / Double(texture.height)
        let climbing = visit.phase == .climbingDown || visit.phase == .climbingUp
        let jiggle = climbing ? abs(sin(now * 7)) * 3 : 0
        let topY = santaTop + jiggle
        let ropeX = visit.x + sway
        drawRope(to: topY - 1, endX: ropeX)
        let centre = local(SIMD2(ropeX + (0.5 - (PlaySystem.ropeX[file] ?? 0.5)) * w, topY - h / 2))
        // The picture turns a little about the rope's top as it sways.
        sprites.add(SpriteInstance(center: centre, size: SIMD2(Float(w), Float(h)), mode: .texture,
                                   rotation: Float(-sway * 0.004)), texture: texture)
    }

    private func appendRink(screen: CGRect, now: CFTimeInterval, textures: TextureLibrary,
                            local: (SIMD2<Double>) -> SIMD2<Float>, into sprites: SpriteBatch) {
        guard rinkAlpha > 0, let rink, let rect = rinkRect, rect.intersects(screen),
              let ice = textures.texture(named: "ice_rink") else { return }
        let alpha = Float(rinkAlpha)
        let corner = local(SIMD2(Double(rect.minX), Double(rect.minY)))
        let width = Float(rect.width), height = Float(rect.height)
        // Tiles of the ice picture, square, the last one cropped.
        var x: Float = 0
        while x < width {
            let w = min(height, width - x)
            sprites.add(SpriteInstance(center: SIMD2(corner.x + x + w / 2, corner.y + height / 2), size: SIMD2(w, height),
                                       mode: .texture, color: SIMD4(1, 1, 1, 0.62 * alpha), uv: SIMD4(0, 0, w / height, 1)),
                        texture: ice)
            x += w
        }
        // A bright frozen edge along the top.
        sprites.add(.line(from: SIMD2(corner.x + 2, corner.y + height), to: SIMD2(corner.x + width - 2, corner.y + height),
                          width: 2, color: SIMD4(0.92, 0.97, 1, 0.75 * alpha)))
        for skater in rink.skaters {
            let file = PlaySystem.skaterFiles[skater.kind % PlaySystem.skaterFiles.count]
            guard let texture = textures.texture(named: file) else { continue }
            let h = height * (file == "skater_penguin" ? 0.42 : 0.75)
            let w = h * Float(texture.width) / Float(texture.height)
            let feet = corner.y + height * 0.18
            let cx = corner.x + Float(skater.x)
            sprites.add(SpriteInstance(center: SIMD2(cx, feet + 1), size: SIMD2(w * 0.8, 5), mode: .shadow,
                                       color: SIMD4(0, 0.05, 0.15, 0.3 * alpha)))
            var sprite = SpriteInstance(center: SIMD2(cx, feet + h / 2), size: SIMD2(w, h), mode: .texture,
                                        color: SIMD4(1, 1, 1, alpha), rotation: Float(sin(skater.phase)) * 0.06)
            if skater.velocity < 0 { sprite.flipX() }
            sprites.add(sprite, texture: texture)
        }
    }
}
