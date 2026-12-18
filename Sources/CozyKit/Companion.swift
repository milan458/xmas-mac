import Foundation

/// A place the fox can stand: a window top, the Dock or the bottom of a screen. Global points, y up.
public struct CompanionSurface: Sendable, Equatable {
    public var id: Int
    public var y: Double
    /// The stretches of the edge that are not covered by windows in front (x ranges).
    public var spans: [ClosedRange<Double>]
    /// The edge's left end, so the fox can ride along when it moves.
    public var minX: Double
    public var isWindow: Bool
    /// How fast the window is moving (points per second).
    public var velocity: SIMD2<Double>

    public init(id: Int, y: Double, spans: [ClosedRange<Double>], minX: Double, isWindow: Bool,
                velocity: SIMD2<Double> = .zero) {
        self.id = id
        self.y = y
        self.spans = spans
        self.minX = minX
        self.isWindow = isWindow
        self.velocity = velocity
    }

    /// The same edge as the snow lands on.
    public init(_ s: LandingSurface, isWindow: Bool, velocity: SIMD2<Double> = .zero) {
        self.init(id: s.id, y: s.y,
                  spans: s.visible.filter { !$0.isEmpty }.map {
                      (s.minX + Double($0.lowerBound) * s.cellWidth)...(s.minX + Double($0.upperBound) * s.cellWidth)
                  },
                  minX: s.minX, isWindow: isWindow, velocity: velocity)
    }

    public func span(containing x: Double) -> ClosedRange<Double>? { spans.first { $0.contains(x) } }
}

/// The fox companion's mind and body on the desktop: where he is, what he is doing and what he does next.
/// He lives on the same edges the snow settles on, rides a window that moves slowly, jumps down when it
/// closes or is flung, keeps off the front window, naps while you work and wanders when you step away.
/// Positions are global points, y up; `position` is the ground under his middle.
public struct Companion {
    public enum Activity: Equatable {
        case stand(until: Double)
        case sit(until: Double)
        case sleep(since: Double)
        case walk(toX: Double)
        /// Gathering himself before a leap.
        case crouch(until: Double, leap: Leap)
        case leap(Leap)
        case fall(velocity: SIMD2<Double>)
        case land(until: Double)
    }

    public struct Leap: Equatable {
        public var from: SIMD2<Double>
        public var surface: Int
        /// Where he lands, from the target edge's left end (so a moving window carries the spot).
        public var offset: Double
        public var start: Double
        public var duration: Double
        public var height: Double
    }

    public struct Input {
        public var surfaces: [CompanionSurface]
        public var frontWindow: Int?
        public var pointer: SIMD2<Double>?
        public var pointerVelocity: SIMD2<Double>
        /// Seconds since the last key press or mouse move.
        public var idleSeconds: Double

        public init(surfaces: [CompanionSurface], frontWindow: Int? = nil, pointer: SIMD2<Double>? = nil,
                    pointerVelocity: SIMD2<Double> = .zero, idleSeconds: Double = 999) {
            self.surfaces = surfaces
            self.frontWindow = frontWindow
            self.pointer = pointer
            self.pointerVelocity = pointerVelocity
            self.idleSeconds = idleSeconds
        }
    }

    /// Standing height, ears to paws (points).
    public var size: Double
    /// 0.5 sleepy ... 1 normal ... 1.6 playful: how often he does something.
    public var liveliness: Double = 1

    public private(set) var position = SIMD2<Double>.zero
    public private(set) var velocity = SIMD2<Double>.zero
    public private(set) var acceleration = SIMD2<Double>.zero
    public private(set) var surfaceID: Int?
    public private(set) var facing: Double = 1
    public private(set) var activity: Activity = .fall(velocity: .zero)
    /// Ground speed while walking (points per second).
    public private(set) var speed: Double = 0
    /// Where the head turns (radians, clockwise on screen when facing right: looking down).
    public private(set) var look: Double = 0
    public private(set) var placed = false

    private var offset = 0.0
    /// The edge he was thrown or dropped from: it does not catch him again on the way down.
    private var leftSurface: Int?
    private var time = 0.0
    private var busyFor = 0.0
    private var behindFor = 0.0
    private var frontFor = 0.0
    private var rng: SplitMix64

    /// Seconds of steady typing or mousing before he settles down for a nap.
    public static let napAfterBusy = 120.0
    /// Seconds away from the Mac before he wakes.
    public static let wakeAfterIdle = 20.0
    /// The longest nap (seconds).
    public static let longestNap = 600.0
    /// A window flung faster than this throws him off (points per second).
    public static let throwSpeed = 1100.0
    public static let gravity = 2000.0

    public init(size: Double = 90, seed: UInt64 = UInt64.random(in: 0...UInt64.max)) {
        self.size = size
        rng = SplitMix64(seed: seed)
    }

    // MARK: Outputs for the puppet

    public var wantsWhole: FoxWholePose? {
        switch activity {
        case .sit: return .sit
        case .sleep: return .sleep
        default: return nil
        }
    }

    public var isAsleep: Bool { if case .sleep = activity { return true }; return false }

    /// 0...1, crouched before a jump or on landing.
    public var crouch: Double {
        switch activity {
        case .crouch(let until, _): return min(1, max(0, 1 - (until - time) / 0.34) * 1.4)
        case .land(let until): return 0.8 * max(0, (until - time) / 0.18)
        default: return 0
        }
    }

    /// 0...1, legs reaching out in the air.
    public var air: Double {
        switch activity {
        case .leap(let l):
            let u = (time - l.start) / l.duration
            return sin(.pi * min(1, max(0, u * 1.25)))
        case .fall: return 0.7
        default: return 0
        }
    }

    /// The body's turn (radians, clockwise on screen when facing right: nose down). Nose up as he
    /// leaves, nose down as he comes in to land.
    public var tilt: Double {
        switch activity {
        case .leap(let l):
            let u = min(max((time - l.start) / l.duration, 0), 1)
            let steep = min(1, abs(l.height) / size)
            return -0.2 * steep * cos(.pi * u)
        case .fall(let v): return min(0.25, max(0, -v.y / 2400 * 0.25))
        default: return 0
        }
    }

    public var isAirborne: Bool {
        switch activity {
        case .leap, .fall: return true
        default: return false
        }
    }

    /// Half the fox's length along the ground, and how far his paws stay from the end of an edge.
    var halfLength: Double { size * 0.58 }
    var margin: Double { size * 0.45 }

    // MARK: Step

    /// `puppetUp`: the puppet is on its feet (not sitting, lying or switching), so he may walk or leap.
    public mutating func step(dt: Double, input: Input, puppetUp: Bool = true) {
        let dt = min(max(dt, 0), 0.1)
        guard dt > 0 else { return }
        time += dt
        let before = position, lastVelocity = velocity

        if !placed {
            place(input)
            guard placed else { return }
        }
        followSurface(input)
        trackBusy(input, dt: dt)
        act(input, dt: dt, puppetUp: puppetUp)
        keepOffFrontWindow(input, dt: dt)
        watchPointer(input, dt: dt)

        velocity = (position - before) / dt
        acceleration = (velocity - lastVelocity) / dt
    }

    /// Clicked: a sleeping fox wakes up and sits.
    public mutating func poke() {
        if isAsleep { activity = .sit(until: time + 4) }
    }

    // MARK: Where he is

    /// He arrives on the widest stretch of the bottom of a screen, towards its right, sitting.
    private mutating func place(_ input: Input) {
        let floors = input.surfaces.filter { !$0.isWindow }
        var best: (CompanionSurface, ClosedRange<Double>)?
        var widest = 3 * size
        for s in floors {
            for span in s.spans {
                let w: Double = span.upperBound - span.lowerBound
                if w > widest { widest = w; best = (s, span) }
            }
        }
        guard let (surface, span) = best else { return }
        let x = span.upperBound - margin - size * 2
        stand(on: surface, x: max(span.lowerBound + margin, x))
        activity = .sit(until: time + 6)
        facing = -1
        placed = true
    }

    /// Puts him on an edge, sitting for a while (tests, and a fox dropped somewhere on purpose).
    mutating func put(on s: CompanionSurface, x: Double, sitting: Double = 1000) {
        stand(on: s, x: x)
        activity = .sit(until: time + sitting)
        placed = true
    }

    private mutating func stand(on s: CompanionSurface, x: Double) {
        surfaceID = s.id
        leftSurface = nil
        offset = x - s.minX
        position = SIMD2(x, s.y)
    }

    /// On an edge: ride along with it; when it goes, is flung, or his spot is covered, he drops.
    private mutating func followSurface(_ input: Input) {
        switch activity {
        case .leap, .fall: return
        default: break
        }
        guard let id = surfaceID else { return }
        guard let s = input.surfaces.first(where: { $0.id == id }) else {
            drop(velocity: SIMD2(0, 60))
            return
        }
        let flung = (s.velocity.x * s.velocity.x + s.velocity.y * s.velocity.y).squareRoot()
        if flung > Self.throwSpeed {
            drop(velocity: s.velocity * 0.5)
            return
        }
        let x = s.minX + offset
        guard s.span(containing: x) != nil else {
            position = SIMD2(x, s.y)
            drop(velocity: SIMD2(0, 40))
            return
        }
        position = SIMD2(x, s.y)
    }

    private mutating func drop(velocity v: SIMD2<Double>) {
        leftSurface = surfaceID
        surfaceID = nil
        activity = .fall(velocity: v)
        speed = 0
    }

    // MARK: What he is doing

    private mutating func trackBusy(_ input: Input, dt: Double) {
        if input.idleSeconds < 5 { busyFor += dt } else if input.idleSeconds > 30 { busyFor = 0 }
    }

    private var busy: Bool { busyFor > 10 }

    private mutating func act(_ input: Input, dt: Double, puppetUp: Bool) {
        switch activity {
        case .stand(let until), .sit(let until):
            speed = 0
            if time >= until { next(input) }
        case .sleep(let since):
            speed = 0
            if input.idleSeconds > Self.wakeAfterIdle || time - since > Self.longestNap {
                busyFor = 0
                activity = .stand(until: time + 1.5)
            }
        case .walk(let target):
            guard puppetUp else { speed = 0; return }
            guard let id = surfaceID, let s = input.surfaces.first(where: { $0.id == id }) else { return }
            let d = target - position.x
            if abs(d) < 2 {
                speed = 0
                next(input)
                return
            }
            facing = d < 0 ? -1 : 1
            let top = size * 0.55 * (busy ? 0.8 : 1)
            let wanted = min(top, (2 * size * 1.6 * abs(d)).squareRoot())
            speed += (wanted - speed) * (1 - exp(-(wanted > speed ? 3 : 6) * dt))
            var x = position.x + facing * speed * dt
            if let span = s.span(containing: position.x) {
                x = min(max(x, span.lowerBound + margin), span.upperBound - margin)
            }
            position.x = x
            offset = x - s.minX
        case .crouch(let until, let leap):
            speed = 0
            if time >= until {
                var l = leap
                l.from = position
                l.start = time
                surfaceID = nil
                activity = .leap(l)
            }
        case .leap(let l):
            let u = (time - l.start) / l.duration
            guard let s = input.surfaces.first(where: { $0.id == l.surface }) else {
                activity = .fall(velocity: SIMD2(facing * 150, 0))
                return
            }
            let to = SIMD2(s.minX + l.offset, s.y)
            if u >= 1 {
                stand(on: s, x: to.x)
                activity = .land(until: time + 0.18)
                return
            }
            let e = u * 0.7 + (u * u * (3 - 2 * u)) * 0.3
            position = l.from + (to - l.from) * e
            position.y += l.height * sin(.pi * u)
        case .fall(var v):
            v.y -= Self.gravity * dt
            v.x *= exp(-1.5 * dt)
            let next = position + v * dt
            // The highest edge he passes through on the way down catches him.
            let catcher = input.surfaces
                .filter { $0.y <= position.y + 0.5 && $0.y >= next.y && $0.span(containing: next.x) != nil
                    && $0.id != input.frontWindow && $0.id != leftSurface }
                .max { $0.y < $1.y }
            if let s = catcher {
                stand(on: s, x: next.x)
                if let span = s.span(containing: next.x) {
                    position.x = min(max(next.x, span.lowerBound + margin), span.upperBound - margin)
                    offset = position.x - s.minX
                }
                activity = .land(until: time + 0.18)
                return
            }
            position = next
            activity = .fall(velocity: v)
            // Fell past everything (between screens, say): back onto the nearest floor.
            let floors = input.surfaces.filter { !$0.isWindow }
            if let lowest = floors.map(\.y).min(), position.y < lowest - size * 3 {
                placed = false
                place(input)
            }
        case .land(let until):
            speed = 0
            if time >= until { next(input) }
        }
    }

    /// Chooses what to do next.
    private mutating func next(_ input: Input) {
        guard let id = surfaceID, let s = input.surfaces.first(where: { $0.id == id }),
              let span = s.span(containing: position.x) else {
            activity = .stand(until: time + 1)
            return
        }
        // Busy for a while: curl up for a nap (not on the front window; he leaves that first).
        if busyFor > Self.napAfterBusy, id != input.frontWindow {
            activity = .sleep(since: time)
            return
        }
        let calm = busy ? 0.35 : 1.0
        let pace = 1 / max(0.3, liveliness * calm)
        let r = Double.random(in: 0..<1, using: &rng)
        let room = (span.lowerBound + margin)...(span.upperBound - margin)
        if busy {
            // While you work: mostly sitting, a short walk now and then; at most one move a minute or so.
            if r < 0.75 || room.upperBound - room.lowerBound < size {
                activity = .sit(until: time + Double.random(in: 25...50, using: &rng) * pace / 2)
            } else {
                let x = min(max(position.x + Double.random(in: -1.5...1.5, using: &rng) * size, room.lowerBound), room.upperBound)
                activity = .walk(toX: x)
            }
            return
        }
        if r < 0.2, let leap = leapTarget(input, from: s) {
            facing = leap.offset + (input.surfaces.first { $0.id == leap.surface }?.minX ?? 0) < position.x ? -1 : 1
            activity = .crouch(until: time + 0.34, leap: leap)
        } else if r < 0.6, room.upperBound - room.lowerBound > size {
            var x = Double.random(in: room, using: &rng)
            if abs(x - position.x) < size { x = position.x + (x < position.x ? -1 : 1) * size }
            activity = .walk(toX: min(max(x, room.lowerBound), room.upperBound))
        } else if r < 0.85 {
            activity = .sit(until: time + Double.random(in: 5...12, using: &rng) * pace)
        } else {
            activity = .stand(until: time + Double.random(in: 2...5, using: &rng) * pace)
        }
    }

    /// Another edge within a leap: up onto a window top, or down to one below.
    func leapTarget(_ input: Input, from current: CompanionSurface, avoidFront: Bool = true) -> Leap? {
        var rng = self.rng
        var options: [Leap] = []
        for s in input.surfaces where s.id != current.id && !(avoidFront && s.id == input.frontWindow) {
            for span in s.spans where span.upperBound - span.lowerBound > 2.2 * size {
                let x = min(max(position.x + facing * size, span.lowerBound + margin), span.upperBound - margin)
                let dx = abs(x - position.x), dy = s.y - position.y
                guard dx <= 4 * size, dy <= 2.5 * size, dy >= -7 * size, dx + abs(dy) > 0.5 * size else { continue }
                let height = dy > 0 ? dy + 0.5 * size : 0.4 * size
                options.append(Leap(from: position, surface: s.id, offset: x - s.minX, start: 0,
                                    duration: 0.45 + 0.0016 * (dx + abs(dy)) * 90 / size, height: height))
            }
        }
        return options.randomElement(using: &rng)
    }

    /// He never stays on the front window, so he never sits over what you are working on.
    private mutating func keepOffFrontWindow(_ input: Input, dt: Double) {
        guard let id = surfaceID, id == input.frontWindow else { frontFor = 0; return }
        switch activity {
        case .leap, .fall, .crouch, .land: return
        default: break
        }
        frontFor += dt
        guard frontFor > 1.5, let s = input.surfaces.first(where: { $0.id == id }) else { return }
        frontFor = 0
        if let leap = leapTarget(input, from: s) {
            facing = leap.offset + (input.surfaces.first { $0.id == leap.surface }?.minX ?? 0) < position.x ? -1 : 1
            activity = .crouch(until: time + 0.3, leap: leap)
        } else if let floor = input.surfaces.filter({ !$0.isWindow && $0.y < s.y && $0.span(containing: position.x) != nil })
                    .max(by: { $0.y < $1.y }) {
            // Nowhere near to leap to: hop down in front of the window to the floor below.
            activity = .crouch(until: time + 0.3, leap: Leap(from: position, surface: floor.id, offset: position.x + facing * size * 0.6 - floor.minX,
                                                              start: 0, duration: 0.55, height: 0.3 * size))
        }
    }

    // MARK: The pointer

    private mutating func watchPointer(_ input: Input, dt: Double) {
        guard let p = input.pointer, !isAsleep, !isAirborne else {
            look += (0 - look) * min(1, 4 * dt)
            behindFor = 0
            return
        }
        let head = position + SIMD2(facing * size * 0.45, size * 0.8)
        let d = p - head
        let distance = (d.x * d.x + d.y * d.y).squareRoot()
        var wanted = 0.0
        if distance < 4.5 * size {
            if d.x * facing > -10 {
                wanted = min(max(atan2(-d.y, abs(d.x)) * 0.6, -0.28), 0.22)
                behindFor = 0
            } else if speed < 2 {
                behindFor += dt
                if behindFor > 0.7 { facing = -facing; behindFor = 0 }
            }
            // A quick flick just in front of him, near his level: he pounces at it.
            let flick = (input.pointerVelocity.x * input.pointerVelocity.x + input.pointerVelocity.y * input.pointerVelocity.y).squareRoot()
            let ahead = (p.x - position.x) * facing
            if flick > 1500, ahead > 0.9 * size, ahead < 3.6 * size, abs(p.y - position.y) < 1.3 * size,
               let id = surfaceID, let s = input.surfaces.first(where: { $0.id == id }), let span = s.span(containing: position.x) {
                switch activity {
                case .stand, .sit, .walk:
                    let x = min(max(p.x, span.lowerBound + margin), span.upperBound - margin)
                    if abs(x - position.x) > 0.5 * size {
                        activity = .crouch(until: time + 0.34, leap: Leap(from: position, surface: id, offset: x - s.minX, start: 0,
                                                                          duration: 0.58, height: 0.6 * size))
                    }
                default: break
                }
            }
        } else {
            behindFor = 0
        }
        if case .sit = activity { wanted = min(max(wanted, -0.14), 0.12) }
        look += (wanted - look) * min(1, 6 * dt)
    }
}
