import Foundation

/// The yeti's visit. He doesn't like snowmen or Christmas trees: he walks up to each snowman and throws
/// snowballs at it, the first one wide and the second one home, which breaks it; then he takes his axe
/// to the tree, which comes down on the third swing. Then he picks up the ornaments and presents lying
/// about (`loot`) and runs off the screen with them; with nothing to take he vanishes in a puff of snow.
/// Positions are global x along whatever he walks on; the app keeps him on his surface and draws him.
public struct YetiRaid: Sendable, Equatable {
    public enum Event: Sendable, Equatable {
        /// A snowball thrown at a snowman (its bottom ball's id); `hits` false for the one that misses.
        case throwAt(snowman: Int, hits: Bool)
        /// A swing of the axe into the tree; `fells` on the last one.
        case chop(strike: Int, fells: Bool)
        /// He picked this up (one of `loot`'s ids): it goes in his arms.
        case pickUp(Int)
        /// He is gone: the app shows the puff.
        case vanish
        /// He ran off the screen with what he picked up.
        case escaped
    }

    public enum Phase: Sendable, Equatable {
        case walking
        case throwing(snowman: Int)
        case chopping
        case lingering(until: Double)
        /// After the tree: going from one thing to the next, stooping for each, then running off.
        case looting
        case pickingUp(until: Double)
        /// A last smug look back before he runs off with the sack.
        case gloating(until: Double)
        case running
        case gone
    }

    public static let walkSpeed = 95.0
    public static let runSpeed = 230.0
    /// How near he gets to a thing to pick it up, and how long he stoops for it.
    public static let pickReach = 14.0
    public static let pickSeconds = 0.7
    public static let gloatSeconds = 0.6
    /// After the ball that breaks a snowman, he stands and watches (and laughs) this long.
    public static let watchSeconds = 1.6
    /// He throws from about this far off, and swings at the tree from beside it.
    public static let throwRange = 240.0
    public static let chopReach = 58.0
    public static let throwEvery = 1.2
    public static let chopEvery = 0.75
    public static let strikesToFell = 3
    /// After the tree comes down he stays this long (1 to 2 seconds), then vanishes.
    public static let linger = 1.5

    public private(set) var x: Double
    public private(set) var facing: Double = 1
    public private(set) var phase = Phase.walking
    public private(set) var strikes = 0
    /// Snowmen he has thrown at once already (and missed).
    private var missed: Set<Int> = []
    private var nextAction = 0.0
    private var restUntil = 0.0
    /// How many things he has picked up.
    public private(set) var carried = 0
    /// How fast he walks and runs against the usual (the speed slider).
    public var speed = 1.0
    private let minX: Double
    private let maxX: Double

    /// `screenMinX` and `screenMaxX` are the edges of the screen he runs off.
    public init(x: Double, screenMinX: Double = -.infinity, screenMaxX: Double = .infinity) {
        self.x = x
        minX = screenMinX
        maxX = screenMaxX
    }

    public var isGone: Bool { phase == .gone }

    /// `snowmen` are the ones still standing (bottom ball id and x); `treeX` is where the tree stands,
    /// nil once it is down or if there is none. `loot` is what he may take once the tree is down (an id
    /// and x each, on his floor).
    public mutating func step(dt: Double, now: Double, snowmen: [(id: Int, x: Double)], treeX: Double?,
                              loot: [(id: Int, x: Double)] = []) -> [Event] {
        switch phase {
        case .gone:
            return []
        case .looting:
            guard now >= nextAction else { return [] }
            guard let next = loot.min(by: { abs($0.x - x) < abs($1.x - x) }) else {
                guard carried > 0 else {
                    // Nothing to take: he has already stood a moment, so vanishes sooner.
                    phase = .lingering(until: now + YetiRaid.linger - 0.7)
                    return []
                }
                // Off the nearer side of the screen.
                facing = x - minX < maxX - x ? -1 : 1
                phase = .gloating(until: now + YetiRaid.gloatSeconds)
                return []
            }
            if abs(next.x - x) <= YetiRaid.pickReach || walk(to: next.x, dt: dt) {
                carried += 1
                phase = .pickingUp(until: now + YetiRaid.pickSeconds)
                return [.pickUp(next.id)]
            }
            return []
        case .pickingUp(let until):
            if now >= until { phase = .looting }
            return []
        case .gloating(let until):
            if now >= until { phase = .running }
            return []
        case .running:
            x += facing * YetiRaid.runSpeed * speed * dt
            if x < minX - 90 || x > maxX + 90 {
                phase = .gone
                return [.escaped]
            }
            return []
        case .lingering(let until):
            guard now >= until else { return [] }
            phase = .gone
            return [.vanish]
        case .chopping:
            guard treeX != nil, strikes < YetiRaid.strikesToFell else { return linger(now: now) }
            guard now >= nextAction else { return [] }
            strikes += 1
            nextAction = now + YetiRaid.chopEvery
            let fells = strikes == YetiRaid.strikesToFell
            if fells {
                // A moment to look pleased, then the spoils.
                phase = .looting
                nextAction = now + 0.7
            }
            return [.chop(strike: strikes, fells: fells)]
        case .throwing(let target):
            guard let man = snowmen.first(where: { $0.id == target }) else {
                phase = .walking
                return step(dt: dt, now: now, snowmen: snowmen, treeX: treeX)
            }
            facing = man.x >= x ? 1 : -1
            guard now >= nextAction else { return [] }
            nextAction = now + YetiRaid.throwEvery
            let hits = missed.contains(target)
            missed.insert(target)
            if hits {
                // He stays to watch it break, and laughs.
                phase = .walking
                restUntil = now + YetiRaid.watchSeconds
            }
            return [.throwAt(snowman: target, hits: hits)]
        case .walking:
            guard now >= restUntil else { return [] }
            if let man = snowmen.min(by: { abs($0.x - x) < abs($1.x - x) }) {
                // Up to throwing range of the nearest snowman, from the side he is on.
                let side: Double = x <= man.x ? -1 : 1
                if walk(to: man.x + side * YetiRaid.throwRange, dt: dt) || abs(man.x - x) <= YetiRaid.throwRange {
                    facing = man.x >= x ? 1 : -1
                    phase = .throwing(snowman: man.id)
                    nextAction = max(nextAction, now + 0.4)
                }
                return []
            }
            if let treeX {
                let side: Double = x <= treeX ? -1 : 1
                if walk(to: treeX + side * YetiRaid.chopReach, dt: dt) {
                    facing = treeX >= x ? 1 : -1
                    phase = .chopping
                    nextAction = now + 0.4
                }
                return []
            }
            return linger(now: now)
        }
    }

    private mutating func linger(now: Double) -> [Event] {
        phase = .lingering(until: now + YetiRaid.linger)
        return []
    }

    /// Walks towards `target`; true once there.
    private mutating func walk(to target: Double, dt: Double) -> Bool {
        let gap = target - x
        if abs(gap) < 2 { return true }
        facing = gap > 0 ? 1 : -1
        x += facing * min(abs(gap), YetiRaid.walkSpeed * speed * dt)
        return abs(target - x) < 2
    }
}

/// The tree thief's visit. He tiptoes up to the tree and makes off with it over his shoulder; as soon
/// as he has it, two snowmen pop up and pelt him with snowballs. Hit by both, he drops the tree (it
/// stands back up where it was) and runs off the screen.
public struct ThiefRaid: Sendable, Equatable {
    public enum Event: Sendable, Equatable {
        /// He has the tree: two snowmen should appear, one each side, and start throwing at him.
        case grabbed
        /// Hit enough: the tree goes back, and the snowmen can go.
        case droppedTree
        /// Off the screen.
        case gone
    }

    public enum Phase: Sendable, Equatable {
        case sneaking
        case grabbing(until: Double)
        case carrying
        case fleeing
        case gone
    }

    public static let sneakSpeed = 60.0
    public static let carrySpeed = 45.0
    public static let fleeSpeed = 260.0
    public static let reach = 30.0
    public static let grabSeconds = 0.8
    public static let hitsToDrop = 2

    public private(set) var x: Double
    public private(set) var facing: Double
    public private(set) var phase = Phase.sneaking
    public private(set) var hits = 0
    /// The screen's span he runs off, global x.
    private let minX: Double, maxX: Double

    public init(x: Double, screenMinX: Double, screenMaxX: Double) {
        self.x = x
        minX = screenMinX
        maxX = screenMaxX
        facing = 1
    }

    /// He has the tree (it moves with him).
    public var hasTree: Bool { phase == .carrying }
    /// How fast he goes against the usual (the speed slider).
    public var speed = 1.0
    /// Points a second he is moving now.
    public var currentSpeed: Double {
        switch phase {
        case .sneaking: return ThiefRaid.sneakSpeed * speed
        case .carrying: return ThiefRaid.carrySpeed * speed
        case .fleeing: return ThiefRaid.fleeSpeed * speed
        default: return 0
        }
    }

    /// A snowball got him.
    public mutating func hit() -> [Event] {
        switch phase {
        case .grabbing, .carrying: break
        default: return []
        }
        hits += 1
        guard hits >= ThiefRaid.hitsToDrop else { return [] }
        phase = .fleeing
        // Away from the tree, the way he came.
        facing = -facing
        return [.droppedTree]
    }

    public mutating func step(dt: Double, now: Double, treeX: Double) -> [Event] {
        switch phase {
        case .gone:
            return []
        case .sneaking:
            let target = treeX - facing * ThiefRaid.reach
            let gap = target - x
            facing = treeX >= x ? 1 : -1
            if abs(gap) <= ThiefRaid.sneakSpeed * speed * dt {
                x = target
                phase = .grabbing(until: now + ThiefRaid.grabSeconds)
            } else {
                x += (gap > 0 ? 1 : -1) * ThiefRaid.sneakSpeed * speed * dt
            }
            return []
        case .grabbing(let until):
            guard now >= until else { return [] }
            phase = .carrying
            facing = -facing
            return [.grabbed]
        case .carrying:
            x += facing * ThiefRaid.carrySpeed * speed * dt
            return []
        case .fleeing:
            x += facing * ThiefRaid.fleeSpeed * speed * dt
            if x < minX - 120 || x > maxX + 120 {
                phase = .gone
                return [.gone]
            }
            return []
        }
    }
}
