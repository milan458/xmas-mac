import AppKit
import CozyKit
import CoreGraphics
import Metal
import QuartzCore

/// The fox companion (docs/COMPANION.md): a cartoon fox who lives on the desktop. He walks the
/// bottom of the screen, the Dock and the tops of windows, rides a window you move, jumps down when it
/// closes or is flung, keeps off the window you are working in, naps while you type and wanders when
/// you step away. Click him and he laughs; pick him up by the scruff and throw him; stroke him with the
/// pointer and he leans into it. Each season gives him things to do with what is on the desktop: paw
/// prints and dives in the snow, butterflies to chase, leaves to dive into and carry up to a window.
///
/// The mind is `Companion` and the drawing `FoxPuppet` and `FoxRig` (CozyKit); this class feeds them
/// the windows, the pointer, idle time, the season and what lies about, and turns the rig's quads into
/// sprites from `fox_atlas`. Windows come from the same `CGWindowListCopyWindowInfo` snapshot as the
/// snow, the pointer from `NSEvent.mouseLocation`, and presses from the overlay, which takes the pointer
/// only while it is over him: none of them needs a permission.
/// Shared by every screen's renderer; runs on the main thread; positions are global Cocoa coordinates.
final class CompanionSystem {
    var enabled = false {
        didSet {
            guard enabled != oldValue else { return }
            if enabled { start() } else { stop() }
        }
    }
    /// The overlay is under the windows: window tops are hidden, so he keeps to the ground.
    var behindWindows = false
    /// Hidden for a while (the scarf fox is visiting: one fox at a time).
    var stepAside = false
    /// The snowmen, whose scarves he goes after; and the scarf's picture, for when it is in his mouth.
    weak var play: PlaySystem?
    var scarfFile: String?

    /// Seasons mode's season, or winter while it snows in the other modes; nil otherwise.
    var season: Season?
    var snowing = false
    var raining = false
    /// Counts lightning strikes: each new one startles him.
    var thunder = 0
    /// How busy he is (the Fox page): 0.6 calm, 1 normal, 1.5 playful.
    var liveliness = 1.0
    /// His coat and how many tails he has (the Fox page).
    var skin = FoxSkin.ember
    /// What lies about (leaves, butterflies, fireflies) and the campfire.
    weak var extras: ExtrasSystem?
    weak var toys: ToySystem?

    /// The overlay should take the pointer: it is over him, or he is held.
    private(set) var catchesPointer = false
    var onCatchPointer: ((Bool) -> Void)?

    /// Standing height, ears to paws (points).
    static let size = 90.0
    private static var scale: Float { Float(size) / FoxRig.standingHeight }
    /// A window front edge in front of his spot, this high above the edge, hides it.
    private static let standingBand = 34.0

    private let settled: SettledSnow
    private var screens: [CGRect] = []
    private var visibleTops: [CGFloat] = []
    private var snapshot = WindowSnapshot.empty
    private var mind = Companion(size: CompanionSystem.size)
    private var puppet = FoxPuppet(seed: UInt64.random(in: 0...UInt64.max))
    private var lastStep: CFTimeInterval = 0
    private var pointer = SIMD2<Double>.zero
    private var pointerVelocity = SIMD2<Double>.zero
    private var idleSeconds = 0.0
    /// Seconds since the last key press: typing is working, the mouse moving about is not.
    private var typingIdle = 0.0
    private var hour = 12
    private var lastIdleCheck: CFTimeInterval = 0
    /// Fades him in when he arrives and out when he steps aside.
    private var alpha = 0.0
    /// The way he is drawn facing, and how far through turning round to face the other way (0...1):
    /// the rig turns each part in depth (`FoxPose.turn`).
    private var drawnFacing = 1.0
    private var turning = 0.0
    private static let turnTime = 0.42
    /// How far he sits up on the snow under him (points), smoothed.
    private var lift = 0.0
    /// This frame's pieces of the fox, shared by every screen.
    private var quads: [FoxQuad] = []

    // The pointer on him.
    private var pressedAt: SIMD2<Double>?
    private var dragging = false
    private var strokeSign = 0.0
    private var strokeFlips: [CFTimeInterval] = []
    private var pettedUntil: CFTimeInterval = 0

    /// The leaf or petal in his mouth (its picture's index).
    private var carried: Int?
    /// Snow, water or leaf bits thrown up by a dive or a shake.
    private struct Bit {
        var position: SIMD2<Double>
        var velocity: SIMD2<Double>
        var age = 0.0
        var life: Double
        var size: Float
        var colour: SIMD4<Float>
    }
    private var bits: [Bit] = []
    private var rng = SplitMix64(seed: UInt64.random(in: 0...UInt64.max))

    init(settled: SettledSnow) {
        self.settled = settled
    }

    func updateScreens() {
        screens = NSScreen.screens.map(\.frame)
        visibleTops = NSScreen.screens.map(\.visibleFrame.maxY)
    }

    func update(snapshot: WindowSnapshot) {
        self.snapshot = snapshot
    }

    private func start() {
        mind = Companion(size: CompanionSystem.size)
        alpha = 0
        carried = nil
        bits.removeAll()
    }

    private func stop() {
        pressedAt = nil
        dragging = false
        setCatchesPointer(false)
        FoxStatus.shared.update(doing: "Off", asleep: false)
    }

    // MARK: The Fox page

    /// Drops a small snowball a few lengths in front of him (or behind, if he is near the end of his
    /// edge) and sets him playing with it.
    func throwBall() {
        guard enabled, mind.placed, let id = mind.surfaceID,
              let edge = companionSurfaces().first(where: { $0.id == id }),
              let span = edge.span(containing: mind.position.x) else { return }
        let size = CompanionSystem.size
        let ahead = mind.position.x + mind.facing * size * 2.4
        let x = span.contains(ahead - size) && span.contains(ahead + size) ? ahead : mind.position.x - mind.facing * size * 2.4
        guard let ball = toys?.addSnowball(at: SIMD2(x, edge.y + 150), radius: 11) else { return }
        mind.playWith(ball: ball)
    }

    func rollOver() { if enabled { mind.rollOver() } }
    func nap() { if enabled { mind.napNow() } }
    func wake() { if enabled { mind.wake() } }
    func findAgain() { if enabled { mind.findAgain() } }

    // MARK: The pointer

    /// A press on the overlay (it takes presses only while the pointer is over him). True if it is
    /// on him: a click makes him laugh (or wakes him), a drag picks him up.
    func press(at point: CGPoint) -> Bool {
        let p = SIMD2(Double(point.x), Double(point.y))
        guard enabled, alpha > 0.5, mind.contains(p) else { return false }
        pressedAt = p
        dragging = false
        return true
    }

    /// The button came up: a click if it did not move, otherwise he is let go (thrown).
    func release() {
        guard pressedAt != nil else { return }
        if !dragging {
            if mind.isAsleep { mind.poke() } else { puppet.laugh() }
        }
        pressedAt = nil
        dragging = false
    }

    private func setCatchesPointer(_ catches: Bool) {
        guard catches != catchesPointer else { return }
        catchesPointer = catches
        onCatchPointer?(catches)
    }

    /// The pointer stroking back and forth over him: three turns within a second and a half.
    private func trackStroking(now: CFTimeInterval, over: Bool) {
        guard over, pressedAt == nil, abs(pointerVelocity.x) > 70 else {
            if !over { strokeSign = 0 }
            return
        }
        let sign: Double = pointerVelocity.x < 0 ? -1 : 1
        if strokeSign != 0, sign != strokeSign { strokeFlips.append(now) }
        strokeSign = sign
        strokeFlips.removeAll { now - $0 > 1.5 }
        if strokeFlips.count >= 3 { pettedUntil = now + 0.5 }
    }

    // MARK: Step

    /// Every screen's renderer calls this each frame; only the first call per frame does anything.
    func step(now: CFTimeInterval) {
        guard enabled else { return }
        let dt = min(now - lastStep, 0.1)
        guard dt > 0.004 else { return }
        lastStep = now

        let mouse = NSEvent.mouseLocation
        let current = SIMD2(Double(mouse.x), Double(mouse.y))
        pointerVelocity = pointerVelocity * 0.35 + (current - pointer) / dt * 0.65
        pointer = current
        if now - lastIdleCheck >= 1 {
            lastIdleCheck = now
            idleSeconds = PlaySystem.secondsIdle()
            typingIdle = CGEventSource.secondsSinceLastEventType(.combinedSessionState, eventType: .keyDown)
            hour = Calendar.current.component(.hour, from: Date())
            FoxStatus.shared.update(doing: mind.placed ? mind.doing : "On his way", asleep: mind.isAsleep)
        }
        mind.liveliness = liveliness

        // Pressed on him: moving picks him up. Let go if the button came up where the overlay did not see it.
        if let at = pressedAt {
            if NSEvent.pressedMouseButtons & 1 == 0 {
                release()
            } else if !dragging, abs(current.x - at.x) + abs(current.y - at.y) > 5 {
                dragging = true
            }
        }
        let over = alpha > 0.5 && mind.contains(current)
        trackStroking(now: now, over: over)
        setCatchesPointer(!stepAside && (over || pressedAt != nil))

        let surfaces = companionSurfaces()
        let front = behindWindows ? nil : snapshot.windows.first(where: { $0.layer == 0 }).map { Int($0.id) }
        let settled = self.settled, extras = self.extras
        let world = Companion.World(
            season: season, snowing: snowing, raining: raining, thunder: thunder, campfire: toys?.campfireSpot,
            things: extras?.foxThings(now: now) ?? [],
            cover: { id, x in
                var snow = 0.0
                if let s = settled.landingSurfaces.first(where: { $0.id == id }), let cell = s.cell(at: x),
                   let h = settled.snowHeight(surface: id, cell: cell) { snow = Double(h) }
                return (snow: snow, leaves: extras?.fallenLeaves(surface: id, nearGlobalX: x) ?? 0)
            },
            hour: hour,
            balls: toys?.looseSnowballs ?? [],
            snowmen: play?.snowmenForFox ?? [])
        mind.step(dt: dt, input: Companion.Input(surfaces: surfaces, frontWindow: front, pointer: pointer,
                                                 pointerVelocity: pointerVelocity, idleSeconds: idleSeconds,
                                                 typingIdle: typingIdle,
                                                 heldAt: dragging ? current : nil, petting: now < pettedUntil,
                                                 world: world),
                  puppetUp: puppet.isUp)
        handleEvents()

        let scale = Double(CompanionSystem.scale)
        let e = mind.expression
        var drive = FoxPuppet.Drive()
        drive.speed = Float(mind.speed / scale)
        drive.whole = mind.wantsWhole
        drive.crouch = Float(mind.crouch)
        drive.air = Float(mind.air)
        drive.tilt = Float(mind.tilt)
        drive.look = Float(mind.look)
        drive.stride = Float(e.stride)
        drive.bow = Float(e.bow)
        drive.shake = Float(e.shake)
        drive.wag = Float(e.wag)
        drive.swipe = Float(e.swipe)
        drive.belly = Float(mind.belly)
        drive.kick = Float(e.kick)
        drive.mouthOpen = e.mouthOpen
        drive.eyesClosed = e.eyesClosed
        drive.hang = mind.isHeld ? 1 : 0
        drive.hangAngle = Float(mind.swing)
        let a = mind.isHeld ? .zero : mind.acceleration
        drive.acceleration = SIMD2(Float(a.x * mind.facing / scale), Float(-a.y / scale))
        puppet.step(dt: dt, drive: drive)
        pawPrints()

        // Turning round: head first, tails last. In the air or held he just faces the new way. If he
        // changes his mind half way, he turns back.
        if mind.isAirborne || mind.isHeld {
            drawnFacing = mind.facing
            turning = 0
        } else if mind.facing != drawnFacing {
            turning += dt / Self.turnTime
            if turning >= 1 { drawnFacing = mind.facing; turning = 0 }
        } else {
            turning = max(0, turning - dt / Self.turnTime)
        }

        let target = mind.placed && !stepAside ? 1.0 : 0.0
        alpha += (target - alpha).clamped(to: -dt / 0.4...dt / 0.6)
        if stepAside && alpha == 0 { mind = Companion(size: CompanionSystem.size); carried = nil }

        let wanted = mind.isAirborne || mind.isHeld ? 0 : snowLift() - e.sink
        lift += (wanted - lift) * min(1, dt * 8)
        var pose = puppet.pose
        pose.tails = skin.tails
        pose.turn = Float(turning)
        quads = alpha > 0.001 && mind.placed ? FoxRig.quads(pose) : []
        stepBits(dt: dt)
    }

    /// Sends him after a snowman's scarf; false if he can't go now.
    func stealScarf(from snowman: Int) -> Bool {
        guard enabled, !stepAside, mind.placed else { return false }
        return mind.stealScarf(from: snowman)
    }

    /// A snowball thrown by the pointer at this point: true if it hit him (he drops a scarf he has).
    func hit(at p: SIMD2<Double>) -> Bool {
        guard enabled, !stepAside, alpha > 0.5 else { return false }
        let had = mind.scarf
        guard mind.hit(at: p) else { return false }
        if let id = had, mind.scarf == nil { play?.companionGaveScarfBack(id) }
        return true
    }

    /// What the mind did this step that shows around him.
    private func handleEvents() {
        for event in mind.events {
            switch event {
            case .burst(let at, let kind, let direction, let strength):
                burst(at: at, kind: kind, direction: direction, strength: strength)
            case .pickedUp:
                let mouth = mind.position + SIMD2(mind.facing * CompanionSystem.size * 0.5, 0)
                carried = extras?.takeLeaf(near: mouth) ?? Int.random(in: 0..<8, using: &rng)
            case .putDown(_, let at):
                if let kind = carried { extras?.dropLeaf(at: mouthPoint() ?? at, kind: kind) }
                carried = nil
            case .makeBall(let at, let radius):
                toys?.addSnowball(at: at, radius: radius)
            case .bat(let id, let velocity):
                toys?.batSnowball(id, velocity: velocity)
            case .shove(let id, let x, let speed):
                toys?.shoveSnowball(id, toX: x, speed: speed)
            case .cradle(let id, let at):
                toys?.cradleSnowball(id, at: at)
            case .flatten(let surface, let from, let to):
                _ = settled.clearSurface(id: surface, fromGlobalX: min(from, to), toGlobalX: max(from, to), fraction: 0.3)
            case .tookScarf(let id):
                play?.companionTookScarf(id)
            case .gaveScarfBack(let id):
                play?.companionGaveScarfBack(id)
            }
        }
    }

    private func burst(at: SIMD2<Double>, kind: Companion.Burst, direction: Double, strength: Double) {
        switch kind {
        case .leaves:
            extras?.kickLeaves(at: mind.position, direction: direction, strength: 90 + 80 * strength)
            // A few bits of leaf litter too.
            spray(at: at, count: Int(10 * strength), direction: direction, speed: 260 * strength,
                  colour: { SIMD4(0.72, 0.38 + Float.random(in: 0...0.2, using: &$0), 0.12, 1) }, size: 2.4...4)
        case .snow:
            spray(at: at, count: Int(34 * strength), direction: direction, speed: 340 * strength,
                  colour: { _ in SIMD4(1, 1, 1, 1) }, size: 2.2...5.5)
            // A dive digs a little hole in the drift.
            if strength >= 1, let id = mind.surfaceID {
                let x = mind.position.x + mind.facing * CompanionSystem.size * 0.3
                _ = settled.clearSurface(id: id, fromGlobalX: x - 16, toGlobalX: x + 16, fraction: 0.35)
            }
        case .water:
            spray(at: at, count: 26, direction: 0, speed: 230,
                  colour: { _ in SIMD4(0.75, 0.86, 1, 0.85) }, size: 1.6...3)
        }
    }

    private func spray(at: SIMD2<Double>, count: Int, direction: Double, speed: Double,
                       colour: (inout SplitMix64) -> SIMD4<Float>, size: ClosedRange<Float>) {
        guard count > 0 else { return }
        for _ in 0..<count {
            let spread = direction == 0 ? Double.random(in: -1.3...1.3, using: &rng) : Double.random(in: -0.35...0.75, using: &rng)
            let angle = .pi / 2 - spread * (direction == 0 ? 1 : direction)
            let v = SIMD2(cos(angle), sin(angle)) * speed * Double.random(in: 0.45...1, using: &rng)
            bits.append(Bit(position: at + SIMD2(Double.random(in: -10...10, using: &rng), Double.random(in: 0...12, using: &rng)),
                            velocity: v, life: Double.random(in: 0.6...1.1, using: &rng),
                            size: Float.random(in: size, using: &rng), colour: colour(&rng)))
        }
        if bits.count > 300 { bits.removeFirst(bits.count - 300) }
    }

    private func stepBits(dt: Double) {
        guard !bits.isEmpty else { return }
        for i in bits.indices {
            bits[i].age += dt
            bits[i].velocity.y -= 1400 * dt
            bits[i].velocity.x *= exp(-1.5 * dt)
            bits[i].position += bits[i].velocity * dt
        }
        bits.removeAll { $0.age > $0.life }
    }

    /// Walking on snow, each paw that comes down presses a small print into the drift.
    private func pawPrints() {
        guard !puppet.planted.isEmpty, let id = mind.surfaceID, snowLift() > 1.2 else { return }
        let pose = puppet.pose
        let s = Double(CompanionSystem.scale)
        for leg in puppet.planted {
            let x = mind.position.x + mind.facing * Double(FoxRig.plantX(leg, pose)) * s
            _ = settled.clearSurface(id: id, fromGlobalX: x - 2.5, toGlobalX: x + 2.5, fraction: 0.18)
        }
    }

    /// His mouth (global), where a carried leaf hangs.
    private func mouthPoint() -> SIMD2<Double>? {
        guard mind.placed else { return nil }
        let m = FoxRig.mouth(puppet.pose)
        let s = Double(CompanionSystem.scale)
        return SIMD2(mind.position.x + drawnFacing * Double(m.x) * s, mind.position.y + lift - Double(m.y) * s)
    }

    /// The edges he can stand on: the bottom of each screen and the Dock (from the snow's own edges),
    /// and the tops of the windows with what is in front of them taken out.
    private func companionSurfaces() -> [CompanionSurface] {
        var out: [CompanionSurface] = []
        for s in settled.landingSurfaces where s.id < 0 {
            out.append(CompanionSurface(s, isWindow: false))
        }
        guard !behindWindows else { return out }
        let windows = snapshot.windows
        let cellWidth = 4.0
        for (index, w) in windows.enumerated() where w.layer == 0 {
            let f = w.frame
            guard f.width >= CompanionSystem.size * 2.4, f.height >= 60 else { continue }
            // Room above it for him, under the menu bar.
            guard let screen = screens.indices.first(where: { screens[$0].minX <= f.midX && f.midX < screens[$0].maxX }),
                  Double(f.maxY) + CompanionSystem.size * 0.8 <= Double(visibleTops[screen]) else { continue }
            let count = Int(Double(f.width) / cellWidth)
            let runs = EdgeVisibility.visibleCells(edgeMinX: Double(f.minX), edgeY: Double(f.maxY), cellCount: count,
                                                   cellWidth: cellWidth, bandHeight: CompanionSystem.standingBand,
                                                   occluders: windows[..<index].map(\.frame))
            let edge = LandingSurface(id: Int(w.id), minX: Double(f.minX), y: Double(f.maxY), cellWidth: cellWidth,
                                      cellCount: count, visible: runs)
            out.append(CompanionSurface(edge, isWindow: true,
                                        velocity: SIMD2(Double(w.velocity.dx), Double(w.velocity.dy))))
        }
        return out
    }

    /// He stands on the snow, a little sunk into it.
    private func snowLift() -> Double {
        guard let id = mind.surfaceID, let s = settled.landingSurfaces.first(where: { $0.id == id }),
              let cell = s.cell(at: mind.position.x), let h = settled.snowHeight(surface: id, cell: cell) else { return 0 }
        return Double(h) * 0.6
    }

    // MARK: Drawing

    /// Adds this screen's sprites. `screen` is the screen's frame in global coordinates.
    func appendSprites(into sprites: SpriteBatch, screen: CGRect, now: CFTimeInterval, textures: TextureLibrary) {
        guard enabled else { return }
        let origin = SIMD2(Float(screen.minX), Float(screen.minY))
        for bit in bits {
            let fade = Float(max(0, 1 - bit.age / bit.life))
            let p = SIMD2(Float(bit.position.x), Float(bit.position.y)) - origin
            guard p.x > -10, p.y > -10, p.x < Float(screen.width) + 10, p.y < Float(screen.height) + 10 else { continue }
            sprites.add(SpriteInstance(center: p, size: SIMD2(repeating: bit.size * 2), mode: .disc,
                                       color: SIMD4(bit.colour.x, bit.colour.y, bit.colour.z, bit.colour.w * fade * Float(alpha))))
        }
        guard !quads.isEmpty, let atlas = textures.texture(named: skin.atlas) ?? textures.texture(named: "fox_atlas")
        else { return }
        let s = CompanionSystem.scale
        let base = SIMD2(Float(mind.position.x - Double(screen.minX)), Float(mind.position.y + lift - Double(screen.minY)))
        // Only the screens he is on.
        let reach = Float(CompanionSystem.size) * 1.6
        guard base.x > -reach, base.x < Float(screen.width) + reach, base.y > -reach, base.y < Float(screen.height) + reach
        else { return }
        let a = Float(alpha)

        if !mind.isAirborne && !mind.isHeld {
            let width: Float = mind.wantsWhole == .sleep ? 0.95 : 0.8
            sprites.add(SpriteInstance(center: SIMD2(base.x, base.y + 1.5),
                                       size: SIMD2(Float(CompanionSystem.size) * width, 9), mode: .shadow,
                                       color: SIMD4(0, 0, 0, 0.3 * a)))
        }

        let facing: Float = drawnFacing < 0 ? -1 : 1
        let x = facing
        // Held up: the whole fox turns about the scruff (fox pixels from the ground under his middle).
        let swing = mind.isHeld ? Float(mind.swing) : 0
        let scruff = SIMD2<Float>(80, -150)
        let cs = cos(swing), sn = sin(swing)
        func place(_ q: SIMD2<Float>) -> SIMD2<Float> {
            // Fox space (y down) to screen offsets facing right (y up), turned clockwise by the swing.
            var d = SIMD2(q.x - scruff.x, -(q.y - scruff.y))
            if swing != 0 { d = SIMD2(d.x * cs + d.y * sn, -d.x * sn + d.y * cs) }
            let local = SIMD2(scruff.x + d.x, -scruff.y + d.y)
            return SIMD2(base.x + x * local.x * s, base.y + local.y * s)
        }
        let size = SIMD2<Float>(FoxRigData.atlasSize.x, FoxRigData.atlasSize.y)
        for q in quads {
            let uv = SIMD4(q.atlas.x / size.x, q.atlas.y / size.y, (q.atlas.x + q.atlas.z) / size.x, (q.atlas.y + q.atlas.w) / size.y)
            var sprite = SpriteInstance(center: place(q.center), size: SIMD2(abs(q.size.x) * s, q.size.y * s), mode: .texture,
                                        color: SIMD4(1, 1, 1, a), uv: uv, rotation: -(q.rotation + swing) * facing)
            // A part seen from its other side (turning round, or on his back) is drawn mirrored.
            if (facing < 0) != (q.size.x < 0) { sprite.flipX() }
            sprites.add(sprite, texture: atlas)
        }

        // The leaf or petal in his mouth.
        if let kind = carried {
            let names = season == .spring ? (1...4).map { "petal_\($0)" } : (1...8).map { "leaf_\($0)" }
            if let texture = textures.texture(named: names[kind % names.count]) {
                let m = place(FoxRig.mouth(puppet.pose))
                let side: Float = season == .spring ? 16 : 26
                let aspect = Float(texture.width) / Float(texture.height)
                let dims = aspect >= 1 ? SIMD2(side, side / aspect) : SIMD2(side * aspect, side)
                sprites.add(SpriteInstance(center: m + SIMD2(facing * 6, -4), size: dims, mode: .texture,
                                           color: SIMD4(1, 1, 1, a), rotation: -0.9 * facing + Float(sin(now * 3)) * 0.08),
                            texture: texture)
            }
        }

        // A snowman's scarf in his mouth, hanging down and swinging as he goes.
        if mind.scarf != nil, let file = scarfFile, let texture = textures.texture(named: file) {
            let m = place(FoxRig.mouth(puppet.pose))
            let w: Float = 44, h = w * 176 / 320
            let sway = Float(sin(now * 5)) * 0.1 - Float(mind.speed / CompanionSystem.size) * 0.12
            sprites.add(SpriteInstance(center: m + SIMD2(facing * 4, -h * 0.35), size: SIMD2(w, h), mode: .texture,
                                       color: SIMD4(1, 1, 1, a), rotation: (-1.1 + sway) * facing),
                        texture: texture)
        }

        // Head first in a drift or a pile of leaves: a mound over his head.
        if case .buried(_, let cover) = mind.activity {
            let head = base + SIMD2(facing * Float(CompanionSystem.size) * 0.42, 4)
            if cover == .snow {
                for (dx, dy, r) in [(-16, 2, 15), (0, 8, 20), (16, 3, 16), (-6, 16, 13), (10, 14, 12)] as [(Float, Float, Float)] {
                    sprites.add(SpriteInstance(center: head + SIMD2(dx * facing, dy), size: SIMD2(repeating: r * 2), mode: .disc,
                                               color: SIMD4(0.97, 0.98, 1, a)))
                }
            } else {
                for i in 0..<7 {
                    guard let texture = textures.texture(named: "leaf_\(i % 8 + 1)") else { continue }
                    let angle = Float(i) * 0.9
                    let offset = SIMD2(Float(i - 3) * 7 * facing, Float((i * 5) % 9) + 2)
                    sprites.add(SpriteInstance(center: head + offset, size: SIMD2(28, 22), mode: .texture,
                                               color: SIMD4(1, 1, 1, a), rotation: angle), texture: texture)
                }
            }
        }
    }
}

private extension Double {
    func clamped(to range: ClosedRange<Double>) -> Double { Swift.min(Swift.max(self, range.lowerBound), range.upperBound) }
}
