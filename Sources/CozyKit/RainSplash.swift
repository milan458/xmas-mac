/// Rain meeting a surface: where drops hit a window top, the Dock or the bottom of the screen, a small
/// flat flash and a crown of droplets thrown up; and water running off the ends of each window top
/// in drips. Global coordinates, y up.
public struct RainSplashes {
    /// A stretch of edge the rain can hit.
    public struct Edge: Equatable {
        public var minX: Double
        public var maxX: Double
        public var y: Double
        /// Water runs off this end (a window top's corner that is in view).
        public var dripsLeft: Bool
        public var dripsRight: Bool

        public init(minX: Double, maxX: Double, y: Double, dripsLeft: Bool = false, dripsRight: Bool = false) {
            self.minX = minX
            self.maxX = maxX
            self.y = y
            self.dripsLeft = dripsLeft
            self.dripsRight = dripsRight
        }
    }

    public struct Droplet {
        public var position: SIMD2<Double>
        public var velocity: SIMD2<Double>
        public var age: Double = 0
        public var life: Double
        public var size: Float
        /// It is gone once it falls back below this (the edge it was thrown up from).
        public var floor: Double
        /// A drip running off a window's end, drawn longer as it speeds up.
        public var isDrip: Bool
    }

    /// The flat flash where a drop lands.
    public struct Ring {
        public var position: SIMD2<Double>
        public var age: Double = 0
        public var life: Double
        public var width: Float
    }

    public private(set) var droplets: [Droplet] = []
    public private(set) var rings: [Ring] = []

    /// Points per second squared.
    public static let gravity = 1100.0
    public static let maxDroplets = 1600
    public static let maxRings = 600
    /// Drops hitting each point of edge per second, at intensity 1.
    public static let hitsPerPoint = 0.05
    /// Drips off each visible window corner per second, at intensity 1.
    public static let dripsPerSecond = 1.4

    private var rng: SplitMix64

    public init(seed: UInt64) {
        rng = SplitMix64(seed: seed)
    }

    public var isEmpty: Bool { droplets.isEmpty && rings.isEmpty }

    /// Advances the splashes by `dt` seconds and, while `raining`, starts new ones along `edges`.
    /// `floorY` is below everything: drips that reach it are gone.
    public mutating func step(dt: Double, edges: [Edge], intensity: Double, raining: Bool, floorY: Double) {
        for i in droplets.indices {
            droplets[i].age += dt
            droplets[i].velocity.y -= RainSplashes.gravity * dt
            droplets[i].position += droplets[i].velocity * dt
        }
        droplets.removeAll { $0.age > $0.life || $0.position.y < $0.floor }
        for i in rings.indices { rings[i].age += dt }
        rings.removeAll { $0.age > $0.life }

        guard raining, intensity > 0, dt > 0 else { return }
        let strength = min(intensity, 1.5)
        for edge in edges where edge.maxX - edge.minX > 1 {
            let hits = count(expected: (edge.maxX - edge.minX) * RainSplashes.hitsPerPoint * strength * dt)
            for _ in 0..<hits {
                splash(at: SIMD2(Double.random(in: edge.minX...edge.maxX, using: &rng), edge.y), strength: strength)
            }
            let drips = RainSplashes.dripsPerSecond * strength * dt
            if edge.dripsLeft { for _ in 0..<count(expected: drips) { drip(from: SIMD2(edge.minX + 2, edge.y - 1), floorY: floorY) } }
            if edge.dripsRight { for _ in 0..<count(expected: drips) { drip(from: SIMD2(edge.maxX - 2, edge.y - 1), floorY: floorY) } }
        }
    }

    /// A whole number of events for an expected (fractional) count.
    private mutating func count(expected: Double) -> Int {
        let whole = expected.rounded(.down)
        return Int(whole) + (Double.random(in: 0..<1, using: &rng) < expected - whole ? 1 : 0)
    }

    private mutating func splash(at point: SIMD2<Double>, strength: Double) {
        if rings.count < RainSplashes.maxRings {
            rings.append(Ring(position: point, life: Double.random(in: 0.12...0.22, using: &rng),
                              width: Float.random(in: 5...9, using: &rng)))
        }
        let pieces = Int.random(in: 2...4, using: &rng)
        for _ in 0..<pieces where droplets.count < RainSplashes.maxDroplets {
            let up = Double.random(in: 70...150, using: &rng) * (0.8 + 0.2 * strength)
            let side = Double.random(in: -90...90, using: &rng)
            droplets.append(Droplet(position: point + SIMD2(0, 1), velocity: SIMD2(side, up),
                                    life: Double.random(in: 0.3...0.5, using: &rng),
                                    size: Float.random(in: 1.1...2.0, using: &rng), floor: point.y - 1,
                                    isDrip: false))
        }
    }

    private mutating func drip(from point: SIMD2<Double>, floorY: Double) {
        guard droplets.count < RainSplashes.maxDroplets else { return }
        droplets.append(Droplet(position: point + SIMD2(Double.random(in: -1.5...1.5, using: &rng), 0),
                                velocity: SIMD2(0, -Double.random(in: 10...40, using: &rng)),
                                life: 3, size: Float.random(in: 1.6...2.4, using: &rng), floor: floorY,
                                isDrip: true))
    }

    /// The edges rain can hit on `surfaces` (the visible runs of each), with drips off the window
    /// corners that are in view. `isWindow` says which surfaces are window tops.
    public static func edges(from surfaces: [LandingSurface], isWindow: (Int) -> Bool) -> [Edge] {
        var edges: [Edge] = []
        for surface in surfaces {
            let window = isWindow(surface.id)
            for run in surface.visible where !run.isEmpty {
                edges.append(Edge(minX: surface.minX + Double(run.lowerBound) * surface.cellWidth,
                                  maxX: surface.minX + Double(run.upperBound) * surface.cellWidth,
                                  y: surface.y,
                                  dripsLeft: window && run.lowerBound == 0,
                                  dripsRight: window && run.upperBound == surface.cellCount))
            }
        }
        return edges
    }
}
