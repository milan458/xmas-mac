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
    /// Seconds since it came to rest on the floor, or nil while falling.
    public var restingFor: Double?
}

/// Leaves in autumn, petals in spring: a few dozen pictures falling with a side-to-side flutter,
/// resting on the floor of the screen for a while and fading. Positions are in screen points with
/// the origin at the bottom left.
public struct FlutterFall {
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
    public mutating func step(dt: Double, width: Double, height: Double, wind: Double, density: Double) {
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
            if let rest = p.restingFor {
                p.restingFor = rest + dt
            } else {
                p.phase += dt * (1.4 + Double(p.kind % 3) * 0.3)
                // Flutter: the sideways swing and the fall speed trade off, like a real leaf.
                let swing = sin(p.phase)
                p.velocity.x = wind * 0.6 + swing * fallSpeed * 0.9
                p.velocity.y = -fallSpeed * (0.65 + 0.35 * abs(cos(p.phase)))
                p.position += p.velocity * dt
                p.angle += p.spin * dt + swing * dt * 0.8
                if p.position.y <= p.size * 0.2 {
                    p.position.y = p.size * 0.2
                    p.restingFor = 0
                    p.velocity = .zero
                }
                if p.position.x < -width * 0.2 { p.position.x += width * 1.4 }
                if p.position.x > width * 1.2 { p.position.x -= width * 1.4 }
            }
            particles[i] = p
        }
        particles.removeAll { ($0.restingFor ?? 0) > FlutterFall.restDuration }
    }

    public mutating func removeAll() {
        particles.removeAll()
    }

    private mutating func spawn(width: Double, height: Double) -> FlutterParticle {
        FlutterParticle(position: SIMD2(Double.random(in: -0.1...1.1, using: &rng) * width,
                                        height + Double.random(in: 10...80, using: &rng)),
                        velocity: .zero,
                        angle: Double.random(in: 0..<(2 * .pi), using: &rng),
                        spin: Double.random(in: -1.6...1.6, using: &rng),
                        phase: Double.random(in: 0..<(2 * .pi), using: &rng),
                        size: Double.random(in: sizes, using: &rng),
                        kind: Int.random(in: 0..<kinds, using: &rng))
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
