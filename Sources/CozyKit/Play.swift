import Foundation

// The winter toys you play with: thrown snowballs, the fox, the gingerbread man, icicles that grow
// while you are away, skaters on a frozen music app, and the light show. Pure logic, global Cocoa
// coordinates (y up, points) unless noted; the app's PlaySystem draws them.

private func length(_ v: SIMD2<Double>) -> Double { (v.x * v.x + v.y * v.y).squareRoot() }

// MARK: Throwing

/// A thrown snowball, flying until it hits something.
public struct Projectile: Equatable {
    public enum Owner: Equatable {
        case pointer
        /// Thrown by the snowman whose bottom ball has this id.
        case snowman(Int)
        /// Thrown by a visitor (the yeti).
        case visitor
    }

    public var position: SIMD2<Double>
    public var velocity: SIMD2<Double>
    public var radius: Double
    public var owner: Owner
    public var age: Double = 0

    public init(position: SIMD2<Double>, velocity: SIMD2<Double>, radius: Double, owner: Owner) {
        self.position = position
        self.velocity = velocity
        self.radius = radius
        self.owner = owner
    }
}

public enum Throwing {
    public static let gravity: Double = 1100
    /// Pointer speed (points per second) at which a move with Control held counts as a flick.
    public static let flickSpeed: Double = 650
    public static let maxSpeed: Double = 1900
    /// A ball still flying after this long is dropped.
    public static let maxAge: Double = 6

    /// Launch velocity for a flick: along the pointer's motion, a little slower, capped. Nil for a
    /// move too slow to be a flick.
    public static func launch(pointerVelocity v: SIMD2<Double>) -> SIMD2<Double>? {
        let speed = length(v)
        guard speed >= flickSpeed else { return nil }
        return v / speed * min(speed * 0.85, maxSpeed)
    }

    /// The velocity that carries a ball from `a` to `b` in `time` seconds.
    public static func aim(from a: SIMD2<Double>, to b: SIMD2<Double>, time: Double) -> SIMD2<Double> {
        let t = max(time, 0.05)
        return SIMD2((b.x - a.x) / t, (b.y - a.y) / t + 0.5 * gravity * t)
    }

    public static func step(_ p: inout Projectile, dt: Double) {
        p.velocity.y -= gravity * dt
        p.velocity.x *= exp(-0.15 * dt)
        p.position += p.velocity * dt
        p.age += dt
    }

    /// True if the ball touches the rectangle (minX, minY, width, height).
    public static func hits(_ p: Projectile, minX: Double, minY: Double, width: Double, height: Double) -> Bool {
        let cx = min(max(p.position.x, minX), minX + width)
        let cy = min(max(p.position.y, minY), minY + height)
        return length(p.position - SIMD2(cx, cy)) <= p.radius
    }
}

// MARK: The fox

/// The fox that comes for a snowman's scarf. It sneaks in from the far side of the screen, sits
/// and gloats beside the snowman, grabs the scarf and runs back the way it came. A snowball that
/// hits it makes it tumble and drop the scarf; then it runs off empty-mouthed.
public struct FoxRun: Equatable {
    public enum Phase: Equatable {
        case sneaking
        case gloating
        case fleeing(withScarf: Bool)
        case tumbling
    }

    public enum Event: Equatable {
        case grabbedScarf
        case droppedScarf
        case escaped(withScarf: Bool)
    }

    /// It sneaks in at least this fast, and faster on a wide screen: it reaches the snowman within
    /// `maxSneakTime` seconds (owner, 17 Dec 2026: it was too slow at 75).
    public static let sneakSpeed: Double = 170
    public static let maxSneakTime: Double = 6
    public static let fleeSpeed: Double = 340
    public static let gloatTime: Double = 1.6
    public static let tumbleTime: Double = 1.2
    /// How close to the snowman's centre it stops.
    public static let reach: Double = 70

    public private(set) var x: Double
    public private(set) var phase: Phase = .sneaking
    public private(set) var phaseTime: Double = 0
    /// +1 moving right, -1 left.
    public private(set) var direction: Double
    /// Where it came in, and leaves.
    public let exitX: Double
    /// Its sneaking speed for this run, points per second.
    public let sneakPace: Double

    /// Starts just off screen on the side of `screenMinX...screenMaxX` farther from `targetX`.
    public init(targetX: Double, screenMinX: Double, screenMaxX: Double) {
        let fromLeft = targetX - screenMinX > screenMaxX - targetX
        exitX = fromLeft ? screenMinX - 120 : screenMaxX + 120
        x = exitX
        direction = fromLeft ? 1 : -1
        let distance = abs(targetX - FoxRun.reach * direction - exitX)
        sneakPace = max(FoxRun.sneakSpeed, distance / FoxRun.maxSneakTime)
    }

    public var carryingScarf: Bool { phase == .fleeing(withScarf: true) }

    /// Moves the fox on; `targetX` is where the snowman stands now (nil if it has gone).
    public mutating func step(dt: Double, targetX: Double?) -> Event? {
        phaseTime += dt
        switch phase {
        case .sneaking:
            guard let targetX else {
                setPhase(.fleeing(withScarf: false))
                return nil
            }
            let stop = targetX - FoxRun.reach * direction
            let remaining = (stop - x) * direction
            if remaining <= 0 {
                setPhase(.gloating)
            } else {
                x += min(remaining, sneakPace * dt) * direction
            }
        case .gloating:
            if phaseTime >= FoxRun.gloatTime {
                setPhase(.fleeing(withScarf: targetX != nil))
                return targetX != nil ? .grabbedScarf : nil
            }
        case .tumbling:
            if phaseTime >= FoxRun.tumbleTime { setPhase(.fleeing(withScarf: false)) }
        case .fleeing(let withScarf):
            direction = exitX > x ? 1 : -1
            x += FoxRun.fleeSpeed * dt * direction
            if (exitX - x) * direction <= 0 { return .escaped(withScarf: withScarf) }
        }
        return nil
    }

    /// A snowball hit it. Returns `.droppedScarf` if it was carrying the scarf.
    public mutating func hit() -> Event? {
        switch phase {
        case .tumbling: return nil
        case .fleeing(let withScarf):
            setPhase(.tumbling)
            return withScarf ? .droppedScarf : nil
        case .sneaking, .gloating:
            setPhase(.tumbling)
            return nil
        }
    }

    private mutating func setPhase(_ next: Phase) {
        phase = next
        phaseTime = 0
        if case .fleeing = next { direction = exitX > x ? 1 : -1 }
    }
}

// MARK: The gingerbread man

/// The gingerbread man running along the drift. He keeps away from the pointer; touch him three
/// times to catch him. After a while he runs off the screen.
public struct GingerbreadRun: Equatable {
    public enum Event: Equatable { case touched, caught, left }

    public static let touchesToCatch = 3
    public static let life: Double = 80
    public static let leapTime: Double = 0.55
    public static let leapHeight: Double = 46
    public static let baseSpeed: Double = 150

    public private(set) var x: Double
    public private(set) var direction: Double = 1
    public private(set) var speed: Double = GingerbreadRun.baseSpeed
    public private(set) var touches = 0
    public private(set) var age: Double = 0
    /// Seconds into the current leap, or nil on the ground.
    public private(set) var leap: Double?
    private var sinceTouch: Double = 10
    public let minX: Double
    public let maxX: Double

    public init(minX: Double, maxX: Double) {
        self.minX = minX
        self.maxX = maxX
        x = minX - 60
    }

    public var leaving: Bool { age > GingerbreadRun.life }

    /// Height above the drift during a leap.
    public var lift: Double {
        guard let leap else { return 0 }
        return sin(.pi * min(1, leap / GingerbreadRun.leapTime)) * GingerbreadRun.leapHeight
    }

    /// `pointer` is the mouse position; `baseY` is the drift's top under him; `size` his picture.
    public mutating func step(dt: Double, pointer: SIMD2<Double>?, baseY: Double, size: SIMD2<Double>) -> Event? {
        age += dt
        sinceTouch += dt
        if let l = leap { leap = l + dt >= GingerbreadRun.leapTime ? nil : l + dt }
        var event: Event?
        if let pointer, !leaving {
            let dx = x - pointer.x
            let near = abs(dx) < size.x / 2 + 6 && pointer.y >= baseY + lift - 6 && pointer.y <= baseY + lift + size.y + 6
            if near && sinceTouch > 0.6 {
                sinceTouch = 0
                touches += 1
                if touches >= GingerbreadRun.touchesToCatch { return .caught }
                speed *= 1.3
                leap = 0
                direction = dx >= 0 ? 1 : -1
                event = .touched
            } else if abs(dx) < 150, abs(pointer.y - baseY) < 220, leap == nil, (dx >= 0) != (direction > 0) {
                // The pointer is coming: turn and run the other way.
                direction = dx >= 0 ? 1 : -1
                leap = 0
            }
        }
        x += speed * direction * dt
        let half = size.x / 2
        if leaving {
            if x < minX - half - 40 || x > maxX + half + 40 { return .left }
        } else if x > maxX - half {
            x = maxX - half
            direction = -1
        } else if x < minX + half, direction < 0 {
            // Turn back at the left edge (he comes in from there, so he is not stopped on the way in).
            direction = 1
        }
        return event
    }
}

// MARK: Icicles

/// Icicles grow along the menu bar and window tops while the Mac is left alone, and melt once
/// someone is back.
public enum Icicles {
    /// Seconds without input before they start growing.
    public static let startAfter: Double = 60
    /// Seconds from nothing to full length.
    public static let growTime: Double = 720
    /// Seconds to melt away completely once someone is back.
    public static let meltTime: Double = 75

    public struct Spot: Equatable {
        /// Distance from the edge's left end, points.
        public var x: Double
        /// Which picture (0...2).
        public var kind: Int
        /// Height at full growth, points.
        public var height: Double
        /// Growth (0...1) at which this one starts; later ones fill the gaps.
        public var delay: Double
        public var seed: Double
    }

    public static func step(growth: Double, idleSeconds: Double, dt: Double) -> Double {
        idleSeconds >= startAfter ? min(1, growth + dt / growTime) : max(0, growth - dt / meltTime)
    }

    /// Icicles along an edge `width` points long, the same every time for a seed.
    public static func layout(width: Double, maxHeight: Double, seed: UInt64) -> [Spot] {
        var rng = SplitMix64(seed: seed &+ 0x1C1C1E)
        var spots: [Spot] = []
        var x = Double.random(in: 14...40, using: &rng)
        while x < width - 14 {
            let kind = Int.random(in: 0...2, using: &rng)
            spots.append(Spot(x: x, kind: kind, height: maxHeight * Double.random(in: 0.55...1, using: &rng),
                              delay: Double.random(in: 0...0.55, using: &rng), seed: Double.random(in: 0..<1, using: &rng)))
            x += Double.random(in: 48...110, using: &rng)
        }
        return spots
    }

    /// How far grown one icicle is (0...1) at an overall growth.
    public static func size(_ spot: Spot, growth: Double) -> Double {
        guard growth > spot.delay else { return 0 }
        return min(1, (growth - spot.delay) / max(0.05, 1 - spot.delay))
    }
}

// MARK: Ice rink

/// Skaters gliding on a frozen strip of a music app's window. The pointer pushes them along.
public struct Rink: Equatable {
    public struct Skater: Equatable {
        /// From the rink's left end, points.
        public var x: Double
        public var velocity: Double
        public var kind: Int
        public var phase: Double
    }

    public static let cruise: Double = 34
    public static let friction: Double = 0.35

    public private(set) var skaters: [Skater]
    public private(set) var width: Double

    public init(width: Double, kinds: Int, seed: UInt64) {
        var rng = SplitMix64(seed: seed)
        self.width = width
        skaters = (0..<kinds).map { kind in
            let direction: Double = Bool.random(using: &rng) ? 1 : -1
            return Skater(x: width * (Double(kind) + 0.5) / Double(kinds),
                          velocity: direction * Double.random(in: 30...70, using: &rng), kind: kind,
                          phase: Double.random(in: 0..<6, using: &rng))
        }
    }

    /// `pointerX` is the pointer's distance from the rink's left end when it is over the rink.
    public mutating func step(dt: Double, width newWidth: Double, pointerX: Double?, pointerVelocityX: Double,
                              skaterWidth: Double) {
        if newWidth != width, width > 0 {
            let scale = newWidth / width
            for i in skaters.indices { skaters[i].x *= scale }
            width = newWidth
        }
        let half = skaterWidth / 2
        for i in skaters.indices {
            var s = skaters[i]
            if let pointerX, abs(pointerX - s.x) < half + 8, abs(pointerVelocityX) > 60 {
                let push = max(-600, min(600, pointerVelocityX * 0.8))
                if abs(push) > abs(s.velocity) || push * s.velocity < 0 { s.velocity = push }
            }
            // Glide: fast skaters slow down to a cruise, slow ones keep going.
            if abs(s.velocity) > Rink.cruise {
                s.velocity *= exp(-Rink.friction * dt)
            } else {
                s.velocity = s.velocity >= 0 ? Rink.cruise : -Rink.cruise
            }
            s.x += s.velocity * dt
            s.phase += dt * (1.4 + abs(s.velocity) / 120)
            if s.x < half {
                s.x = half
                s.velocity = abs(s.velocity) * 0.8
            } else if s.x > width - half {
                s.x = max(half, width - half)
                s.velocity = -abs(s.velocity) * 0.8
            }
            skaters[i] = s
        }
    }
}

// MARK: Light show

/// The lights' show: chases, pulses, waves and sparkles on a steady beat, a few bars of each.
public enum LightShow {
    public static let beatsPerMinute: Double = 116
    public static let patternBeats: Double = 16
    public static let patternCount = 5

    /// Which pattern plays at `time` (0..<patternCount).
    public static func pattern(at time: Double) -> Int {
        let beat = time * beatsPerMinute / 60
        return Int((beat / patternBeats).rounded(.down)) % patternCount
    }

    /// Brightness 0...1 for bulb `index` of `count` at `time`.
    public static func level(index: Int, count: Int, time: Double) -> Float {
        let beat = time * beatsPerMinute / 60
        let inBeat = beat - beat.rounded(.down)
        let n = max(1, count)
        let value: Double
        switch pattern(at: time) {
        case 0:
            // Chase: every fourth bulb, stepping along each beat.
            let step = Int(beat.rounded(.down))
            value = (index + step) % 4 == 0 ? 1 : 0.08
        case 1:
            // Pulse: everything flashes on the beat and fades.
            value = 0.1 + 0.9 * exp(-inBeat * 4)
        case 2:
            // Wave rolling along the string.
            value = 0.5 + 0.5 * sin(Double(index) * 0.55 - time * 5)
        case 3:
            // Alternate: odd and even swap each beat.
            value = (index + Int(beat.rounded(.down))) % 2 == 0 ? 1 : 0.1
        default:
            // Fill: the string lights up from one end over two bars, then goes out.
            let fill = (beat / 8).truncatingRemainder(dividingBy: 1)
            value = Double(index) / Double(n) <= fill ? 1 : 0.06
        }
        return Float(min(1, max(0.05, value)))
    }
}

// MARK: Snowman dress-up

/// A snowman that has just been finished pops into being: its face, arms, hat and scarf grow in
/// with a little overshoot.
public enum SnowmanAppear {
    public static let duration: Double = 0.45

    /// 0 when the third ball has just gone on, 1 once it has fully appeared (a little more on the way).
    public static func scale(age: Double) -> Float {
        let t = min(max(age / duration, 0), 1)
        let c1 = 1.70158, c3 = c1 + 1
        let u = t - 1
        return Float(1 + c3 * u * u * u + c1 * u * u)
    }
}

/// Where on the main screen a new snowman goes, as a fraction of its width: as far as it can be from the
/// snowmen (and balls) already there, so a second or third one never lands on the first.
public enum SnowmanSpot {
    /// The spot used when the ground is clear.
    public static let preferred = 0.36
    /// Never closer to a screen edge than this.
    public static let edge = 0.12

    /// `taken` are the fractions across the screen already occupied. Among spots from `edge` to
    /// `1 - edge`, picks the one with the widest gap to its nearest neighbour, leaning a little toward
    /// `preferred`; then nudges it by up to 1% so repeat builds don't look stamped.
    public static func fraction<G: RandomNumberGenerator>(avoiding taken: [Double], using rng: inout G) -> Double {
        guard !taken.isEmpty else { return preferred }
        var best = preferred
        var bestScore = -Double.infinity
        var candidate = edge
        while candidate <= 1 - edge + 1e-9 {
            let gap = taken.map { abs($0 - candidate) }.min() ?? 1
            let score = gap - 0.05 * abs(candidate - preferred)
            if score > bestScore {
                bestScore = score
                best = candidate
            }
            candidate += 0.02
        }
        return min(1 - edge, max(edge, best + Double.random(in: -0.01...0.01, using: &rng)))
    }
}

public enum SnowmanScarf: String, CaseIterable {
    case red, green, blue, gold, purple, none

    public var title: String { self == .none ? "None" : rawValue.capitalized }
    /// Picture file, or nil for no scarf.
    public var file: String? {
        switch self {
        case .red: return "scarf"
        case .none: return nil
        default: return "scarf_\(rawValue)"
        }
    }
}

public enum SnowmanHolding: String, CaseIterable {
    case nothing, broom, cocoa, robin

    public var title: String {
        switch self {
        case .nothing: return "Nothing"
        case .broom: return "A broom"
        case .cocoa: return "Cocoa"
        case .robin: return "A robin"
        }
    }

    public var file: String? {
        switch self {
        case .nothing: return nil
        case .broom: return "broom"
        case .cocoa: return "advent_cocoa"
        case .robin: return "advent_robin"
        }
    }
}

// MARK: Santa on a rope

/// Santa comes down a rope from the menu bar, waves, lowers a present and climbs back up.
/// Heights are global y (up); `top` is where the rope hangs from. `santaTop` is the top of his
/// picture (the rope in the picture runs to its top edge, and the drawn rope continues from there);
/// it comes down to `stop`.
public struct RopeVisit: Equatable {
    public enum Phase: Equatable { case ropeDown, climbingDown, waving, giving, climbingUp, ropeUp, done }
    public enum Event: Equatable { case releasePresent }

    public static let ropeSpeed: Double = 700
    public static let climbDownSpeed: Double = 120
    public static let climbUpSpeed: Double = 150
    public static let waveTime: Double = 2.4
    public static let giveTime: Double = 1.8

    public let x: Double
    public let top: Double
    public let stop: Double
    public private(set) var phase: Phase = .ropeDown
    public private(set) var phaseTime: Double = 0
    /// The rope's lower end.
    public private(set) var ropeEnd: Double
    /// The top of Santa's picture (nil before he appears and after he has gone).
    public private(set) var santaTop: Double?
    /// His picture's height, points.
    public static let santaHeight: Double = 210

    public init(x: Double, top: Double, stop: Double) {
        self.x = x
        self.top = top
        self.stop = min(stop, top - 40)
        ropeEnd = top
    }

    /// Where the bare rope reaches before he climbs down: the bottom of his picture at the stop.
    public var ropeTarget: Double { stop - RopeVisit.santaHeight + 6 }

    public mutating func step(dt: Double) -> Event? {
        phaseTime += dt
        switch phase {
        case .ropeDown:
            ropeEnd = max(ropeTarget, ropeEnd - RopeVisit.ropeSpeed * dt)
            if ropeEnd <= ropeTarget { next(.climbingDown); santaTop = top + RopeVisit.santaHeight }
        case .climbingDown:
            let h = max(stop, (santaTop ?? top) - RopeVisit.climbDownSpeed * dt)
            santaTop = h
            if h <= stop { next(.waving) }
        case .waving:
            if phaseTime >= RopeVisit.waveTime { next(.giving) }
        case .giving:
            if phaseTime >= RopeVisit.giveTime {
                next(.climbingUp)
                return .releasePresent
            }
        case .climbingUp:
            let h = (santaTop ?? stop) + RopeVisit.climbUpSpeed * dt
            santaTop = h
            if h >= top + RopeVisit.santaHeight + 10 { santaTop = nil; next(.ropeUp) }
        case .ropeUp:
            ropeEnd = min(top, ropeEnd + RopeVisit.ropeSpeed * dt)
            if ropeEnd >= top { next(.done) }
        case .done:
            break
        }
        return nil
    }

    private mutating func next(_ p: Phase) {
        phase = p
        phaseTime = 0
    }
}
