import Foundation

/// Snowmen throwing snowballs at each other, by turns. Who throws first is chosen at random; after
/// that each throws in turn, a moment after the last throw. Every hit counts against the snowman it
/// hits, and the third breaks it (`hitsToBreak`): the fight is over and the one left standing wins.
/// Snowmen may stand on any edge: the ground, the Dock or a window top.
public struct SnowballFight: Sendable {
    public static let hitsToBreak = 3
    /// The first throw comes this long after the fight starts, and each answer this long after the
    /// throw before it (seconds).
    public static let firstThrow: ClosedRange<Double> = 0.6...1.4
    public static let answer: ClosedRange<Double> = 1.1...2.1

    /// Hits taken so far, by snowman (the id of its bottom ball).
    public private(set) var hits: [Int: Int] = [:]
    /// Whose turn it is, and when they throw.
    public private(set) var turn: Int?
    public private(set) var due: Double
    /// The snowman broken by the last hit, and the one left standing.
    public private(set) var broken: Int?
    public private(set) var winner: Int?
    /// Snowmen that have thrown, in order (for the turns, and for tests).
    public private(set) var thrown: [Int] = []

    public var isOver: Bool { broken != nil }

    public init(now: Double, rng: inout some RandomNumberGenerator) {
        due = now + Double.random(in: SnowballFight.firstThrow, using: &rng)
    }

    /// The snowman that thrown now, if it is someone's turn: the first is picked at random among
    /// `fighters`, then the turn goes round them. Nil while fewer than two are standing.
    public mutating func thrower(among fighters: [Int], now: Double, rng: inout some RandomNumberGenerator) -> Int? {
        guard !isOver, fighters.count >= 2 else { return nil }
        if turn == nil || !fighters.contains(turn!) {
            turn = thrown.last.flatMap { last in fighters.first { $0 != last } } ?? fighters.randomElement(using: &rng)
        }
        guard now >= due, let thrower = turn else { return nil }
        thrown.append(thrower)
        // The next one round answers.
        let order = fighters.sorted()
        let i = order.firstIndex(of: thrower) ?? 0
        turn = order[(i + 1) % order.count]
        due = now + Double.random(in: SnowballFight.answer, using: &rng)
        return thrower
    }

    /// A snowball hit this snowman. True if that was the hit that breaks it.
    public mutating func hit(_ id: Int, fighters: [Int]) -> Bool {
        guard !isOver else { return false }
        let n = (hits[id] ?? 0) + 1
        hits[id] = n
        guard n >= SnowballFight.hitsToBreak else { return false }
        broken = id
        let left = fighters.filter { $0 != id }
        winner = left.count == 1 ? left[0] : nil
        return true
    }
}
