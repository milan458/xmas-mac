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
/// You can pick him up and throw him, and stroke him with the pointer. Each season gives him things to
/// do with what is on the desktop: he dives into the snow or the fallen leaves, chases butterflies and
/// falling petals, carries a leaf up to a window top, snaps at snowflakes and naps by the campfire.
/// Positions are global points, y up; `position` is the ground under his middle.
public struct Companion {
    /// Something he does in one place for a moment.
    public enum Gesture: Equatable, Sendable {
        /// Nose to the ground.
        case sniff
        /// Chest down, rump up: a long stretch.
        case stretch
        case yawn
        /// Shakes himself off (snow, leaves or rain).
        case shake
        case wag
        case lookAround
        /// Snaps at falling snowflakes.
        case snap
        /// Still, head cocked to the ground, listening for something under the snow or the leaves.
        case listen
        /// Turns round and round before lying down.
        case circle
        /// Being stroked: eyes closed, leaning in, wagging.
        case petted
        /// Picks up a leaf or a petal.
        case pickUp
        /// Lets go of what he carries.
        case putDown
    }

    public enum Pace: Equatable, Sendable { case amble, walk, trot }

    /// What he dives into.
    public enum Cover: Equatable, Sendable { case snow, leaves }

    public enum LeapKind: Equatable, Sendable {
        case hop
        case pounce
        /// Nose first into the snow or the leaves.
        case dive(Cover)
    }

    public enum Activity: Equatable {
        case stand(until: Double)
        case sit(until: Double)
        case sleep(since: Double)
        case walk(toX: Double, pace: Pace)
        case gesture(Gesture, start: Double, until: Double)
        /// After a butterfly, a falling leaf or a petal (by its id).
        case chase(thing: Int, until: Double)
        /// Gathering himself before a leap.
        case crouch(until: Double, leap: Leap)
        case leap(Leap)
        case fall(velocity: SIMD2<Double>)
        case land(until: Double)
        /// Head first in the snow or the leaves after a dive.
        case buried(until: Double, cover: Cover)
        /// Picked up by the pointer.
        case held
        /// Rolling over in the snow: curled up, a roll forward, a wriggle, then up and a shake.
        case roll(start: Double, from: Double)
        /// Nose down, pushing a snowball he started through the drift so it grows (`ball` is nil until
        /// the app has made it).
        case push(ball: Int?, toX: Double, start: Double)
        /// Playing with a snowball the way a cat plays with a ball.
        case play(ball: Int, mode: PlayMode, since: Double)
        /// After a snowman's scarf: sneaking up on it, sitting by it looking pleased with himself, then
        /// off with the scarf in his mouth.
        case heist(snowman: Int, phase: Heist)
    }

    public enum Heist: Equatable {
        case sneak
        case gloat(until: Double)
        case flee(toX: Double)
    }

    /// The parts of a game with a ball: crouched, watching it and wiggling; batting it with a paw;
    /// running after it; a paw holding it still.
    public enum PlayMode: Equatable {
        case stalk(until: Double)
        case swipe(start: Double, hit: Bool)
        case chase
        case trap(until: Double)
        /// Over on his back with it hugged to his chest, bunny-kicking it, until `until`; then a kick that
        /// sends it flying (or he lets it roll off) and he gets up after it.
        case onBack(start: Double, until: Double)
    }

    public struct Leap: Equatable {
        public var from: SIMD2<Double>
        public var surface: Int
        /// Where he lands, from the target edge's left end (so a moving window carries the spot).
        public var offset: Double
        public var start: Double
        public var duration: Double
        public var height: Double
        public var kind: LeapKind = .hop
    }

    /// Something on the desktop he can chase or watch.
    public struct Thing: Equatable, Sendable {
        public enum Kind: Equatable, Sendable { case butterfly, leaf, petal, firefly }
        public var id: Int
        public var kind: Kind
        public var position: SIMD2<Double>
        public init(id: Int, kind: Kind, position: SIMD2<Double>) {
            self.id = id
            self.kind = kind
            self.position = position
        }
    }

    /// A snowman on the ground: the ground under its middle, the size of its bottom ball, and whether
    /// it is wearing its scarf.
    public struct Snowman: Equatable, Sendable {
        public var id: Int
        public var ground: SIMD2<Double>
        public var radius: Double
        public var hasScarf: Bool
        /// The edge it stands on, if known (it may stand on deep snow, above the edge itself).
        public var surface: Int?
        public init(id: Int, ground: SIMD2<Double>, radius: Double, hasScarf: Bool = true, surface: Int? = nil) {
            self.id = id
            self.ground = ground
            self.radius = radius
            self.hasScarf = hasScarf
            self.surface = surface
        }

        /// Whether it stands on this edge.
        func stands(on s: CompanionSurface) -> Bool {
            if let surface { return surface == s.id && s.span(containing: ground.x) != nil }
            return abs(s.y - ground.y) < 8 && s.span(containing: ground.x) != nil
        }
    }

    /// A snowball on the desktop: its middle, size and speed, and the edge it rests on (nil in the air).
    public struct Ball: Equatable, Sendable {
        public var id: Int
        public var position: SIMD2<Double>
        public var radius: Double
        public var velocity: SIMD2<Double>
        public var surface: Int?
        public init(id: Int, position: SIMD2<Double>, radius: Double, velocity: SIMD2<Double> = .zero, surface: Int?) {
            self.id = id
            self.position = position
            self.radius = radius
            self.velocity = velocity
            self.surface = surface
        }
    }

    /// The season and the weather, and what lies about.
    public struct World {
        public var season: Season?
        public var snowing = false
        public var raining = false
        /// Counts lightning strikes; each new one startles him.
        public var thunder = 0
        /// Where the campfire stands (global, the ground under it).
        public var campfire: SIMD2<Double>?
        public var things: [Thing] = []
        /// How deep the snow is (points) and how many fallen leaves lie within a fox's length, at a point
        /// on an edge.
        public var cover: ((_ surface: Int, _ x: Double) -> (snow: Double, leaves: Int))?
        /// Local hour, 0...23.
        public var hour = 12
        /// Snowballs he can play with (not ones being carried or part of a snowman).
        public var balls: [Ball] = []
        /// Snowmen on the ground.
        public var snowmen: [Snowman] = []

        public init(season: Season? = nil, snowing: Bool = false, raining: Bool = false, thunder: Int = 0,
                    campfire: SIMD2<Double>? = nil, things: [Thing] = [],
                    cover: ((Int, Double) -> (snow: Double, leaves: Int))? = nil, hour: Int = 12,
                    balls: [Ball] = [], snowmen: [Snowman] = []) {
            self.season = season
            self.snowing = snowing
            self.raining = raining
            self.thunder = thunder
            self.campfire = campfire
            self.things = things
            self.cover = cover
            self.hour = hour
            self.balls = balls
            self.snowmen = snowmen
        }
    }

    public struct Input {
        public var surfaces: [CompanionSurface]
        public var frontWindow: Int?
        public var pointer: SIMD2<Double>?
        public var pointerVelocity: SIMD2<Double>
        /// Seconds since the last key press or mouse move.
        public var idleSeconds: Double
        /// Seconds since the last key press: typing is what counts as working (moving the mouse about
        /// is being around, and he stays playful). Nil: the same as `idleSeconds`.
        public var typingIdle: Double?
        /// Where the pointer holds him, while it does.
        public var heldAt: SIMD2<Double>?
        /// The pointer is stroking him.
        public var petting: Bool
        public var world: World

        public init(surfaces: [CompanionSurface], frontWindow: Int? = nil, pointer: SIMD2<Double>? = nil,
                    pointerVelocity: SIMD2<Double> = .zero, idleSeconds: Double = 999, typingIdle: Double? = nil,
                    heldAt: SIMD2<Double>? = nil, petting: Bool = false, world: World = World()) {
            self.surfaces = surfaces
            self.frontWindow = frontWindow
            self.pointer = pointer
            self.pointerVelocity = pointerVelocity
            self.idleSeconds = idleSeconds
            self.typingIdle = typingIdle
            self.heldAt = heldAt
            self.petting = petting
            self.world = world
        }

        var typing: Double { typingIdle ?? idleSeconds }
    }

    /// What the app should show around him.
    public enum Event: Equatable {
        /// Snow, leaves or water thrown up (a dive, a shake).
        case burst(at: SIMD2<Double>, kind: Burst, direction: Double, strength: Double)
        /// He picked up (or let go of) a leaf or a petal at his mouth.
        case pickedUp(Thing.Kind)
        case putDown(Thing.Kind, at: SIMD2<Double>)
        /// He starts a snowball with his nose: make one this size here (its middle).
        case makeBall(at: SIMD2<Double>, radius: Double)
        /// A paw hits a ball: it rolls off at this speed (and hops, if y is above 0).
        case bat(Int, velocity: SIMD2<Double>)
        /// On his back he holds a ball in his paws: keep its middle here this step.
        case cradle(Int, at: SIMD2<Double>)
        /// His nose pushes a ball along: its near side stays at his nose, rolling at his speed.
        case shove(Int, toX: Double, speed: Double)
        /// He rolled over here: the snow on this stretch of an edge is pressed down.
        case flatten(surface: Int, from: Double, to: Double)
        /// He took this snowman's scarf, or let go of it (it goes back on the snowman).
        case tookScarf(snowman: Int)
        case gaveScarfBack(snowman: Int)
    }

    public enum Burst: Equatable, Sendable { case snow, leaves, water }

    /// How he looks this moment, for the puppet.
    public struct Expression: Equatable {
        public var bow = 0.0
        public var shake = 0.0
        public var wag = 0.0
        public var mouthOpen = false
        public var eyesClosed = false
        /// Above 1: trotting.
        public var stride = 1.0
        /// How far he is sunk into the snow or the leaves (points).
        public var sink = 0.0
        /// 0...1, the near front paw batting.
        public var swipe = 0.0
        /// 0...1, on his back kicking a hugged snowball with his hind legs.
        public var kick = 0.0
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
    public private(set) var placed = false
    /// What he carries in his mouth.
    public private(set) var carrying: Thing.Kind?
    /// Held up: how far he swings about the scruff (radians, clockwise in fox space: nose down).
    public private(set) var swing = 0.0
    /// Things to show this step (cleared at the start of each step).
    public private(set) var events: [Event] = []

    private var pointerLook = 0.0
    /// When he last played with a ball on his back.
    private var lastOnBack = -100.0
    private var offset = 0.0
    /// The edge he was thrown or dropped from: it does not catch him again on the way down.
    private var leftSurface: Int?
    private var time = 0.0
    private var busyFor = 0.0
    /// A nap he chose himself (not while you type) ends then.
    private var napEnds: Double?
    private var napLength: Double?
    /// When the game with a ball ends, and how big the snowball he pushes should get.
    private var playUntil = 0.0
    private var pushUntilRadius = 24.0
    private var behindFor = 0.0
    private var frontFor = 0.0
    private var pace: Pace = .walk
    /// What he means to do next, in order, before choosing anything new.
    private var plan: [Step] = []
    private var pettedUntil = -1.0
    private var awayLongest = 0.0
    private var lastThunder = 0
    private var wasRaining = false
    private var thrown = false
    /// The snowman whose scarf he has in his mouth, and when he gets bored of it.
    public private(set) var scarf: Int?
    private var scarfUntil = 0.0
    /// Let go by the pointer and not landed yet.
    private var fromHand = false
    /// The window you set him down on: he stays on it even when it is in front (you put him there).
    private var setDownOn: Int?
    private var swingSpeed = 0.0
    private var lastHeld: SIMD2<Double>?
    private var heldVelocity = SIMD2<Double>.zero
    private var leapsInChase = 0
    /// What he is watching (a firefly), if anything.
    private var watching: Int?
    private var rng: SplitMix64

    private enum Step: Equatable {
        case gesture(Gesture, Double)
        case sit(Double)
        case sleep
        case walk(toX: Double, Pace)
        /// Walks towards the pointer's x on his edge.
        case greet
        /// Leaps onto another edge (a window top, the Dock), if one is in reach.
        case leapUp(preferDock: Bool)
        case dive(Cover)
        case roll
        /// Starts a snowball at his nose and pushes it.
        case push
        case play(Int, PlayMode)
        /// After this snowman's scarf; and the hop up that takes it.
        case heist(Int)
        case snatch(Int)
    }

    /// Seconds of steady typing or mousing before he settles down for a nap.
    public static let napAfterBusy = 120.0
    /// Seconds away from the Mac before he wakes.
    public static let wakeAfterIdle = 20.0
    /// The longest nap (seconds).
    public static let longestNap = 600.0
    /// Away this long, he greets you when you come back.
    public static let greetAfterAway = 120.0
    /// A window flung faster than this throws him off (points per second).
    public static let throwSpeed = 1100.0
    public static let gravity = 2000.0
    /// The point he is held by, from the ground under his middle, facing right (fox pixels of the
    /// drawing turned into a fraction of his height).
    static let scruff = SIMD2<Double>(80, 150) / 286
    /// How he hangs when held: nose up.
    static let hangRest = -0.95

    public init(size: Double = 90, seed: UInt64 = UInt64.random(in: 0...UInt64.max)) {
        self.size = size
        rng = SplitMix64(seed: seed)
    }

    // MARK: Outputs for the puppet

    public var wantsWhole: FoxWholePose? {
        switch activity {
        case .sit, .heist(_, .gloat): return .sit
        case .sleep: return .sleep
        default: return nil
        }
    }

    /// The roll in the snow, in seconds from its start: down low, flops onto his side, over onto his
    /// back, plays there with his legs paddling, back onto his side, up, and a shake.
    static let rollDown = 0.0...0.45, rollOver = 0.45...1.6, rollBack = 3.4...4.1, rollUp = 4.1...4.4

    /// How far over he is through the roll, by time: (seconds, belly). Straight lines between; the rig
    /// changes drawing inside a squash at each of `FoxRig.rollSwaps`, so the pace through those is quick.
    static let rollKeys: [(Double, Double)] = [
        (0, 0), (0.45, 0.5), (0.6, 0.72), (0.9, 1), (1.1, 1.05), (1.25, 1.4), (1.42, 1.65), (1.6, 2),
        (3.4, 2), (3.55, 1.6), (3.75, 1.1), (3.95, 1), (4.1, 0.65), (4.25, 0.3), (4.4, 0),
    ]

    /// 0 on his feet, 1 on his side, 2 on his back (`FoxPose.belly`).
    public var belly: Double {
        switch activity {
        case .roll(let start, _):
            return Self.along(Self.rollKeys, time - start)
        case .play(_, .onBack(let start, let until), _):
            return time < until ? Self.along(Self.onBackDown, time - start) : Self.along(Self.onBackUp, time - until)
        default:
            return 0
        }
    }

    /// Over onto his back with a snowball, and up again after it, by time (as `rollKeys`): quicker than
    /// a roll in the snow, a pounce that ends belly up.
    static let onBackDown: [(Double, Double)] = [(0, 0), (0.12, 0.5), (0.25, 0.85), (0.38, 1.3), (0.5, 1.75), (0.62, 2), (1e9, 2)]
    static let onBackUp: [(Double, Double)] = [(0, 2), (0.1, 1.7), (0.25, 1.2), (0.38, 0.7), (0.55, 0)]
    /// When, on his way over, he takes hold of the ball, and when he is over.
    static let onBackScoop = 0.3, onBackOver = 0.62

    /// The value at `u` along straight lines between `keys` (seconds, value); 0 outside them.
    static func along(_ keys: [(Double, Double)], _ u: Double) -> Double {
        guard u > 0, let next = keys.firstIndex(where: { $0.0 > u }) else { return 0 }
        let (t0, b0) = keys[next - 1], (t1, b1) = keys[next]
        return b0 + (b1 - b0) * (u - t0) / (t1 - t0)
    }

    /// The wriggle on his back: a rock from side to side (radians).
    private var wriggle: Double {
        guard case .roll(let start, _) = activity else { return 0 }
        let u = time - start - Self.rollOver.upperBound
        guard u > 0, time - start < Self.rollBack.lowerBound else { return 0 }
        let fade = min(1, u / 0.3, (Self.rollBack.lowerBound - (time - start)) / 0.3)
        return 0.16 * sin(u * 2 * .pi * 1.1) * fade
    }

    private func smooth(_ u: Double) -> Double {
        let x = min(max(u, 0), 1)
        return x * x * (3 - 2 * x)
    }

    public var isAsleep: Bool { if case .sleep = activity { return true }; return false }
    public var isHeld: Bool { activity == .held }

    /// 0...1, crouched before a jump, on landing, listening or head first in the snow.
    public var crouch: Double {
        switch activity {
        case .crouch(let until, _): return min(1, max(0, 1 - (until - time) / 0.34) * 1.4)
        case .land(let until): return 0.8 * max(0, (until - time) / 0.18)
        case .gesture(.listen, _, _): return 0.3
        case .gesture(.pickUp, let start, let until), .gesture(.putDown, let start, let until):
            return 0.35 * sin(.pi * min(1, max(0, (time - start) / (until - start))))
        case .buried: return 1
        case .play(_, .stalk, _): return 0.55
        case .play(_, .trap, _): return 0.25
        case .play(_, .onBack, _): return 1
        case .push: return 0.12
        case .heist(_, .sneak): return 0.5
        case .roll(let start, _):
            let u = time - start
            if u < Self.rollDown.upperBound { return smooth(u / Self.rollDown.upperBound) }
            if u < Self.rollUp.lowerBound { return 1 }
            return 1 - smooth((u - Self.rollUp.lowerBound) / 0.3)
        case .gesture(.circle, let start, let until):
            // Lies down at the end of turning round.
            return smooth((time - (until - 0.45)) / 0.45) * 0.9 * (time > start ? 1 : 0)
        default: return 0
        }
    }

    /// 0...1, legs reaching out in the air.
    public var air: Double {
        switch activity {
        case .leap(let l):
            let u = (time - l.start) / l.duration
            if case .dive = l.kind { return min(1, u * 2.5) }
            return sin(.pi * min(1, max(0, u * 1.25)))
        case .fall: return 0.7
        default: return 0
        }
    }

    /// The body's turn (radians, clockwise on screen when facing right: nose down). Nose up as he
    /// leaves, nose down as he comes in to land; steeply nose down into a dive.
    public var tilt: Double {
        switch activity {
        case .leap(let l):
            let u = min(max((time - l.start) / l.duration, 0), 1)
            if case .dive = l.kind { return -0.35 + 1.15 * u * u }
            let steep = min(1, abs(l.height) / size)
            return -0.2 * steep * cos(.pi * u)
        case .fall(let v): return min(0.25, max(0, -v.y / 2400 * 0.25))
        case .buried: return 0.55
        case .gesture(.sniff, _, _): return 0.06
        case .gesture(.pickUp, _, _), .gesture(.putDown, _, _): return 0.12
        case .roll: return wriggle
        case .play(_, .onBack(let start, let until), _) where time < until:
            // Rocking with the kicks.
            let u = time - start - Self.onBackOver
            return u > 0 ? 0.07 * sin(u * 2 * .pi * 1.6) * min(1, u / 0.3) : 0
        default: return 0
        }
    }

    public var isAirborne: Bool {
        switch activity {
        case .leap, .fall: return true
        default: return false
        }
    }

    /// Where the head turns (radians, clockwise on screen when facing right: looking down).
    public var look: Double {
        switch activity {
        case .gesture(let g, let start, let until):
            let u = min(1, max(0, (time - start) / max(0.01, until - start)))
            switch g {
            case .sniff: return 0.42 + 0.05 * sin(time * 9)
            case .stretch: return -0.3 * bump(u, 0.25, 0.75)
            case .yawn: return -0.3 * bump(u, 0.2, 0.8)
            case .lookAround: return 0.22 * sin(u * 2 * .pi * 1.5) - 0.08
            case .snap: return -0.45 + 0.08 * sin(time * 20)
            case .listen: return 0.32
            case .petted: return -0.12
            case .pickUp, .putDown: return 0.5 * sin(.pi * u)
            default: break
            }
        case .push:
            return 0.46
        default: break
        }
        return pointerLook
    }

    public var expression: Expression {
        var e = Expression()
        switch activity {
        case .walk(_, let p): e.stride = p == .trot ? 1.45 : (p == .amble ? 0.8 : 1)
        case .chase, .play, .heist(_, .flee): e.stride = 1.45
        case .push, .heist(_, .sneak): e.stride = 0.8
        default: break
        }
        switch activity {
        case .gesture(let g, let start, let until):
            let u = min(1, max(0, (time - start) / max(0.01, until - start)))
            switch g {
            case .stretch:
                let b = bump(u, 0.25, 0.75)
                e.bow = b
                e.wag = 0.4 * b
                e.eyesClosed = b > 0.6
            case .yawn:
                let m = bump(u, 0.2, 0.8)
                e.mouthOpen = m > 0.3
                e.eyesClosed = m > 0.05
            case .shake: e.shake = bump(u, 0.08, 0.85)
            case .wag: e.wag = 1
            case .snap: e.mouthOpen = sin(u * .pi * 7) > 0.55
            case .petted:
                e.eyesClosed = true
                e.wag = 0.8
            default: break
            }
        case .buried(let until, _):
            e.sink = size * 0.42 * min(1, max(0, (until - time) / 0.25))
        case .play(_, let mode, _):
            switch mode {
            case .stalk:
                // Chest down, rump up, the tail lashing.
                e.bow = 0.45
                e.wag = 0.55
            case .swipe(let start, _):
                e.swipe = sin(.pi * min(1, max(0, (time - start) / 0.34)))
            case .trap:
                e.swipe = 0.45
                e.wag = 0.3
            case .chase:
                break
            case .onBack(let start, let until):
                // Laughing, eyes screwed up now and then, legs going, tail too.
                let u = time - start
                e.mouthOpen = sin(u * 4) > -0.3
                e.eyesClosed = sin(u * 1.7) > 0.2
                e.wag = 0.6
                e.kick = time < until ? min(1, max(0, (u - 0.45) / 0.3)) : max(0, 1 - (time - until) / 0.15)
            }
        case .push:
            e.wag = 0.25
        case .heist(_, .sneak):
            e.wag = 0.15
        case .heist(_, .gloat):
            // Pleased with himself: a grin and a slow wag.
            e.mouthOpen = true
            e.wag = 0.6
        case .heist(_, .flee):
            e.wag = 0.8
        case .roll(let start, _):
            // Happy on his back: mouth open, eyes screwed up, tail going.
            let u = time - start
            if u > Self.rollOver.lowerBound + 0.3 && u < Self.rollBack.upperBound {
                e.mouthOpen = sin(u * 5) > -0.4
                e.eyesClosed = true
                e.wag = 0.5
            }
        case .sleep:
            if time < pettedUntil { e.wag = 0.3 }
        default: break
        }
        if time < pettedUntil {
            e.eyesClosed = true
            e.wag = max(e.wag, 0.8)
        }
        if carrying != nil || scarf != nil { e.mouthOpen = false }
        return e
    }

    private func bump(_ u: Double, _ a: Double, _ b: Double) -> Double {
        if u < a { return sin(.pi / 2 * u / a) }
        if u > b { return sin(.pi / 2 * (1 - u) / (1 - b)) }
        return 1
    }

    /// Half the fox's length along the ground, and how far his paws stay from the end of an edge.
    var halfLength: Double { size * 0.58 }
    var margin: Double { size * 0.45 }

    /// Whether a point (global) is on him: for picking him up, stroking him and clicking him.
    public func contains(_ p: SIMD2<Double>) -> Bool {
        guard placed else { return false }
        let half = isAsleep ? size * 0.62 : size * 0.55
        let top = isAsleep ? size * 0.62 : size * 0.95
        if isHeld {
            let scruffAt = position + SIMD2(facing * Self.scruff.x, Self.scruff.y) * size
            return abs(p.x - scruffAt.x) < size * 0.6 && p.y < scruffAt.y + size * 0.3 && p.y > scruffAt.y - size * 1.1
        }
        return abs(p.x - position.x) < half && p.y >= position.y - 4 && p.y <= position.y + top
    }

    // MARK: Step

    /// `puppetUp`: the puppet is on its feet (not sitting, lying or switching), so he may walk or leap.
    public mutating func step(dt: Double, input: Input, puppetUp: Bool = true) {
        let dt = min(max(dt, 0), 0.1)
        guard dt > 0 else { return }
        time += dt
        events.removeAll(keepingCapacity: true)
        let before = position, lastVelocity = velocity

        if !placed {
            place(input)
            guard placed else { return }
        }
        if holdOrLetGo(input, dt: dt) {
            velocity = (position - before) / dt
            acceleration = (velocity - lastVelocity) / dt
            return
        }
        followSurface(input)
        trackBusy(input, dt: dt)
        react(input)
        act(input, dt: dt, puppetUp: puppetUp)
        if scarf != nil {
            switch activity {
            case .roll, .play, .push, .buried, .chase, .sleep: giveScarfBack()
            default: break
            }
        }
        keepOffFrontWindow(input, dt: dt)
        watchPointer(input, dt: dt)
        if !isHeld { swing += (0 - swing) * min(1, dt * 6) }

        velocity = (position - before) / dt
        acceleration = (velocity - lastVelocity) / dt
    }

    // MARK: Asked from the Pet page

    private var canBeAsked: Bool {
        switch activity {
        case .held, .leap, .fall, .crouch, .buried, .roll, .play(_, .onBack, _): return false
        default: return placed && surfaceID != nil
        }
    }

    /// Plays with this snowball (one just thrown to him, say).
    public mutating func playWith(ball id: Int) {
        plan = [.play(id, .stalk(until: 0))]
        if canBeAsked { activity = .stand(until: time) }
    }

    /// Rolls over where he is.
    public mutating func rollOver() {
        plan = [.roll]
        if canBeAsked { activity = .stand(until: time) }
    }

    /// Goes after a snowman's scarf (`World.snowmen`). False if he can't now (asleep, held, already
    /// has one).
    public mutating func stealScarf(from snowman: Int) -> Bool {
        guard canBeAsked, scarf == nil, !isAsleep else { return false }
        plan = [.heist(snowman)]
        activity = .stand(until: time)
        return true
    }

    /// A snowball thrown at him: true if it hit him. He lets go of a scarf, gives himself a shake and
    /// looks round for who threw it.
    public mutating func hit(at p: SIMD2<Double>) -> Bool {
        guard placed, !isHeld, contains(p) else { return false }
        giveScarfBack()
        guard surfaceID != nil, !isAirborne else { return true }
        plan = [.gesture(.shake, 0.9), .gesture(.lookAround, 1.6)]
        activity = .land(until: time + 0.3)
        return true
    }

    private mutating func giveScarfBack() {
        guard let id = scarf else { return }
        scarf = nil
        events.append(.gaveScarfBack(snowman: id))
    }

    /// Lies down for a nap of a minute or two.
    public mutating func napNow() {
        napLength = Double.random(in: 60...180, using: &rng)
        plan = [.gesture(.circle, 1.9), .sleep]
        if canBeAsked { activity = .stand(until: time) }
    }

    /// Wakes him if he is asleep.
    public mutating func wake() { poke() }

    /// Puts him back on the bottom of the main screen (lost between screens, say).
    public mutating func findAgain() {
        placed = false
        plan.removeAll()
        carrying = nil
    }

    /// What he is doing, in a few words, for the Pet page.
    public var doing: String {
        switch activity {
        case .stand: return "Standing about"
        case .sit: return watching != nil ? "Watching the fireflies" : (scarf != nil ? "Sitting with a snowman's scarf" : "Sitting")
        case .sleep: return "Asleep"
        case .walk(_, let p): return p == .trot ? "Trotting" : (p == .amble ? "Sniffing about" : "Walking")
        case .gesture(let g, _, _):
            switch g {
            case .sniff: return "Sniffing about"
            case .stretch: return "Stretching"
            case .yawn: return "Yawning"
            case .shake: return "Shaking himself off"
            case .wag: return "Wagging"
            case .lookAround: return "Looking around"
            case .snap: return "Snapping at snowflakes"
            case .listen: return "Listening"
            case .circle: return "Getting ready for a nap"
            case .petted: return "Being stroked"
            case .pickUp: return "Picking something up"
            case .putDown: return "Putting it down"
            }
        case .chase: return "Chasing something"
        case .crouch, .leap: return "Jumping"
        case .fall: return "Falling"
        case .land: return "Landing"
        case .buried(_, let c): return c == .snow ? "Head first in the snow" : "Head first in the leaves"
        case .held: return "Being held"
        case .roll: return "Rolling in the snow"
        case .push: return "Making a snowball"
        case .play(_, .onBack, _): return "Kicking a snowball on his back"
        case .play: return "Playing with a snowball"
        case .heist(_, let phase):
            switch phase {
            case .sneak: return "Sneaking up on a snowman"
            case .gloat: return "Eyeing a snowman's scarf"
            case .flee: return "Running off with a scarf"
            }
        }
    }

    /// Clicked: a sleeping fox wakes up and sits.
    public mutating func poke() {
        if isAsleep {
            activity = .sit(until: time + 4)
            plan = [.gesture(.yawn, 1.3)]
        }
    }

    // MARK: Picked up

    /// Held by the pointer: he hangs from the scruff and swings. Let go, he is thrown with the
    /// pointer's speed and falls. Returns true while held (nothing else happens then).
    private mutating func holdOrLetGo(_ input: Input, dt: Double) -> Bool {
        guard let p = input.heldAt else {
            if isHeld {
                // Let go: thrown with the pointer's speed, at most a hard throw.
                var v = heldVelocity
                let m = (v.x * v.x + v.y * v.y).squareRoot()
                if m > 2600 { v *= 2600 / m }
                leftSurface = nil
                thrown = m > 500
                fromHand = true
                activity = .fall(velocity: v)
                lastHeld = nil
            }
            return false
        }
        if !isHeld {
            surfaceID = nil
            plan.removeAll()
            speed = 0
            swingSpeed = 0
            swing = 0
            lastHeld = p
            heldVelocity = .zero
            activity = .held
            // Dropping what he carried.
            giveScarfBack()
            if let kind = carrying {
                carrying = nil
                events.append(.putDown(kind, at: mouth))
            }
        }
        let previous = lastHeld ?? p
        let v = (p - previous) / dt
        let a = (v - heldVelocity) / dt
        heldVelocity = heldVelocity * 0.4 + v * 0.6
        lastHeld = p
        // A pendulum from the scruff: pulled forward, his body swings back (nose up).
        let forward = a.x * facing
        swingSpeed += (-26 * (swing - Self.hangRest) - 3.2 * swingSpeed - forward * 0.0016 + a.y * 0.0004) * dt
        swing += swingSpeed * dt
        swing = min(max(swing, -1.5), 0.3)
        position = p - SIMD2(facing * Self.scruff.x, Self.scruff.y) * size
        return true
    }

    /// Where his mouth is, roughly (global): a carried leaf is let go here.
    var mouth: SIMD2<Double> { position + SIMD2(facing * size * 0.5, size * 0.58) }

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
        case .leap, .fall, .held: return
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
        plan.removeAll()
    }

    // MARK: Reactions

    private mutating func trackBusy(_ input: Input, dt: Double) {
        if input.typing < 5 { busyFor += dt } else if input.typing > 30 { busyFor = 0 }
    }

    private var busy: Bool { busyFor > 10 }

    /// Things that interrupt whatever he is doing: thunder, the rain stopping, you coming back,
    /// being stroked.
    private mutating func react(_ input: Input) {
        let world = input.world
        let grounded: Bool
        switch activity {
        case .leap, .fall, .held, .buried, .crouch: grounded = false
        default: grounded = surfaceID != nil
        }

        // Thunder: he jumps.
        if world.thunder != lastThunder {
            lastThunder = world.thunder
            if grounded, let id = surfaceID, let s = input.surfaces.first(where: { $0.id == id }) {
                plan = [.gesture(.lookAround, 2.2)]
                activity = .crouch(until: time + 0.08, leap: Leap(from: position, surface: id, offset: position.x - s.minX,
                                                                  start: 0, duration: 0.42, height: size * 0.45))
                return
            }
        }

        // The rain stops: he shakes himself dry.
        if wasRaining && !world.raining && grounded && !isAsleep {
            startShake(.water)
        }
        wasRaining = world.raining

        // You come back after a while away: he greets you.
        if input.idleSeconds > Self.greetAfterAway { awayLongest = max(awayLongest, input.idleSeconds) }
        if awayLongest > 0, input.idleSeconds < 1.5 {
            awayLongest = 0
            if grounded {
                if isAsleep {
                    activity = .stand(until: time + 0.3)
                    plan = [.gesture(.yawn, 1.3), .gesture(.stretch, 1.6), .greet, .gesture(.wag, 1.6)]
                } else {
                    activity = .gesture(.lookAround, start: time, until: time + 0.6)
                    plan = [.greet, .gesture(.stretch, 1.4), .gesture(.wag, 1.4)]
                }
                return
            }
        }

        // Stroked: he stops and leans into it (asleep, he just wags a little).
        if input.petting && grounded {
            pettedUntil = time + 0.9
            switch activity {
            case .stand, .walk, .chase, .gesture(.lookAround, _, _), .gesture(.sniff, _, _):
                speed = 0
                activity = .gesture(.petted, start: time, until: time + 1.2)
            case .gesture(.petted, let start, _):
                activity = .gesture(.petted, start: start, until: time + 1.2)
            default: break
            }
        }
    }

    private mutating func startShake(_ kind: Burst) {
        plan.removeAll()
        speed = 0
        activity = .gesture(.shake, start: time, until: time + 0.95)
        events.append(.burst(at: position + SIMD2(0, size * 0.45), kind: kind, direction: 0, strength: 0.6))
    }

    // MARK: What he is doing

    private mutating func act(_ input: Input, dt: Double, puppetUp: Bool) {
        switch activity {
        case .stand(let until), .sit(let until):
            speed = 0
            if time >= until { next(input) }
        case .sleep(let since):
            speed = 0
            // A nap he chose ends in its own time; one while you type ends when you stop.
            let rested = napEnds.map { time > $0 } ?? (input.typing > Self.wakeAfterIdle)
            if rested || time - since > Self.longestNap {
                busyFor = 0
                napEnds = nil
                // Wakes slowly: a yawn, a stretch, sometimes a shake.
                activity = .stand(until: time + 0.4)
                plan = [.gesture(.yawn, 1.4), .gesture(.stretch, 1.8)]
                if Double.random(in: 0..<1, using: &rng) < 0.5 { plan.append(.gesture(.shake, 0.9)) }
            }
        case .gesture(let g, let start, let until):
            speed = 0
            if g == .circle {
                // Round once, in two turns (each drawn as a turn in depth), then down.
                for at in [0.25, 0.9] where time - start >= at && time - dt - start < at { facing = -facing }
            }
            if g == .pickUp && time >= until, carrying == nil {
                carrying = input.world.season == .spring ? .petal : .leaf
                events.append(.pickedUp(carrying!))
            }
            if g == .putDown && time >= until, let kind = carrying {
                carrying = nil
                events.append(.putDown(kind, at: mouth))
            }
            if g == .putDown && time >= until { giveScarfBack() }
            if time >= until { next(input) }
        case .walk(let target, let p):
            pace = p
            guard puppetUp else { speed = 0; return }
            walk(toward: target, input: input, dt: dt, top: size * (p == .trot ? 1.05 : (p == .amble ? 0.3 : 0.55)) * (busy ? 0.8 : 1)) {
                $0.next(input)
            }
        case .chase(let id, let until):
            pace = .trot
            guard puppetUp else { speed = 0; return }
            guard time < until, let thing = input.world.things.first(where: { $0.id == id }),
                  let sid = surfaceID, let s = input.surfaces.first(where: { $0.id == sid }),
                  let span = s.span(containing: position.x) else {
                speed = 0
                activity = .gesture(.lookAround, start: time, until: time + 1.6)
                return
            }
            let lo = span.lowerBound + margin, hi = span.upperBound - margin
            let target = min(max(thing.position.x, lo), hi)
            let dx = thing.position.x - position.x, dy = thing.position.y - position.y
            // Looking up at it.
            pointerLook = min(max(atan2(-dy, max(abs(dx), size * 0.3)) * 0.7, -0.5), 0.3)
            // Close under it and in reach: a leap at it. Twice at most, then he gives up.
            if abs(dx) < size * 0.9, dy > size * 0.15, dy < size * 3, leapsInChase < 2 {
                leapsInChase += 1
                facing = dx < 0 ? -1 : 1
                let x = min(max(thing.position.x + facing * size * 0.3, lo), hi)
                activity = .crouch(until: time + 0.22, leap: Leap(from: position, surface: sid, offset: x - s.minX, start: 0,
                                                                  duration: 0.6, height: min(max(dy * 0.85, size * 0.5), size * 1.5),
                                                                  kind: .pounce))
                if leapsInChase >= 2 { plan = [.gesture(.lookAround, 1.6), .sit(Double.random(in: 4...8, using: &rng))] }
                else { plan = [] }
                return
            }
            if abs(target - position.x) < 3 {
                speed = 0
                facing = dx < 0 ? -1 : 1
            } else {
                walk(toward: target, input: input, dt: dt, top: size * 1.05) { _ in }
            }
        case .heist(let id, let phase):
            heist(input, snowman: id, phase: phase, dt: dt, puppetUp: puppetUp)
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
                if case .dive(let cover) = l.kind {
                    activity = .buried(until: time + 1.15, cover: cover)
                    events.append(.burst(at: position + SIMD2(facing * size * 0.3, 0), kind: cover == .snow ? .snow : .leaves,
                                         direction: facing, strength: 1))
                } else {
                    activity = .land(until: time + 0.18)
                }
                return
            }
            let e = u * 0.7 + (u * u * (3 - 2 * u)) * 0.3
            position = l.from + (to - l.from) * e
            position.y += l.height * sin(.pi * u)
        case .fall(var v):
            v.y -= Self.gravity * dt
            v.x *= exp(-0.6 * dt)
            var next = position + v * dt
            // Thrown sideways, he bounces off the outer edges of the screens.
            let floors = input.surfaces.filter { !$0.isWindow }
            if let lo = floors.flatMap({ $0.spans.map(\.lowerBound) }).min(),
               let hi = floors.flatMap({ $0.spans.map(\.upperBound) }).max() {
                if next.x < lo + margin { next.x = lo + margin; v.x = abs(v.x) * 0.4 }
                if next.x > hi - margin { next.x = hi - margin; v.x = -abs(v.x) * 0.4 }
            }
            // Thrown sideways he faces the way he flies; dropped, he keeps facing as he was.
            if abs(v.x) > 120 { facing = v.x < 0 ? -1 : 1 }
            // The highest edge he passes through on the way down catches him.
            let catcher = input.surfaces
                .filter { $0.y <= position.y + 0.5 && $0.y >= next.y && $0.span(containing: next.x) != nil
                    && $0.id != leftSurface }
                .max { $0.y < $1.y }
            if let s = catcher {
                stand(on: s, x: next.x)
                setDownOn = fromHand ? s.id : nil
                fromHand = false
                if let span = s.span(containing: next.x) {
                    position.x = min(max(next.x, span.lowerBound + margin), span.upperBound - margin)
                    offset = position.x - s.minX
                }
                let hard = -v.y > 900
                activity = .land(until: time + (hard ? 0.3 : 0.18))
                // After a throw or a long fall he shakes himself off.
                if thrown || hard {
                    plan = [.gesture(.shake, 0.9)]
                    if let c = input.world.cover?(s.id, position.x), c.snow > 4 {
                        events.append(.burst(at: position, kind: .snow, direction: facing, strength: 0.6))
                    }
                }
                thrown = false
                return
            }
            position = next
            activity = .fall(velocity: v)
            // Fell past everything (between screens, say): back onto the nearest floor.
            if let lowest = floors.map(\.y).min(), position.y < lowest - size * 3 {
                placed = false
                place(input)
            }
        case .land(let until):
            speed = 0
            if time >= until { next(input) }
        case .buried(let until, let cover):
            speed = 0
            if time >= until {
                // Out he pops, and shakes it off.
                plan = [.sit(Double.random(in: 3...6, using: &rng))]
                activity = .gesture(.shake, start: time, until: time + 0.95)
                events.append(.burst(at: position + SIMD2(0, size * 0.4), kind: cover == .snow ? .snow : .leaves,
                                     direction: 0, strength: 0.7))
            }
        case .held:
            break
        case .roll(let start, let from):
            speed = 0
            actRoll(input, start: start, from: from, dt: dt)
        case .push(let ball, let toX, let start):
            pace = .amble
            guard puppetUp else { speed = 0; return }
            actPush(input, ball: ball, toX: toX, start: start, dt: dt)
        case .play(let ball, let mode, let since):
            pace = .trot
            actPlay(input, ball: ball, mode: mode, since: since, dt: dt, puppetUp: puppetUp)
        }
    }

    // MARK: Snow play

    /// The edge he stands on and the stretch of it he can use.
    private func ground(_ input: Input) -> (CompanionSurface, ClosedRange<Double>)? {
        guard let id = surfaceID, let s = input.surfaces.first(where: { $0.id == id }),
              let span = s.span(containing: position.x) else { return nil }
        return (s, (span.lowerBound + margin)...(span.upperBound - margin))
    }

    private mutating func startRoll(_ room: ClosedRange<Double>) {
        // Rolls towards the side with room for a body length.
        let reach = size * 0.9
        if facing > 0 ? position.x + reach > room.upperBound : position.x - reach < room.lowerBound { facing = -facing }
        speed = 0
        activity = .roll(start: time, from: position.x)
    }

    private mutating func actRoll(_ input: Input, start: Double, from: Double, dt: Double) {
        guard let (s, room) = ground(input) else { return }
        let u = time - start, before = u - dt
        let snow = input.world.cover?(s.id, position.x).snow ?? 0
        func burst(_ strength: Double, _ direction: Double) {
            guard snow > 2 else { return }
            events.append(.burst(at: position + SIMD2(0, size * 0.15), kind: .snow, direction: direction, strength: strength))
        }
        // Going over carries him half a length along.
        if Self.rollOver.contains(u) || Self.rollBack.contains(u) {
            let back = u >= Self.rollBack.lowerBound
            let k = back ? (u - Self.rollBack.lowerBound) / 0.7 : (u - Self.rollOver.lowerBound) / 1.15
            let x = from + facing * size * (back ? 0.35 + 0.2 * smooth(k) : 0.35 * smooth(k))
            position.x = min(max(x, room.lowerBound), room.upperBound)
            offset = position.x - s.minX
        }
        // Snow flies as he goes over and back, and in puffs while he wriggles.
        for at in [0.6, 1.6, 3.55] where u >= at && before < at { burst(0.5, facing) }
        if u > Self.rollOver.upperBound && u < Self.rollBack.lowerBound,
           Int((u - 1) / 0.38) != Int((before - 1) / 0.38) {
            burst(0.22, sin(u * 2 * .pi * 1.3) > 0 ? 1 : -1)
        }
        if u >= Self.rollUp.upperBound {
            if snow > 1 {
                events.append(.flatten(surface: s.id, from: min(from, position.x) - size * 0.4,
                                       to: max(from, position.x) + size * 0.4))
            }
            activity = .stand(until: time + 0.1)
            plan = [.gesture(.shake, 0.9)]
            if snow > 1 { events.append(.burst(at: position + SIMD2(0, size * 0.45), kind: .snow, direction: 0, strength: 0.6)) }
        }
    }

    /// After a snowman's scarf: down to its edge if he is up on a window, sneaking up low, a moment
    /// sitting beside it grinning, a hop up that takes the scarf, then off with it at a trot.
    private mutating func heist(_ input: Input, snowman id: Int, phase: Heist, dt: Double, puppetUp: Bool) {
        guard let sid = surfaceID, let s = input.surfaces.first(where: { $0.id == sid }) else { return }
        switch phase {
        case .sneak:
            guard let man = input.world.snowmen.first(where: { $0.id == id && $0.hasScarf }) else {
                activity = .gesture(.lookAround, start: time, until: time + 1.4)
                return
            }
            let span = s.span(containing: position.x)
            let onIt = man.stands(on: s) && span.map { $0.contains(man.ground.x) } == true
            guard onIt else {
                // Down to the snowman's edge first, in front of the window.
                guard let floor = input.surfaces.first(where: { man.stands(on: $0) }),
                      floor.y < s.y, let landing = floor.span(containing: man.ground.x) else {
                    activity = .stand(until: time + 1)
                    return
                }
                facing = man.ground.x < position.x ? -1 : 1
                let x = min(max(position.x + facing * size * 0.8, landing.lowerBound + margin), landing.upperBound - margin)
                activity = .crouch(until: time + 0.3, leap: Leap(from: position, surface: floor.id, offset: x - floor.minX,
                                                                 start: 0, duration: 0.55, height: 0.3 * size))
                plan = [.heist(id)]
                return
            }
            pace = .amble
            guard puppetUp else { speed = 0; return }
            let side: Double = position.x < man.ground.x ? -1 : 1
            let stop = man.ground.x + side * (man.radius + size * 0.45)
            walk(toward: stop, input: input, dt: dt, top: size * 1.2) { f in
                f.facing = -side
                f.activity = .heist(snowman: id, phase: .gloat(until: f.time + 1.6))
            }
        case .gloat(let until):
            speed = 0
            if let man = input.world.snowmen.first(where: { $0.id == id }) { facing = man.ground.x < position.x ? -1 : 1 }
            guard time >= until else { return }
            guard input.world.snowmen.contains(where: { $0.id == id && $0.hasScarf }) else {
                activity = .gesture(.lookAround, start: time, until: time + 1.4)
                return
            }
            // Up on his hind legs and a snap at the scarf.
            activity = .crouch(until: time + 0.25, leap: Leap(from: position, surface: sid, offset: position.x - s.minX,
                                                              start: 0, duration: 0.42, height: 0.5 * size, kind: .pounce))
            plan = [.snatch(id)]
        case .flee(let x):
            pace = .trot
            guard puppetUp else { speed = 0; return }
            walk(toward: x, input: input, dt: dt, top: size * 2.4) { f in
                f.activity = .gesture(.wag, start: f.time, until: f.time + 1.2)
                f.plan = [.sit(Double.random(in: 6...12, using: &f.rng))]
            }
        }
    }

    /// Starts a snowball at his nose and pushes it through the drift towards the side with more room.
    private mutating func startPush(_ input: Input, surface s: CompanionSurface, room: ClosedRange<Double>) {
        let ahead = facing > 0 ? room.upperBound - position.x : position.x - room.lowerBound
        let behind = facing > 0 ? position.x - room.lowerBound : room.upperBound - position.x
        if behind > ahead { facing = -facing }
        let reach = min(max(ahead, behind) - size * 0.8, size * Double.random(in: 3...5.5, using: &rng))
        guard reach > size else {
            activity = .stand(until: time + 1)
            return
        }
        let nose = position.x + facing * size * 0.62
        let snow = input.world.cover?(s.id, nose).snow ?? 0
        events.append(.makeBall(at: SIMD2(nose + facing * 8, s.y + snow * 0.6 + 8), radius: 8))
        pushUntilRadius = Double.random(in: 18...28, using: &rng)
        activity = .push(ball: nil, toX: position.x + facing * reach, start: time)
    }

    private mutating func actPush(_ input: Input, ball: Int?, toX: Double, start: Double, dt: Double) {
        var id = ball
        let nose = position.x + facing * size * 0.62
        if id == nil {
            // The ball the app made at his nose.
            id = input.world.balls.filter { $0.surface == surfaceID && abs($0.position.x - nose) < size * 0.5 }
                .min { abs($0.position.x - nose) < abs($1.position.x - nose) }?.id
            if let found = id { activity = .push(ball: found, toX: toX, start: start) }
        }
        let current = id.flatMap { found in input.world.balls.first { $0.id == found } }
        if id != nil && current == nil || time - start > 14 || (current?.radius ?? 0) >= pushUntilRadius {
            finishPush(current)
            return
        }
        if id == nil && time - start > 1 {
            // No ball came (too many on the desktop already): he gives up.
            finishPush(nil)
            return
        }
        walk(toward: toX, input: input, dt: dt, top: size * 0.32) { $0.finishPush(current) }
        if case .push = activity, let b = current {
            events.append(.shove(b.id, toX: position.x + facing * (size * 0.62 + b.radius), speed: facing * speed))
        }
    }

    private mutating func finishPush(_ ball: Ball?) {
        speed = 0
        activity = .gesture(.wag, start: time, until: time + 1.2)
        // A ball still small enough becomes a toy.
        if let b = ball, b.radius <= 30, Double.random(in: 0..<1, using: &rng) < 0.6 {
            plan = [.play(b.id, .stalk(until: 0))]
        } else {
            plan = [.sit(Double.random(in: 3...6, using: &rng))]
        }
    }

    private mutating func startPlay(_ id: Int) {
        playUntil = time + Double.random(in: 20...40, using: &rng)
        activity = .play(ball: id, mode: .stalk(until: time + Double.random(in: 0.7...1.6, using: &rng)), since: time)
    }

    private mutating func endPlay() {
        speed = 0
        activity = .gesture(.lookAround, start: time, until: time + 1.6)
        plan = [.sit(Double.random(in: 4...8, using: &rng))]
    }

    /// A cat with a ball: crouched and watching (rump wiggling, tail lashing), a pounce, a quick bat
    /// with one paw that sends it rolling, a dash after it, and either another bat, a paw to stop it,
    /// or back to watching. The ball rolls on its own (the snowballs' own friction, gravity and drift).
    private mutating func actPlay(_ input: Input, ball id: Int, mode: PlayMode, since: Double, dt: Double, puppetUp: Bool) {
        if case .onBack(let start, let until) = mode {
            actOnBack(input, ball: input.world.balls.first { $0.id == id }, start: start, until: until, since: since, dt: dt)
            return
        }
        guard let (s, room) = ground(input), let ball = input.world.balls.first(where: { $0.id == id }),
              time < playUntil, ball.radius <= 34 else {
            endPlay()
            return
        }
        // Up in the air (a hop, or knocked off an edge): he watches where it comes down.
        guard let on = ball.surface else {
            speed = 0
            pointerLook = -0.3
            return
        }
        guard on == s.id, ball.position.x > room.lowerBound - size * 2, ball.position.x < room.upperBound + size * 2 else {
            endPlay()
            return
        }
        let dx = ball.position.x - position.x
        let ahead = dx * facing
        let reach = ball.radius + size * 0.62
        // Eyes on the ball.
        let dy = ball.position.y - (position.y + size * 0.6)
        pointerLook = min(max(atan2(-dy, max(abs(dx), size * 0.3)) * 0.8, -0.4), 0.5)

        switch mode {
        case .stalk(let until):
            speed = 0
            if ahead < 0 { facing = -facing }
            guard time >= until, puppetUp else { return }
            // Pounce: land just behind it, front paws on it.
            let x = min(max(ball.position.x - facing * (ball.radius + size * 0.42), room.lowerBound), room.upperBound)
            if abs(x - position.x) < size * 0.3 {
                activity = .play(ball: id, mode: .swipe(start: time, hit: false), since: since)
            } else {
                activity = .crouch(until: time + 0.14, leap: Leap(from: position, surface: s.id, offset: x - s.minX, start: 0,
                                                                  duration: 0.46, height: size * 0.5, kind: .pounce))
                plan = [.play(id, .swipe(start: 0, hit: false))]
            }
        case .swipe(let start, let hit):
            speed = 0
            let u = (time - start) / 0.34
            if !hit && u >= 0.45 {
                if ahead > -ball.radius && abs(dx) < reach + size * 0.1 {
                    // How hard: a light tap or a proper swat, never so hard it leaves his edge.
                    let open = facing > 0 ? room.upperBound + size * 0.4 - ball.position.x : ball.position.x - room.lowerBound + size * 0.4
                    let strongest = max(0, open) * SnowballSystemFriction * 0.85
                    let behind = facing > 0 ? ball.position.x - room.lowerBound : room.upperBound + size * 0.4 - ball.position.x
                    if Double.random(in: 0..<1, using: &rng) < 0.15, behind > size * 2.5 {
                        // A scoop: back under himself, and he whirls round after it.
                        events.append(.bat(id, velocity: SIMD2(-facing * Double.random(in: 150...250, using: &rng), 0)))
                    } else {
                        let v = min(Double.random(in: 180...460, using: &rng), strongest)
                        let hop = Double.random(in: 0..<1, using: &rng) < 0.25 ? Double.random(in: 110...210, using: &rng) : 0
                        events.append(.bat(id, velocity: SIMD2(facing * v, hop)))
                    }
                }
                activity = .play(ball: id, mode: .swipe(start: start, hit: true), since: since)
            }
            if u >= 1 { activity = .play(ball: id, mode: .chase, since: since) }
        case .chase:
            let rolling = abs(ball.velocity.x)
            // Which way to send it next: on, away from him, unless that is into the end of his edge,
            // when he goes round it and sends it back.
            var send: Double = dx >= 0 ? 1 : -1
            let open = send > 0 ? room.upperBound + size * 0.4 - ball.position.x : ball.position.x - room.lowerBound + size * 0.4
            if open < size * 1.6 { send = -send }
            let onSide = (ball.position.x - position.x) * send > 0
            if abs(dx) < reach && rolling < 150 && puppetUp && onSide {
                speed = 0
                if flopsOnto(ball, dx: dx, since: since, chance: 0.3) { return }
                facing = send
                let r = Double.random(in: 0..<1, using: &rng)
                if r < 0.55 {
                    activity = .play(ball: id, mode: .swipe(start: time, hit: false), since: since)
                } else if r < 0.8 {
                    // A paw on it: it stops.
                    events.append(.bat(id, velocity: .zero))
                    activity = .play(ball: id, mode: .trap(until: time + Double.random(in: 0.8...1.6, using: &rng)), since: since)
                } else {
                    activity = .play(ball: id, mode: .stalk(until: time + Double.random(in: 0.6...1.4, using: &rng)), since: since)
                }
                return
            }
            guard puppetUp else { speed = 0; return }
            // Run to just behind it (on the side to send it from), where it will be in a moment.
            let lead = ball.velocity.x * 0.35
            let x = min(max(ball.position.x + lead - send * (ball.radius + size * 0.5), room.lowerBound), room.upperBound)
            if abs(x - position.x) < 3 {
                speed = 0
                facing = send
            } else {
                walk(toward: x, input: input, dt: dt, top: size * (rolling > 90 ? 1.7 : 1.15)) { _ in }
            }
        case .onBack:
            break   // Handled above.
        case .trap(let until):
            speed = 0
            if time >= until {
                // A paw on it, then over he goes and grabs it.
                if flopsOnto(ball, dx: dx, since: since, chance: 0.4) { return }
                activity = .play(ball: id, mode: .stalk(until: time + Double.random(in: 0.5...1.2, using: &rng)), since: since)
            }
        }
    }

    /// Sometimes, close to a small ball, he flops onto his back beside it and grabs it. True if he did.
    private mutating func flopsOnto(_ ball: Ball, dx: Double, since: Double, chance: Double) -> Bool {
        guard ball.radius <= 26, time - lastOnBack > 12, Double.random(in: 0..<1, using: &rng) < chance else { return false }
        facing = dx >= 0 ? 1 : -1
        lastOnBack = time
        activity = .play(ball: ball.id, mode: .onBack(start: time, until: time + Double.random(in: 3.2...5, using: &rng)), since: since)
        return true
    }

    /// Where a hugged ball's middle is, on his chest, as his hind legs kick it up and down.
    func hugPoint(radius: Double, u: Double) -> SIMD2<Double> {
        let scale = size / Double(FoxRig.standingHeight)
        let chest = FoxRig.backChest
        let bob = u > Self.onBackOver ? radius * 0.16 * max(0, sin(u * 2 * .pi * 3)) : 0
        return SIMD2(position.x + facing * Double(chest.x) * scale, position.y - Double(chest.y) * scale + radius * 0.8 + bob)
    }

    /// Belly up with a snowball: on the way over he takes hold of it and pulls it onto his chest, then
    /// hugs it and kicks it with his hind legs; at the end a big kick sends it flying over his head (or
    /// he lets it roll off down his tummy), and he gets up and goes after it.
    private mutating func actOnBack(_ input: Input, ball: Ball?, start: Double, until: Double, since: Double, dt: Double) {
        guard case .play(let id, _, _) = activity else { return }
        speed = 0
        pointerLook = 0
        let u = time - start
        if time < until {
            guard let ball else {
                activity = .play(ball: id, mode: .onBack(start: start, until: time), since: since)
                return
            }
            guard u >= Self.onBackScoop else { return }
            let target = hugPoint(radius: ball.radius, u: u)
            let d = ball.position - target
            // Taken from him (picked up with the pointer, say): he lets go and gets up.
            if u > Self.onBackOver + 0.3, (d.x * d.x + d.y * d.y).squareRoot() > size * 0.5 {
                activity = .play(ball: id, mode: .onBack(start: start, until: time), since: since)
                return
            }
            events.append(.cradle(id, at: ball.position - d * min(1, dt * 12)))
            return
        }
        let w = time - until
        if w - dt < 0, let ball {
            let d = ball.position - hugPoint(radius: ball.radius, u: u)
            if (d.x * d.x + d.y * d.y).squareRoot() < size * 0.5 {
                if Double.random(in: 0..<1, using: &rng) < 0.65 {
                    // The big kick: up and away over his head.
                    events.append(.bat(id, velocity: SIMD2(facing * Double.random(in: 140...300, using: &rng),
                                                           Double.random(in: 320...480, using: &rng))))
                } else {
                    // Lets it go: it rolls off down his tummy.
                    events.append(.bat(id, velocity: SIMD2(-facing * Double.random(in: 90...160, using: &rng), 60)))
                }
            }
        }
        guard w >= Self.onBackUp.last!.0 else { return }
        guard ball != nil, time < playUntil else {
            endPlay()
            return
        }
        activity = .play(ball: id, mode: .stalk(until: time + 0.3), since: since)
    }

    private mutating func walk(toward target: Double, input: Input, dt: Double, top: Double,
                               arrived: (inout Companion) -> Void) {
        guard let id = surfaceID, let s = input.surfaces.first(where: { $0.id == id }) else { return }
        let d = target - position.x
        if abs(d) < 2 {
            speed = 0
            arrived(&self)
            return
        }
        facing = d < 0 ? -1 : 1
        let wanted = min(top, (2 * size * 1.6 * abs(d)).squareRoot())
        speed += (wanted - speed) * (1 - exp(-(wanted > speed ? 3 : 6) * dt))
        var x = position.x + facing * speed * dt
        if let span = s.span(containing: position.x) {
            x = min(max(x, span.lowerBound + margin), span.upperBound - margin)
            if x == position.x {
                speed = 0
                arrived(&self)
                return
            }
        }
        position.x = x
        offset = x - s.minX
    }

    /// Chooses what to do next.
    private mutating func next(_ input: Input) {
        pace = .walk
        watching = nil
        guard let id = surfaceID, let s = input.surfaces.first(where: { $0.id == id }),
              let span = s.span(containing: position.x) else {
            activity = .stand(until: time + 1)
            return
        }
        let room = (span.lowerBound + margin)...(span.upperBound - margin)
        if !plan.isEmpty {
            begin(plan.removeFirst(), input: input, surface: s, room: room)
            return
        }
        let world = input.world
        // He has carried it far enough: he puts it down.
        if carrying != nil {
            activity = .gesture(.putDown, start: time, until: time + 0.5)
            plan = [.sit(Double.random(in: 4...8, using: &rng))]
            return
        }
        // With a snowman's scarf: proud of it for a minute or two, then he leaves it and it goes back.
        if let id = scarf {
            if time >= scarfUntil || !world.snowmen.contains(where: { $0.id == id }) || busyFor > Self.napAfterBusy {
                activity = .gesture(.putDown, start: time, until: time + 0.5)
                plan = [.sit(Double.random(in: 3...6, using: &rng))]
                return
            }
            pick([
                (0.55, { $0.activity = .sit(until: $0.time + Double.random(in: 5...10, using: &$0.rng)) }),
                (0.25, { $0.wander(room, pace: .walk) }),
                (0.2, { $0.gesture(.lookAround, 1.8) }),
            ])
            return
        }
        // Busy for a while: a nap (not on the front window; he leaves that first).
        let lazy = (world.season == .summer && (12...16).contains(world.hour)) || world.raining
        if busyFor > Self.napAfterBusy * (lazy ? 0.6 : 1), id != input.frontWindow {
            napLength = nil
            beginNap(input, surface: s)
            return
        }
        let calm = busy ? 0.35 : 1.0
        let slow = 1 / max(0.3, liveliness * calm)
        let moods = seasonal(input, surface: s, room: room)
        if busy {
            // While you type: mostly sitting; now and then a look round, a yawn, a short walk, or one of
            // the season's things, less often than when you are not typing.
            pick([
                (0.6, { $0.activity = .sit(until: $0.time + Double.random(in: 25...50, using: &$0.rng) * slow / 2) }),
                (0.1, { $0.gesture(.lookAround, 2.2) }),
                (0.08, { $0.gesture(.yawn, 1.4) }),
                (room.upperBound - room.lowerBound > size ? 0.12 : 0, {
                    let x = min(max($0.position.x + Double.random(in: -1.5...1.5, using: &$0.rng) * $0.size, room.lowerBound), room.upperBound)
                    $0.activity = .walk(toX: x, pace: .walk)
                }),
            ] + moods.map { ($0.0 * 0.5, $0.1) })
            return
        }

        var options: [(Double, (inout Companion) -> Void)] = [
            (0.16, { $0.leapSomewhere(input, from: s) }),
            (0.22, { $0.wander(room, pace: .walk) }),
            (0.07, { $0.wander(room, pace: .trot) }),
            (0.1, { $0.wander(room, pace: .amble) }),
            (0.18, { $0.activity = .sit(until: $0.time + Double.random(in: 5...12, using: &$0.rng) * slow) }),
            (0.06, { $0.activity = .stand(until: $0.time + Double.random(in: 2...4, using: &$0.rng) * slow) }),
            (0.06, { $0.gesture(.lookAround, 2.2) }),
            (0.04, { $0.gesture(.stretch, 1.8) }),
            (0.03, { $0.gesture(.yawn, 1.4) }),
            (0.02, { $0.gesture(.shake, 0.9) }),
        ]
        // Now and then a nap of his own, longer on a summer afternoon or in the rain.
        if id != input.frontWindow {
            options.append((lazy ? 0.045 : 0.02, {
                $0.napLength = Double.random(in: 30...120, using: &$0.rng) * (lazy ? 1.3 : 1)
                $0.beginNap(input, surface: s)
            }))
        }
        pick(options + moods)
    }

    /// What the season, the weather and what lies about give him to do here, with how likely each is.
    private func seasonal(_ input: Input, surface s: CompanionSurface,
                          room: ClosedRange<Double>) -> [(Double, (inout Companion) -> Void)] {
        let world = input.world
        let id = s.id
        var options: [(Double, (inout Companion) -> Void)] = []
        let nearby = world.things.filter { abs($0.position.x - position.x) < size * 6 && $0.position.y > position.y }
        let chaseable = nearby.filter { $0.kind != .firefly }
        if let thing = chaseable.min(by: { abs($0.position.x - position.x) < abs($1.position.x - position.x) }) {
            options.append((0.3, { $0.leapsInChase = 0; $0.activity = .chase(thing: thing.id, until: $0.time + 10) }))
        }
        if let fly = nearby.first(where: { $0.kind == .firefly }) {
            options.append((0.25, { $0.watching = fly.id; $0.activity = .sit(until: $0.time + Double.random(in: 8...14, using: &$0.rng)) }))
        }
        if !s.isWindow, let cover = world.cover {
            let ahead = min(max(position.x + facing * size * 1.1, room.lowerBound), room.upperBound)
            let c = cover(id, ahead)
            if c.snow >= 8 { options.append((0.18, { $0.plan = [.dive(.snow)]; $0.gesture(.listen, Double.random(in: 1.2...2.2, using: &$0.rng)) })) }
            if c.leaves >= 3 { options.append((0.16, { $0.plan = [.dive(.leaves)]; $0.gesture(.listen, Double.random(in: 1...1.8, using: &$0.rng)) })) }
            let here = cover(id, position.x)
            if here.leaves >= 1, carrying == nil, world.season == .autumn || world.season == .spring {
                options.append((0.08, {
                    $0.gesture(.sniff, 1.2)
                    $0.plan = [.gesture(.pickUp, 0.5), .leapUp(preferDock: false), .walk(toX: Double.random(in: room, using: &$0.rng), .walk)]
                }))
            }
        }
        if world.snowing { options.append((0.07, { $0.gesture(.snap, 1.8) })) }
        if world.raining { options.append((0.05, { $0.startShake(.water) })) }
        if world.season == .spring || world.season == .autumn { options.append((0.06, { $0.wander(room, pace: .amble) })) }
        // Snow to play in: rolling over in it, or starting a snowball and pushing it along.
        if let cover = world.cover {
            if cover(id, position.x).snow >= 3 { options.append((0.07, { $0.startRoll(room) })) }
            if !s.isWindow, world.balls.count < 8, room.upperBound - room.lowerBound > size * 3,
               cover(id, min(max(position.x + facing * size, room.lowerBound), room.upperBound)).snow >= 5 {
                options.append((0.08, { $0.plan = [.push]; $0.gesture(.sniff, 0.8) }))
            }
        }
        // A snowball lying on his edge: a toy.
        if let ball = world.balls.filter({ $0.surface == id && $0.radius <= 30 && abs($0.position.x - position.x) < size * 8
                                           && $0.position.x > room.lowerBound - size && $0.position.x < room.upperBound + size })
            .min(by: { abs($0.position.x - position.x) < abs($1.position.x - position.x) }) {
            options.append((0.4, { $0.startPlay(ball.id) }))
        }
        return options
    }

    private mutating func pick(_ options: [(Double, (inout Companion) -> Void)]) {
        let total = options.reduce(0) { $0 + $1.0 }
        var r = Double.random(in: 0..<max(total, 0.0001), using: &rng)
        for (weight, action) in options where weight > 0 {
            if r < weight { action(&self); return }
            r -= weight
        }
        activity = .stand(until: time + 2)
    }

    private mutating func gesture(_ g: Gesture, _ duration: Double) {
        activity = .gesture(g, start: time, until: time + duration)
    }

    private mutating func wander(_ room: ClosedRange<Double>, pace: Pace) {
        guard room.upperBound - room.lowerBound > size else {
            activity = .sit(until: time + Double.random(in: 4...8, using: &rng))
            return
        }
        let reach = pace == .trot ? 5.0 : (pace == .amble ? 1.6 : 3.0)
        var x = position.x + Double.random(in: -reach...reach, using: &rng) * size
        if abs(x - position.x) < size * 0.8 { x = position.x + (x < position.x ? -1 : 1) * size }
        x = min(max(x, room.lowerBound), room.upperBound)
        // Ambling, his nose is down: a sniff first.
        if pace == .amble { plan.insert(.walk(toX: x, .amble), at: 0); gesture(.sniff, 1.0); return }
        activity = .walk(toX: x, pace: pace)
    }

    private mutating func leapSomewhere(_ input: Input, from s: CompanionSurface, preferDock: Bool = false) {
        let options = leapTargets(input, from: s)
        let dock = options.first { leap in input.surfaces.first { $0.id == leap.surface }.map { !$0.isWindow && $0.y > s.y } ?? false }
        guard let leap = preferDock ? (dock ?? options.randomElement(using: &rng)) : options.randomElement(using: &rng) else {
            activity = .stand(until: time + 1.5)
            return
        }
        facing = leap.offset + (input.surfaces.first { $0.id == leap.surface }?.minX ?? 0) < position.x ? -1 : 1
        activity = .crouch(until: time + 0.34, leap: leap)
    }

    /// A nap: by the campfire in winter, sometimes up on the Dock, always after turning round twice.
    private mutating func beginNap(_ input: Input, surface s: CompanionSurface) {
        if let fire = input.world.campfire, !s.isWindow, abs(fire.y - s.y) < 4,
           let span = s.span(containing: position.x), span.contains(fire.x) {
            let side: Double = position.x < fire.x ? -1 : 1
            let spot = min(max(fire.x + side * size * 1.25, span.lowerBound + margin), span.upperBound - margin)
            if abs(spot - position.x) > size * 0.3 {
                activity = .walk(toX: spot, pace: .walk)
                plan = [.gesture(.circle, 1.9), .sleep]
                return
            }
            facing = -side
        } else if !s.isWindow, Double.random(in: 0..<1, using: &rng) < 0.4, !leapTargets(input, from: s).isEmpty {
            plan = [.gesture(.circle, 1.9), .sleep]
            leapSomewhere(input, from: s, preferDock: true)
            return
        }
        gesture(.circle, 1.9)
        plan = [.sleep]
    }

    private mutating func begin(_ step: Step, input: Input, surface s: CompanionSurface, room: ClosedRange<Double>) {
        switch step {
        case .gesture(let g, let d):
            gesture(g, d)
        case .sit(let d):
            activity = .sit(until: time + d)
        case .sleep:
            activity = .sleep(since: time)
            napEnds = napLength.map { time + $0 }
            napLength = nil
            if let fire = input.world.campfire, abs(fire.x - position.x) < size * 2 { facing = fire.x < position.x ? -1 : 1 }
        case .walk(let x, let p):
            activity = .walk(toX: min(max(x, room.lowerBound), room.upperBound), pace: p)
        case .heist(let id):
            activity = .heist(snowman: id, phase: .sneak)
        case .snatch(let id):
            guard input.world.snowmen.contains(where: { $0.id == id && $0.hasScarf }) else {
                activity = .stand(until: time + 0.5)
                return
            }
            scarf = id
            scarfUntil = time + Double.random(in: 60...120, using: &rng)
            events.append(.tookScarf(snowman: id))
            // Off with it, back the way he came (the longer way if that end is close).
            let away = -facing
            let ahead = away > 0 ? room.upperBound - position.x : position.x - room.lowerBound
            let back = away > 0 ? position.x - room.lowerBound : room.upperBound - position.x
            let dir = ahead >= min(back, size * 4) ? away : -away
            let reach = min(dir > 0 ? room.upperBound - position.x : position.x - room.lowerBound,
                            size * Double.random(in: 6...10, using: &rng))
            activity = .heist(snowman: id, phase: .flee(toX: position.x + dir * reach))
        case .greet:
            let x = input.pointer.map { min(max($0.x - facing * size * 0.2, room.lowerBound), room.upperBound) } ?? position.x
            activity = abs(x - position.x) > size * 0.4 ? .walk(toX: x, pace: .trot) : .stand(until: time + 0.2)
        case .leapUp(let preferDock):
            let ups = leapTargets(input, from: s).filter { leap in (input.surfaces.first { $0.id == leap.surface }?.y ?? 0) > s.y }
            if let leap = ups.randomElement(using: &rng) {
                facing = leap.offset + (input.surfaces.first { $0.id == leap.surface }?.minX ?? 0) < position.x ? -1 : 1
                activity = .crouch(until: time + 0.34, leap: leap)
            } else if preferDock {
                activity = .stand(until: time + 0.5)
            } else {
                wander(room, pace: .walk)
            }
        case .dive(let cover):
            let x = min(max(position.x + facing * size * 1.1, room.lowerBound), room.upperBound)
            guard abs(x - position.x) > size * 0.4 else {
                activity = .stand(until: time + 1)
                return
            }
            activity = .crouch(until: time + 0.3, leap: Leap(from: position, surface: s.id, offset: x - s.minX, start: 0,
                                                             duration: 0.72, height: size * 1.25, kind: .dive(cover)))
        case .roll:
            startRoll(room)
        case .push:
            startPush(input, surface: s, room: room)
        case .play(let id, let mode):
            if playUntil < time { playUntil = time + Double.random(in: 20...40, using: &rng) }
            switch mode {
            case .stalk: activity = .play(ball: id, mode: .stalk(until: time + Double.random(in: 0.6...1.4, using: &rng)), since: time)
            case .swipe: activity = .play(ball: id, mode: .swipe(start: time, hit: false), since: time)
            default: activity = .play(ball: id, mode: mode, since: time)
            }
        }
    }

    /// Other edges within a leap: up onto a window top, or down to one below.
    func leapTargets(_ input: Input, from current: CompanionSurface, avoidFront: Bool = true) -> [Leap] {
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
        return options
    }

    func leapTarget(_ input: Input, from current: CompanionSurface, avoidFront: Bool = true) -> Leap? {
        var rng = self.rng
        return leapTargets(input, from: current, avoidFront: avoidFront).randomElement(using: &rng)
    }

    /// He never stays on the front window, so he never sits over what you are working on.
    private mutating func keepOffFrontWindow(_ input: Input, dt: Double) {
        if let kept = setDownOn, surfaceID != nil, surfaceID != kept { setDownOn = nil }
        guard let id = surfaceID, id == input.frontWindow, id != setDownOn else { frontFor = 0; return }
        switch activity {
        case .leap, .fall, .crouch, .land, .held, .buried: return
        default: break
        }
        frontFor += dt
        guard frontFor > 1.5, let s = input.surfaces.first(where: { $0.id == id }) else { return }
        frontFor = 0
        plan.removeAll()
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
        switch activity {
        case .chase, .play, .push, .roll: return
        default: break
        }
        // Watching a firefly when the pointer is not near.
        if let id = watching, let fly = input.world.things.first(where: { $0.id == id }) {
            let d = fly.position - (position + SIMD2(0, size * 0.8))
            if d.x * facing < -size, speed < 2 { facing = -facing }
            let wanted = min(max(atan2(-d.y, max(abs(d.x), size)) * 0.6, -0.3), 0.2)
            pointerLook += (wanted - pointerLook) * min(1, 3 * dt)
            if let p = input.pointer, length(p - position) > size * 3 { return }
        }
        guard let p = input.pointer, !isAsleep, !isAirborne, !isHeld else {
            pointerLook += (0 - pointerLook) * min(1, 4 * dt)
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
            } else if speed < 2, !contains(p) {
                behindFor += dt
                if behindFor > 0.7 { facing = -facing; behindFor = 0 }
            }
            // A quick flick just in front of him, near his level: he pounces at it.
            let flick = (input.pointerVelocity.x * input.pointerVelocity.x + input.pointerVelocity.y * input.pointerVelocity.y).squareRoot()
            let ahead = (p.x - position.x) * facing
            if flick > 1500, ahead > 0.9 * size, ahead < 3.6 * size, abs(p.y - position.y) < 1.3 * size,
               let id = surfaceID, let s = input.surfaces.first(where: { $0.id == id }), let span = s.span(containing: position.x) {
                switch activity {
                case .stand, .sit, .walk, .gesture(.lookAround, _, _), .gesture(.sniff, _, _):
                    let x = min(max(p.x, span.lowerBound + margin), span.upperBound - margin)
                    if abs(x - position.x) > 0.5 * size {
                        plan.removeAll()
                        activity = .crouch(until: time + 0.34, leap: Leap(from: position, surface: id, offset: x - s.minX, start: 0,
                                                                          duration: 0.58, height: 0.6 * size, kind: .pounce))
                    }
                default: break
                }
            }
        } else {
            behindFor = 0
        }
        if case .sit = activity { wanted = min(max(wanted, -0.14), 0.12) }
        pointerLook += (wanted - pointerLook) * min(1, 6 * dt)
    }
}

private func length(_ v: SIMD2<Double>) -> Double { (v.x * v.x + v.y * v.y).squareRoot() }

/// The snowballs' rolling resistance (SnowballSystem.friction), per second: a ball batted at v rolls
/// about v / friction points.
let SnowballSystemFriction = SnowballSystem.friction
