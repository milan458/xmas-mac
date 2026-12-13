import Foundation

/// A clump of snow knocked off a pile, falling under gravity. Global coordinates, y up, points.
public struct SnowChunk {
    public var position: SIMD2<Double>
    public var velocity: SIMD2<Double>
    public var radius: Float
    /// 0..<1, gives each clump its own lumpy outline.
    public var seed: Float
    /// Snow it adds to the pile it lands on (square points). Crumbs carry none.
    public var volume: Float
    /// The surface it came off: it never lands back on it.
    public var source: Int?
    public var age: Double = 0

    public init(position: SIMD2<Double>, velocity: SIMD2<Double>, radius: Float, seed: Float,
                volume: Float, source: Int?) {
        self.position = position
        self.velocity = velocity
        self.radius = radius
        self.seed = seed
        self.volume = volume
        self.source = source
    }
}

/// An edge clumps can land on: a window top, the Dock, the bottom of a screen.
public struct LandingSurface {
    public var id: Int
    public var minX: Double
    public var y: Double
    public var cellWidth: Double
    public var cellCount: Int
    public var visible: [Range<Int>]

    public init(id: Int, minX: Double, y: Double, cellWidth: Double, cellCount: Int, visible: [Range<Int>]) {
        self.id = id
        self.minX = minX
        self.y = y
        self.cellWidth = cellWidth
        self.cellCount = cellCount
        self.visible = visible
    }

    /// The visible cell under `x`, if any.
    public func cell(at x: Double) -> Int? {
        let i = Int(((x - minX) / cellWidth).rounded(.down))
        guard i >= 0, i < cellCount, visible.contains(where: { $0.contains(i) }) else { return nil }
        return i
    }
}

public struct Landing: Equatable {
    public var surface: Int
    public var cell: Int
    public var volume: Float
}

/// Falling clumps: gravity, a little air drag, and landing on the highest surface they cross.
public struct ChunkSystem {
    public private(set) var chunks: [SnowChunk] = []
    /// Points per second squared.
    public var gravity: Double = 1500
    public var maxFallSpeed: Double = 1100
    /// Fraction of horizontal speed lost per second.
    public var drag: Double = 0.8
    public static let maxChunks = 3000
    public static let maxAge: Double = 8

    public init() {}

    public var isEmpty: Bool { chunks.isEmpty }

    public mutating func add(_ chunk: SnowChunk) {
        guard chunks.count < ChunkSystem.maxChunks else { return }
        chunks.append(chunk)
    }

    /// Advances every clump by `dt` seconds.
    /// - Parameters:
    ///   - surfaceTop: height of the snow on a surface's cell, or nil if a clump cannot stay there
    ///     (no room); the clump then keeps falling.
    ///   - floorY: clumps that fall this far below everything are removed.
    /// - Returns: where clumps landed. Landed clumps are removed.
    public mutating func step(dt: Double, surfaces: [LandingSurface],
                              surfaceTop: (Int, Int) -> Float?, floorY: Double) -> [Landing] {
        guard dt > 0, !chunks.isEmpty else { return [] }
        var landings: [Landing] = []
        var kept: [SnowChunk] = []
        kept.reserveCapacity(chunks.count)
        for var chunk in chunks {
            let previous = chunk.position
            chunk.velocity.y = max(chunk.velocity.y - gravity * dt, -maxFallSpeed)
            chunk.velocity.x *= max(0, 1 - drag * dt)
            chunk.position += chunk.velocity * dt
            chunk.age += dt

            var landed = false
            if chunk.velocity.y < 0 {
                let sink = Double(chunk.radius) * 0.5 // clumps settle a little into the snow
                var best: (landing: Landing, top: Double)?
                for surface in surfaces where surface.id != chunk.source {
                    guard let cell = surface.cell(at: chunk.position.x),
                          let height = surfaceTop(surface.id, cell) else { continue }
                    let top = surface.y + Double(height)
                    if previous.y - sink >= top - 0.5 && chunk.position.y - sink < top,
                       best == nil || top > best!.top {
                        best = (Landing(surface: surface.id, cell: cell, volume: chunk.volume), top)
                    }
                }
                if let best {
                    landings.append(best.landing)
                    landed = true
                }
            }
            if !landed && chunk.position.y > floorY && chunk.age < ChunkSystem.maxAge {
                kept.append(chunk)
            }
        }
        chunks = kept
        return landings
    }
}
