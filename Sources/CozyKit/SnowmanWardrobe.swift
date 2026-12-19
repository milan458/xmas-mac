import Foundation

/// Something a snowman can wear or hold, from the decorations toolbar's Snowmen page: hats, glasses,
/// scarves, a bow tie, a sprig of holly, and things for his right hand. Each goes in one slot, so a new
/// hat replaces the old one.
public enum Wear: String, CaseIterable, Codable, Sendable {
    case beanie, stripyHat, santaHat, topHat, earmuffs, crown
    case sunglasses, spectacles
    case scarfRed, scarfGreen, scarfBlue, scarfGold, scarfPurple, bowTie
    case holly
    case broom, cocoa, robin, candyCane, lantern, shovel

    public enum Slot: String, CaseIterable, Codable, Sendable {
        case head, face, neck, chest, hand
    }

    public var slot: Slot {
        switch self {
        case .beanie, .stripyHat, .santaHat, .topHat, .earmuffs, .crown: return .head
        case .sunglasses, .spectacles: return .face
        case .scarfRed, .scarfGreen, .scarfBlue, .scarfGold, .scarfPurple, .bowTie: return .neck
        case .holly: return .chest
        case .broom, .cocoa, .robin, .candyCane, .lantern, .shovel: return .hand
        }
    }

    /// The picture's name in the bundle.
    public var file: String {
        switch self {
        case .beanie: return "hat"
        case .stripyHat: return "wear_stripyhat"
        case .santaHat: return "wear_santahat"
        case .topHat: return "wear_tophat"
        case .earmuffs: return "wear_earmuffs"
        case .crown: return "wear_crown"
        case .sunglasses: return "wear_sunglasses"
        case .spectacles: return "wear_spectacles"
        case .scarfRed: return "scarf"
        case .scarfGreen: return "scarf_green"
        case .scarfBlue: return "scarf_blue"
        case .scarfGold: return "scarf_gold"
        case .scarfPurple: return "scarf_purple"
        case .bowTie: return "wear_bowtie"
        case .holly: return "wear_holly"
        case .broom: return "broom"
        case .cocoa: return "advent_cocoa"
        case .robin: return "advent_robin"
        case .candyCane: return "wear_candycane"
        case .lantern: return "wear_lantern"
        case .shovel: return "wear_shovel"
        }
    }

    public var title: String {
        switch self {
        case .beanie: return "Green bobble hat"
        case .stripyHat: return "Striped bobble hat"
        case .santaHat: return "Santa hat"
        case .topHat: return "Top hat"
        case .earmuffs: return "Earmuffs"
        case .crown: return "Crown"
        case .sunglasses: return "Sunglasses"
        case .spectacles: return "Spectacles"
        case .scarfRed: return "Red scarf"
        case .scarfGreen: return "Green scarf"
        case .scarfBlue: return "Blue scarf"
        case .scarfGold: return "Gold scarf"
        case .scarfPurple: return "Purple scarf"
        case .bowTie: return "Bow tie"
        case .holly: return "Holly"
        case .broom: return "Broom"
        case .cocoa: return "Cocoa"
        case .robin: return "Robin"
        case .candyCane: return "Candy cane"
        case .lantern: return "Lantern"
        case .shovel: return "Shovel"
        }
    }

    /// The scarf Settings > Toys picks for every snowman, as something to wear.
    public init?(scarf: SnowmanScarf) {
        switch scarf {
        case .red: self = .scarfRed
        case .green: self = .scarfGreen
        case .blue: self = .scarfBlue
        case .gold: self = .scarfGold
        case .purple: self = .scarfPurple
        case .none: return nil
        }
    }

    public init?(holding: SnowmanHolding) {
        switch holding {
        case .broom: self = .broom
        case .cocoa: self = .cocoa
        case .robin: self = .robin
        case .nothing: return nil
        }
    }

    public var isScarf: Bool { slot == .neck && self != .bowTie }

    /// How it sits on the snowman: on his head ball or his middle one, at `anchor` (in that ball's radii
    /// from its centre), `size` radii wide (or high, `byHeight`), its centre moved by `shift` of its own
    /// size, turned by `rotation` (radians, as the sprites take it).
    public struct Fit: Sendable, Equatable {
        public enum Ball: Sendable { case head, middle }
        public var ball: Ball
        public var anchor: SIMD2<Double>
        public var size: Double
        public var byHeight = false
        public var shift = SIMD2<Double>(0, 0)
        public var rotation = 0.0
    }

    /// The end of his right stick arm, on the middle ball (as `ToySprites` draws the arm).
    public static let hand = SIMD2<Double>(2.1, 1.0)

    public var fit: Fit {
        switch self {
        case .beanie: return Fit(ball: .head, anchor: SIMD2(0.06, 0.5), size: 1.55, shift: SIMD2(0, 0.5), rotation: -0.14)
        case .stripyHat: return Fit(ball: .head, anchor: SIMD2(0.06, 0.48), size: 1.6, shift: SIMD2(0, 0.5), rotation: -0.12)
        case .santaHat: return Fit(ball: .head, anchor: SIMD2(0.18, 0.5), size: 2.0, shift: SIMD2(0, 0.42), rotation: -0.1)
        case .topHat: return Fit(ball: .head, anchor: SIMD2(0.04, 0.62), size: 1.65, shift: SIMD2(0, 0.5), rotation: -0.12)
        case .earmuffs: return Fit(ball: .head, anchor: SIMD2(0, 1.12), size: 2.3, shift: SIMD2(0, -0.5))
        case .crown: return Fit(ball: .head, anchor: SIMD2(0.04, 0.78), size: 1.35, shift: SIMD2(0, 0.5), rotation: -0.1)
        case .sunglasses: return Fit(ball: .head, anchor: SIMD2(0, 0.24), size: 1.35)
        case .spectacles: return Fit(ball: .head, anchor: SIMD2(0, 0.24), size: 1.4)
        case .scarfRed, .scarfGreen, .scarfBlue, .scarfGold, .scarfPurple:
            return Fit(ball: .head, anchor: SIMD2(-0.05, -0.92), size: 2.3, shift: SIMD2(0, -0.12))
        case .bowTie: return Fit(ball: .head, anchor: SIMD2(0, -1.0), size: 0.95)
        case .holly: return Fit(ball: .middle, anchor: SIMD2(-0.45, 0.35), size: 0.7, rotation: 0.2)
        case .broom: return Fit(ball: .middle, anchor: Wear.hand + SIMD2(0.1, 0), size: 2.8, byHeight: true,
                                shift: SIMD2(0, -0.12), rotation: -0.22)
        case .cocoa: return Fit(ball: .middle, anchor: Wear.hand, size: 0.85, byHeight: true, shift: SIMD2(0, 0.35))
        case .robin: return Fit(ball: .middle, anchor: Wear.hand + SIMD2(-0.05, 0), size: 0.8, byHeight: true,
                                shift: SIMD2(0, 0.42))
        case .candyCane: return Fit(ball: .middle, anchor: Wear.hand, size: 2.4, byHeight: true, shift: SIMD2(-0.1, -0.28),
                                    rotation: -0.08)
        case .lantern: return Fit(ball: .middle, anchor: Wear.hand, size: 1.1, byHeight: true, shift: SIMD2(0, -0.45))
        case .shovel: return Fit(ball: .middle, anchor: Wear.hand, size: 2.3, byHeight: true, shift: SIMD2(-0.12, -0.25))
        }
    }

    /// Where it is drawn on a snowman whose head and middle balls are given (centre and radius), for a
    /// picture `aspect` wide per high. `appear` grows it in as the snowman is finished.
    public func frame(head: (centre: SIMD2<Double>, radius: Double), middle: (centre: SIMD2<Double>, radius: Double),
                      aspect: Double, appear: Double = 1) -> WearFrame {
        let fit = self.fit
        let ball = fit.ball == .head ? head : middle
        let r = ball.radius
        let size: SIMD2<Double> = fit.byHeight
            ? SIMD2(fit.size * r * aspect, fit.size * r) * appear
            : SIMD2(fit.size * r, fit.size * r / max(aspect, 0.01)) * appear
        let centre = ball.centre + fit.anchor * r + fit.shift * size
        return WearFrame(wear: self, centre: centre, size: size, rotation: fit.rotation)
    }
}

/// One piece as drawn: its middle (global, y up), size and turn.
public struct WearFrame: Sendable, Equatable {
    public var wear: Wear
    public var centre: SIMD2<Double>
    public var size: SIMD2<Double>
    public var rotation: Double

    public init(wear: Wear, centre: SIMD2<Double>, size: SIMD2<Double>, rotation: Double) {
        self.wear = wear
        self.centre = centre
        self.size = size
        self.rotation = rotation
    }

    /// True if `point` is on it (the middle 80% of its picture, turned with it).
    public func contains(_ point: SIMD2<Double>) -> Bool {
        let d = point - centre
        // Undo the turn (sprites turn anticlockwise for a positive rotation).
        let c = cos(rotation), s = sin(rotation)
        let local = SIMD2(d.x * c + d.y * s, -d.x * s + d.y * c)
        return abs(local.x) <= size.x * 0.4 && abs(local.y) <= size.y * 0.4
    }
}

/// What each snowman is wearing, by the id of his bottom ball. A snowman nobody has dressed by hand
/// wears what Settings > Toys picks for every snowman (`defaults`), and follows it when it changes;
/// once something is put on him or taken off, he keeps his own outfit.
public struct SnowmanWardrobe: Sendable, Equatable {
    public typealias Outfit = [Wear.Slot: Wear]
    public private(set) var outfits: [Int: Outfit] = [:]
    public var defaults: Outfit = [:]

    public init(defaults: Outfit = [:]) { self.defaults = defaults }

    /// The outfit Settings > Toys gives every snowman.
    public static func defaults(hat: Bool, scarf: SnowmanScarf, holding: SnowmanHolding) -> Outfit {
        var outfit: Outfit = [:]
        if hat { outfit[.head] = .beanie }
        if let scarf = Wear(scarf: scarf) { outfit[.neck] = scarf }
        if let held = Wear(holding: holding) { outfit[.hand] = held }
        return outfit
    }

    public func outfit(of snowman: Int) -> Outfit { outfits[snowman] ?? defaults }

    /// Puts it on him; returns what it replaced.
    @discardableResult
    public mutating func put(_ wear: Wear, on snowman: Int) -> Wear? {
        var outfit = self.outfit(of: snowman)
        let old = outfit[wear.slot]
        outfit[wear.slot] = wear
        outfits[snowman] = outfit
        return old == wear ? nil : old
    }

    /// Takes off whatever he wears in `slot`.
    @discardableResult
    public mutating func take(_ slot: Wear.Slot, from snowman: Int) -> Wear? {
        var outfit = self.outfit(of: snowman)
        let old = outfit.removeValue(forKey: slot)
        outfits[snowman] = outfit
        return old
    }

    /// Takes everything off these snowmen.
    public mutating func undress(_ snowmen: [Int]) {
        for id in snowmen { outfits[id] = [:] }
    }

    /// Back to what Settings picks, for every snowman.
    public mutating func reset() { outfits = [:] }

    /// Forgets snowmen that are no longer standing (broken up, or pulled apart).
    public mutating func keep(only snowmen: Set<Int>) {
        outfits = outfits.filter { snowmen.contains($0.key) }
    }
}
