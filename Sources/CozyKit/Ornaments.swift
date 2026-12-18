import Foundation

/// A Christmas ornament the user has put out: hanging on the tree, or anywhere else on the screen.
/// `hook` is where its thread hangs from: on the tree, a point in the tree picture (fractions, x across
/// from the left, y up from the bottom of the picture), so it moves, leans and falls with the tree;
/// anywhere else, a global point (y up), where it stays.
public struct Ornament: Codable, Sendable, Equatable {
    public enum Kind: String, Codable, Sendable, CaseIterable {
        case baubleRed = "bauble_red", baubleGold = "bauble_gold", baubleBlue = "bauble_blue",
             baubleGreen = "bauble_green", star, bell, candycane, pinecone, gingerbread, robin, icicle,
             snowflake, heart, present

        /// The picture's name in the bundle.
        public var file: String { "orn_" + rawValue }
    }

    public var id: Int
    public var kind: Kind
    public var onTree: Bool
    public var hook: SIMD2<Double>
    /// How far it swings from hanging straight down (radians, positive to the left), and how fast.
    public var swing = 0.0
    public var spin = 0.0

    enum CodingKeys: String, CodingKey { case id, kind, onTree, hook }

    public init(id: Int, kind: Kind, onTree: Bool, hook: SIMD2<Double>) {
        self.id = id
        self.kind = kind
        self.onTree = onTree
        self.hook = hook
    }

    /// The star goes on the tip of the tree and stands up instead of hanging.
    public var isTopper: Bool { kind == .star }
}

/// The new tree's branches, as half-widths of the foliage across the picture (fractions of its width)
/// every twentieth of its height, measured from `tree.png`. An ornament dropped inside them hangs
/// on the tree.
public enum TreeShape {
    static let halfWidths: [Double] = [0, 0, 0, 0, 0.31, 0.48, 0.42, 0.39, 0.36, 0.38, 0.32, 0.29, 0.28,
                                       0.22, 0.19, 0.19, 0.13, 0.09, 0.055, 0.03, 0]
    /// Where the star sits: the tip of the tree.
    public static let tip = SIMD2<Double>(0.5, 0.965)

    /// True if `point` (fractions of the picture, y up) is on the branches.
    public static func covers(_ point: SIMD2<Double>) -> Bool {
        guard point.y >= 0, point.y <= 1 else { return false }
        let f = point.y * 20
        let i = min(19, Int(f))
        let t = f - Double(i)
        let half = halfWidths[i] * (1 - t) + halfWidths[i + 1] * t
        return half > 0.01 && abs(point.x - 0.5) <= half + 0.02
    }
}

/// The ornaments on the desktop: put out from the box, carried with the pointer, dropped on the tree
/// or anywhere, swinging as they move. Saved between launches as JSON (`encoded`).
public struct OrnamentBox: Sendable, Equatable {
    public private(set) var ornaments: [Ornament] = []
    private var nextID = 1

    public init() {}

    public init?(encoded data: Data) {
        guard let list = try? JSONDecoder().decode([Ornament].self, from: data) else { return nil }
        ornaments = list
        nextID = (list.map(\.id).max() ?? 0) + 1
    }

    public var encoded: Data { (try? JSONEncoder().encode(ornaments)) ?? Data() }
    public var isEmpty: Bool { ornaments.isEmpty }

    /// Puts out one of each kind not already out, in a row of free ornaments from `start` going
    /// right, `spacing` apart. Returns how many were added.
    @discardableResult
    public mutating func openBox(start: SIMD2<Double>, spacing: Double) -> Int {
        let out = Set(ornaments.map(\.kind))
        var x = start.x
        var added = 0
        for kind in Ornament.Kind.allCases where !out.contains(kind) {
            ornaments.append(Ornament(id: nextID, kind: kind, onTree: false, hook: SIMD2(x, start.y)))
            nextID += 1
            x += spacing
            added += 1
        }
        return added
    }

    /// Hangs one of each kind on the tree, spread over the branches, and the star on top.
    public mutating func decorateTree<R: RandomNumberGenerator>(using rng: inout R) {
        ornaments.removeAll { $0.onTree }
        var placed: [SIMD2<Double>] = []
        for kind in Ornament.Kind.allCases {
            if kind == .star {
                ornaments.removeAll { $0.kind == .star }
                ornaments.append(Ornament(id: nextID, kind: kind, onTree: true, hook: TreeShape.tip))
                nextID += 1
                continue
            }
            // A spot on the branches, not too close to the others.
            var best = SIMD2(0.5, 0.5), bestGap = -1.0
            for _ in 0..<24 {
                let y = Double.random(in: 0.28...0.8, using: &rng)
                let x = 0.5 + Double.random(in: -1...1, using: &rng) * 0.8 * (TreeShape.halfWidths[Int(y * 20)])
                let p = SIMD2(x, y)
                guard TreeShape.covers(p) else { continue }
                let gap = placed.map { OrnamentBox.distance($0, p) }.min() ?? 1
                if gap > bestGap { best = p; bestGap = gap }
            }
            placed.append(best)
            ornaments.removeAll { $0.kind == kind && !$0.onTree }
            ornaments.append(Ornament(id: nextID, kind: kind, onTree: true, hook: best))
            nextID += 1
        }
    }

    public mutating func removeAll() { ornaments.removeAll() }

    /// The most that can be out at once; taking another from the toolbar puts the oldest away.
    public static let limit = 120

    /// A new ornament of `kind`, free at `global` (taken from the toolbar). Returns its id.
    @discardableResult
    public mutating func add(_ kind: Ornament.Kind, at global: SIMD2<Double>) -> Int {
        if ornaments.count >= OrnamentBox.limit { ornaments.removeFirst(ornaments.count - OrnamentBox.limit + 1) }
        let id = nextID
        nextID += 1
        ornaments.append(Ornament(id: id, kind: kind, onTree: false, hook: global))
        return id
    }

    /// Takes one away (the yeti made off with it).
    public mutating func remove(_ id: Int) { ornaments.removeAll { $0.id == id } }

    static func distance(_ a: SIMD2<Double>, _ b: SIMD2<Double>) -> Double {
        let d = (a - b) * SIMD2(1, 1.2)
        return (d.x * d.x + d.y * d.y).squareRoot()
    }

    public func ornament(_ id: Int) -> Ornament? { ornaments.first { $0.id == id } }

    /// Lets go of a carried ornament. `treePoint` is where its hook is in the tree picture (nil if the
    /// tree is not out or not standing); it hangs on the tree if that is on the branches, otherwise
    /// it stays at `global`.
    public mutating func drop(_ id: Int, global: SIMD2<Double>, treePoint: SIMD2<Double>?) {
        guard let i = ornaments.firstIndex(where: { $0.id == id }) else { return }
        if let p = treePoint {
            if ornaments[i].isTopper, OrnamentBox.distance(p, TreeShape.tip) < 0.16 {
                ornaments[i].onTree = true
                ornaments[i].hook = TreeShape.tip
                return
            }
            if !ornaments[i].isTopper, TreeShape.covers(p) {
                ornaments[i].onTree = true
                ornaments[i].hook = p
                return
            }
        }
        ornaments[i].onTree = false
        ornaments[i].hook = global
    }

    /// Moves a carried ornament (free while carried) and kicks its swing with the pointer's motion.
    public mutating func carry(_ id: Int, to global: SIMD2<Double>, velocity: SIMD2<Double>) {
        guard let i = ornaments.firstIndex(where: { $0.id == id }) else { return }
        ornaments[i].onTree = false
        ornaments[i].hook = global
        ornaments[i].spin += min(max(velocity.x * 0.004, -3), 3)
    }

    /// Swings every ornament back towards hanging straight down; `push` gives a sideways kick (radians a
    /// second) to the ones on the tree, from the tree rocking.
    public mutating func step(dt: Double, treePush: Double) {
        for i in ornaments.indices {
            if ornaments[i].onTree { ornaments[i].spin += treePush }
            ornaments[i].spin += (-38 * ornaments[i].swing - 2.2 * ornaments[i].spin) * dt
            ornaments[i].swing += ornaments[i].spin * dt
            ornaments[i].swing = min(max(ornaments[i].swing, -1.2), 1.2)
        }
    }
}
