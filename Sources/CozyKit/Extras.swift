import Foundation

/// The advent surprise: one small picture for each day from 1 to 24 December. Picture files are
/// `advent_<name>.png` (docs/assets.md, third batch).
public enum Advent {
    public static let items: [(file: String, title: String)] = [
        ("candycane", "a candy cane"), ("robin", "a robin"), ("mittens", "a pair of mittens"),
        ("gingerbreadman", "a gingerbread man"), ("owl", "a snowy owl"), ("lantern", "a lantern"),
        ("cocoa", "a mug of cocoa"), ("penguin", "a penguin"), ("snowglobe", "a snow globe"),
        ("cookies", "star cookies"), ("fox", "a sleeping fox"), ("wreath", "a wreath"),
        ("teddy", "a teddy bear"), ("gingerbreadhouse", "a gingerbread house"), ("rabbit", "a snow rabbit"),
        ("skates", "ice skates"), ("nutcracker", "a nutcracker"), ("pudding", "a Christmas pudding"),
        ("polarbear", "a polar bear cub"), ("train", "a toy train"), ("bauble", "a bauble"),
        ("rockinghorse", "a rocking horse"), ("presents", "a pile of presents"), ("reindeer", "a reindeer"),
    ]

    /// The item for an advent day (1...24).
    public static func item(day: Int) -> (file: String, title: String)? {
        guard (1...items.count).contains(day) else { return nil }
        return items[day - 1]
    }
}

/// Moving the pointer quickly through falling snow parts the flakes around it. Mirrors the
/// `cursor` push in `snow_vertex`: a flake within `radius` of the pointer is moved straight away
/// from it, most at the centre, scaled by `strength` (0...1, from pointer speed).
public enum CursorPush {
    public static func offset(flake: SIMD2<Float>, cursor: SIMD4<Float>) -> SIMD2<Float> {
        let d = flake - SIMD2(cursor.x, cursor.y)
        let distance = (d.x * d.x + d.y * d.y).squareRoot()
        let radius = cursor.z, strength = cursor.w
        guard strength > 0, radius > 0, distance < radius, distance > 0.001 else { return .zero }
        let t = 1 - distance / radius
        return d / distance * (radius * 0.55 * t * t * strength)
    }

    /// Strength from pointer speed in points per second: nothing below a gentle move, full at a flick.
    public static func strength(speed: Double) -> Float {
        Float(min(1, max(0, (speed - 250) / 1500)))
    }
}

/// Something light that falls and flutters: an autumn leaf or a blossom petal. The app draws each
/// one with the picture `kind` of the season.
public struct FlutterParticle: Equatable {
    public var position: SIMD2<Double>
    public var velocity: SIMD2<Double>
    public var angle: Double
    public var spin: Double
    public var phase: Double
    public var size: Double
    public var kind: Int
    /// Seconds since it came to rest on the floor or a ledge, or nil while falling.
    public var restingFor: Double?
    /// Extra velocity from a leaf blower or the pointer, dying away over a second or two.
    public var gust: SIMD2<Double> = .zero
    /// Blown by the leaf blower: it leaves the screen instead of coming back on the other side.
    public var blown = false
    /// The ledge (a window top or the Dock) it rests on, by surface id; nil on the floor or in the air.
    public var perch: Int?
    /// Where along its ledge it rests, in points from the ledge's left end.
    public var perchX: Double = 0
    /// How fast its ledge can be dragged, in points per second, before it falls off.
    public var grip: Double = 0
    /// Resting on a ledge that a window in front now hides: kept, but not drawn.
    public var covered = false
    /// The ledge it was knocked off. It falls past that one instead of landing on it again.
    public var fromLedge: Int?
    /// Stays the same for as long as the particle lives (the fox follows one by it).
    public var id: Int = 0
}

/// Leaves in autumn, petals in spring: a few dozen pictures falling with a side-to-side flutter,
/// resting on the floor of the screen, a window top or the Dock for a while and fading. Positions
/// are in screen points with the origin at the bottom left.
///
/// The pointer plays with them (`brush`): passing over the ones on a window top or the Dock knocks
/// them off, and a quick sweep along the floor kicks the fallen ones up.
public struct FlutterFall {
    /// Something a leaf can come to rest on: a window's top edge or the Dock's, in the same
    /// coordinates as the leaves. Only its visible cells hold a leaf.
    public struct Ledge {
        public var surface: LandingSurface
        /// The chance (0...1) that a leaf falling onto it stays there instead of falling past.
        public var catches: Double
        /// How fast the ledge is being dragged, in points per second.
        public var velocity: SIMD2<Double>

        public init(surface: LandingSurface, catches: Double, velocity: SIMD2<Double> = .zero) {
            self.surface = surface
            self.catches = catches
            self.velocity = velocity
        }

        var maxX: Double { surface.minX + Double(surface.cellCount) * surface.cellWidth }
    }

    /// The chance a leaf stays on a window top it falls onto; the rest fall on past it.
    public static let windowCatch = 0.5
    /// The Dock catches more: a leaf that falls past it lies over the Dock's icons.
    public static let dockCatch = 0.85
    /// Grip range: a leaf stays on a window dragged slower than its grip and falls off a faster one.
    public static let grips: ClosedRange<Double> = 450...1100
    /// How far (points) past a leaf's edge the pointer knocks it off a ledge.
    public static let brushReach = 6.0
    /// How far below a ledge the pointer can pass and still knock its leaves off.
    public static let brushBelow = PointerBrush.below
    /// How far past a fallen leaf's edge a quick sweep kicks it up.
    public static let kickReach = 14.0

    public private(set) var particles: [FlutterParticle] = []
    public var maxCount: Int
    public var kinds: Int
    /// Size range in points (largest side).
    public var sizes: ClosedRange<Double>
    public var fallSpeed: Double
    public static let restDuration: Double = 25
    public static let fadeDuration: Double = 3

    private var rng: SplitMix64
    private var spawnDebt = 0.0
    private var nextID = 1

    public init(maxCount: Int, kinds: Int, sizes: ClosedRange<Double>, fallSpeed: Double, seed: UInt64) {
        self.maxCount = maxCount
        self.kinds = max(1, kinds)
        self.sizes = sizes
        self.fallSpeed = fallSpeed
        rng = SplitMix64(seed: seed)
    }

    /// Opacity: 1 while falling, fading out at the end of its rest.
    public static func alpha(_ p: FlutterParticle) -> Double {
        guard let rest = p.restingFor else { return 1 }
        let left = restDuration - rest
        return min(1, max(0, left / fadeDuration))
    }

    /// Advances by `dt` in a `width` x `height` area whose floor is y = 0. `wind` is points per
    /// second sideways. New particles start just above the top while there is room.
    ///
    /// `ledges` are the window tops and the Dock a falling leaf can land on. `floor`, when given,
    /// says where the floor holds a leaf (the ground surface with the Dock hidden from it): a leaf
    /// over any other part falls on off the bottom of the screen.
    public mutating func step(dt: Double, width: Double, height: Double, wind: Double, density: Double,
                              ledges: [Ledge] = [], floor: LandingSurface? = nil) {
        let target = Int((Double(maxCount) * min(1, max(0, density))).rounded())
        let falling = particles.filter { $0.restingFor == nil }.count
        if falling < target {
            // About one new particle per second per ten wanted, so they arrive spread out.
            spawnDebt += dt * Double(target) / 10
            while spawnDebt >= 1 {
                spawnDebt -= 1
                particles.append(spawn(width: width, height: height))
            }
        }
        for i in particles.indices {
            var p = particles[i]
            if let id = p.perch {
                // Riding a ledge. It falls when the ledge goes (the window closed or minimised), shrinks
                // out from under it, or is dragged faster than the leaf can hold on.
                if let ledge = ledges.first(where: { $0.surface.id == id }),
                   p.perchX >= 0, ledge.surface.minX + p.perchX < ledge.maxX,
                   (ledge.velocity.x * ledge.velocity.x + ledge.velocity.y * ledge.velocity.y).squareRoot() < p.grip {
                    p.position = SIMD2(ledge.surface.minX + p.perchX, ledge.surface.y + p.size * 0.2)
                    p.covered = ledge.surface.cell(at: p.position.x) == nil
                    p.restingFor = (p.restingFor ?? 0) + dt
                } else {
                    let shake = ledges.first(where: { $0.surface.id == id })?.velocity ?? .zero
                    let push = SIMD2(clamp(shake.x * 0.3, 220), clamp(shake.y * 0.3, 160) + 20)
                    letGo(&p, push: push)
                }
            } else if let rest = p.restingFor {
                p.restingFor = rest + dt
            } else {
                let previousY = p.position.y
                p.phase += dt * (1.4 + Double(p.kind % 3) * 0.3)
                // Flutter: the sideways swing and the fall speed trade off, like a real leaf.
                let swing = sin(p.phase)
                p.velocity.x = wind * 0.6 + swing * fallSpeed * 0.9 + p.gust.x
                p.velocity.y = -fallSpeed * (0.65 + 0.35 * abs(cos(p.phase))) + p.gust.y
                p.gust *= exp(-1.3 * dt)
                p.position += p.velocity * dt
                p.angle += p.spin * dt + swing * dt * 0.8
                let settling = p.gust.y < fallSpeed * 0.5
                if settling, let ledge = ledgeCaught(p, previousY: previousY, ledges: ledges) {
                    p.perch = ledge.surface.id
                    p.perchX = p.position.x - ledge.surface.minX
                    p.position.y = ledge.surface.y + p.size * 0.2
                    p.grip = Double.random(in: FlutterFall.grips, using: &rng)
                    p.restingFor = 0
                    p.velocity = .zero
                    p.gust = .zero
                    p.fromLedge = nil
                    p.blown = false
                } else if p.position.y <= p.size * 0.2, settling, floor.map({ $0.cell(at: p.position.x) != nil }) ?? true {
                    p.position.y = p.size * 0.2
                    p.restingFor = 0
                    p.velocity = .zero
                    p.gust = .zero
                    p.fromLedge = nil
                }
                if !p.blown {
                    if p.position.x < -width * 0.2 { p.position.x += width * 1.4 }
                    if p.position.x > width * 1.2 { p.position.x -= width * 1.4 }
                }
            }
            particles[i] = p
        }
        particles.removeAll {
            ($0.restingFor ?? 0) > FlutterFall.restDuration
                || ($0.blown && ($0.position.x < -width * 0.15 || $0.position.x > width * 1.15))
                || $0.position.y < -$0.size * 2
        }
    }

    /// The ledge a falling leaf has just come down onto and stays on, if any: the highest visible
    /// ledge whose top it crossed this step, not the one it was knocked off, with room along it, and
    /// only as often as the ledge's catch chance.
    private mutating func ledgeCaught(_ p: FlutterParticle, previousY: Double, ledges: [Ledge]) -> Ledge? {
        var best: Ledge?
        for ledge in ledges where ledge.surface.id != p.fromLedge {
            let restY = ledge.surface.y + p.size * 0.2
            guard previousY >= restY - 0.5, p.position.y <= restY,
                  ledge.surface.cell(at: p.position.x) != nil,
                  ledge.surface.y > (best?.surface.y ?? -.infinity) else { continue }
            best = ledge
        }
        guard let ledge = best, Double.random(in: 0..<1, using: &rng) < ledge.catches else { return nil }
        // One layer of leaves along an edge, not a heap: no landing on two others already there.
        let crowd = particles.filter {
            $0.perch == ledge.surface.id && abs($0.position.x - p.position.x) < p.size * 0.4
        }.count
        return crowd < 2 ? ledge : nil
    }

    /// Lets a resting leaf go: it falls from where it is with a little `push`.
    private mutating func letGo(_ p: inout FlutterParticle, push: SIMD2<Double>) {
        if let id = p.perch { p.fromLedge = id }
        p.perch = nil
        p.covered = false
        p.restingFor = nil
        p.position.y += 1.5
        p.gust = push
        p.spin += (push.x >= 0 ? 1 : -1) * Double.random(in: 1.5...3, using: &rng)
    }

    /// The pointer moved from `from` to `to` (same coordinates as the leaves) at `velocity` points
    /// per second. Leaves on a window top or the Dock that it passes over are knocked off and fall.
    /// With `fast` (a quick sweep), fallen leaves on the floor that it passes are kicked up, and
    /// falling ones near it are pushed along. Returns how many leaves it moved.
    @discardableResult
    public mutating func brush(from: SIMD2<Double>, to: SIMD2<Double>, velocity: SIMD2<Double>, fast: Bool) -> Int {
        var moved = 0
        for i in particles.indices {
            var p = particles[i]
            let closest = FlutterFall.closest(to: p.position, onSegment: from, to)
            let offset = p.position - closest
            let distance = (offset.x * offset.x + offset.y * offset.y).squareRoot()
            if p.perch != nil {
                // Through the leaf, not under its ledge: moving along a title bar to click it leaves them be.
                let ledgeY = p.position.y - p.size * 0.2
                guard !p.covered, distance < p.size * 0.5 + FlutterFall.brushReach,
                      closest.y >= ledgeY - FlutterFall.brushBelow else { continue }
                let hop = Double.random(in: 30...80, using: &rng)
                letGo(&p, push: SIMD2(clamp(velocity.x * 0.3, 160), hop))
            } else if p.restingFor != nil {
                guard fast, distance < p.size * 0.5 + FlutterFall.kickReach else { continue }
                let scatter = Double.random(in: -40...40, using: &rng)
                let hop = Double.random(in: 150...260, using: &rng)
                letGo(&p, push: SIMD2(clamp(velocity.x * 0.5, 420) + scatter, hop))
            } else {
                guard fast, distance < p.size * 0.5 + 24 else { continue }
                let push = SIMD2(clamp(velocity.x * 0.4, 320), clamp(velocity.y * 0.4, 320))
                guard push.x * push.x + push.y * push.y > p.gust.x * p.gust.x + p.gust.y * p.gust.y else { continue }
                p.gust = push
            }
            particles[i] = p
            moved += 1
        }
        return moved
    }

    /// The point on the segment from `a` to `b` nearest to `point`.
    static func closest(to point: SIMD2<Double>, onSegment a: SIMD2<Double>, _ b: SIMD2<Double>) -> SIMD2<Double> {
        let ab = b - a, ap = point - a
        let lengthSquared = ab.x * ab.x + ab.y * ab.y
        let t = lengthSquared > 0 ? min(1, max(0, (ap.x * ab.x + ap.y * ab.y) / lengthSquared)) : 0
        return a + ab * t
    }

    private func clamp(_ value: Double, _ limit: Double) -> Double {
        min(limit, max(-limit, value))
    }

    /// A leaf blower's nozzle at `nozzle`, pointing along `direction` (1 = right): every leaf within
    /// `reach` ahead of it, on the floor or in the air low down, is lifted and sent tumbling away.
    /// Returns how many leaves it caught.
    @discardableResult
    public mutating func blow(nozzle: SIMD2<Double>, direction: Double, reach: Double, strength: Double) -> Int {
        var caught = 0
        for i in particles.indices {
            var p = particles[i]
            let ahead = (p.position.x - nozzle.x) * direction
            guard ahead > -10, ahead < reach, abs(p.position.y - nozzle.y) < reach * 0.6 else { continue }
            let t = 1 - max(0, ahead) / reach
            let push = strength * (0.45 + 0.55 * t)
            if p.gust.x * direction < push {
                p.gust.x = push * direction
            }
            let lift = strength * (0.3 + 0.4 * t) * (0.7 + 0.6 * Double.random(in: 0...1, using: &rng))
            p.gust.y = max(p.gust.y, lift)
            p.spin = (abs(p.spin) + 2.5) * direction
            if p.restingFor != nil {
                p.restingFor = nil
                p.position.y += 2
            }
            if let id = p.perch {
                p.fromLedge = id
                p.perch = nil
                p.covered = false
            }
            p.blown = true
            particles[i] = p
            caught += 1
        }
        return caught
    }

    public mutating func removeAll() {
        particles.removeAll()
    }

    private mutating func spawn(width: Double, height: Double) -> FlutterParticle {
        var p = FlutterParticle(position: SIMD2(Double.random(in: -0.1...1.1, using: &rng) * width,
                                                height + Double.random(in: 10...80, using: &rng)),
                                velocity: .zero,
                                angle: Double.random(in: 0..<(2 * .pi), using: &rng),
                                spin: Double.random(in: -1.6...1.6, using: &rng),
                                phase: Double.random(in: 0..<(2 * .pi), using: &rng),
                                size: Double.random(in: sizes, using: &rng),
                                kind: Int.random(in: 0..<kinds, using: &rng))
        p.id = nextID
        nextID += 1
        return p
    }

    /// Takes the resting one nearest `position` within `reach` (the fox picking up a leaf) and returns
    /// its kind, or nil if none rests there.
    public mutating func take(near position: SIMD2<Double>, reach: Double) -> Int? {
        var best: Int?
        var bestDistance = reach
        for (i, p) in particles.enumerated() where p.restingFor != nil && !p.covered {
            let d = abs(p.position.x - position.x) + abs(p.position.y - position.y) * 0.5
            if d < bestDistance { bestDistance = d; best = i }
        }
        guard let i = best else { return nil }
        return particles.remove(at: i).kind
    }

    /// Lets go of one at `position` (the fox dropping a leaf he carried): it flutters down from there.
    public mutating func drop(at position: SIMD2<Double>, kind: Int) {
        var p = FlutterParticle(position: position, velocity: SIMD2(0, -20), angle: Double.random(in: -0.6...0.6, using: &rng),
                                spin: Double.random(in: -1.2...1.2, using: &rng), phase: 0,
                                size: Double.random(in: sizes, using: &rng), kind: kind % max(1, kinds))
        p.id = nextID
        nextID += 1
        particles.append(p)
    }
}

/// New Year fireworks: bursts of sparks that rise, open and fall away, drawn as small glows.
public struct Fireworks {
    public struct Spark: Equatable {
        public var position: SIMD2<Double>
        public var velocity: SIMD2<Double>
        public var age: Double
        public var life: Double
        public var hue: Int
    }

    public private(set) var sparks: [Spark] = []
    public static let palette: [SIMD3<Float>] = [
        SIMD3(1, 0.82, 0.35), SIMD3(1, 0.4, 0.35), SIMD3(0.55, 0.85, 1), SIMD3(0.75, 1, 0.55), SIMD3(1, 0.55, 0.9),
    ]
    private var rng: SplitMix64
    private var untilNext = 0.0

    public init(seed: UInt64) {
        rng = SplitMix64(seed: seed)
    }

    /// 1 when a spark is new, falling to 0 at the end of its life.
    public static func brightness(_ spark: Spark) -> Float {
        Float(max(0, 1 - spark.age / spark.life))
    }

    /// Advances by `dt`; while `launching`, a new burst opens every second or two somewhere in the
    /// upper half of a `width` x `height` screen.
    public mutating func step(dt: Double, width: Double, height: Double, launching: Bool) {
        if launching {
            untilNext -= dt
            if untilNext <= 0 {
                untilNext = Double.random(in: 0.8...2.0, using: &rng)
                burst(at: SIMD2(Double.random(in: 0.15...0.85, using: &rng) * width,
                                Double.random(in: 0.55...0.85, using: &rng) * height))
            }
        }
        for i in sparks.indices {
            sparks[i].age += dt
            sparks[i].velocity.y -= 90 * dt
            sparks[i].velocity *= max(0, 1 - 1.2 * dt)
            sparks[i].position += sparks[i].velocity * dt
        }
        sparks.removeAll { $0.age >= $0.life }
    }

    private mutating func burst(at centre: SIMD2<Double>) {
        let hue = Int.random(in: 0..<Fireworks.palette.count, using: &rng)
        let count = 36
        let speed = Double.random(in: 140...220, using: &rng)
        for i in 0..<count {
            let angle = Double(i) / Double(count) * 2 * .pi + Double.random(in: -0.05...0.05, using: &rng)
            let v = speed * Double.random(in: 0.75...1.05, using: &rng)
            sparks.append(Spark(position: centre, velocity: SIMD2(cos(angle), sin(angle)) * v, age: 0,
                                life: Double.random(in: 1.3...2.0, using: &rng), hue: hue))
        }
    }
}

/// Summer evenings: a handful of fireflies drifting low over the screen and pulsing.
public enum Fireflies {
    /// Position (0...1 of the area, y up) and glow (0...1) of firefly `index` at `time` seconds.
    public static func state(index: Int, time: Double) -> (position: SIMD2<Double>, glow: Double) {
        let s = Double(index) * 1.618
        let x = 0.5 + 0.42 * sin(time * (0.05 + 0.013 * Double(index % 5)) + s * 3.1)
            + 0.05 * sin(time * 0.31 + s)
        let y = 0.22 + 0.16 * sin(time * (0.07 + 0.011 * Double(index % 4)) + s * 1.7)
            + 0.04 * sin(time * 0.43 + s * 2)
        let cycle = (time * (0.21 + 0.03 * Double(index % 3)) + s).truncatingRemainder(dividingBy: 1)
        let glow = cycle < 0.35 ? sin(cycle / 0.35 * .pi) : 0
        return (SIMD2(x, y), glow)
    }
}
