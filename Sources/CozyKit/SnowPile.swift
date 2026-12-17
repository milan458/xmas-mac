import Foundation

/// Settled snow along one horizontal edge (a window top, the Dock, the bottom of a screen), stored
/// as a height field of fixed-width cells, left to right.
///
/// Snow builds up from individual landings (small bumps at random places), is capped by a slowly
/// varying ceiling so the top stays irregular even when full, and slumps where it gets too steep.
/// The ends taper to nothing so snow does not overhang rounded window corners.
public struct SnowPile {
    public enum ResizeAnchor {
        case leading, trailing, stretch
    }

    public private(set) var heights: [Float]
    public let cellWidth: Float
    public let maxHeight: Float
    public let cornerRadius: Float
    /// Per-cell ceiling, 0...maxHeight: irregular profile times the corner taper, times `ceilingScale`.
    public private(set) var caps: [Float]
    /// The profile before `ceilingScale`.
    private var baseCaps: [Float] = []
    /// How deep the pile may get, as a share of its full depth (0...1). "Drift until Christmas" raises
    /// it day by day; lowering it trims the snow down to the new ceiling.
    public private(set) var ceilingScale: Float = 1
    private var rng: SplitMix64

    /// Peak of one landing's bump, in points, and its shape over five cells.
    static let bumpPeak: Float = 0.3
    static let bumpKernel: [Float] = [0.3, 0.7, 1.0, 0.7, 0.3]
    /// Angle of repose: the largest height step allowed between neighbouring cells.
    static let maxStep: Float = 0.45
    /// Share of new snow laid down evenly; the rest lands as bumps. The even part makes the strip
    /// continuous within a second or two, the bumps keep its top irregular.
    static let evenShare: Float = 0.5

    public init(width: Double, cellWidth: Float = 2, maxHeight: Float, cornerRadius: Float, seed: UInt64) {
        self.cellWidth = cellWidth
        self.maxHeight = maxHeight
        self.cornerRadius = cornerRadius
        self.rng = SplitMix64(seed: seed)
        let count = SnowPile.cellCount(width: width, cellWidth: cellWidth)
        heights = Array(repeating: 0, count: count)
        caps = []
        baseCaps = makeCaps(count: count)
        caps = baseCaps
    }

    public mutating func setCeiling(scale: Float) {
        let scale = min(1, max(0, scale))
        guard scale != ceilingScale else { return }
        ceilingScale = scale
        caps = baseCaps.map { $0 * scale }
        for i in heights.indices { heights[i] = min(heights[i], caps[i]) }
    }

    public static func cellCount(width: Double, cellWidth: Float) -> Int {
        max(1, Int((width / Double(cellWidth)).rounded(.up)))
    }

    /// Mean height over all cells, in points.
    public var meanHeight: Float {
        heights.isEmpty ? 0 : heights.reduce(0, +) / Float(heights.count)
    }

    /// Match a new edge width. `anchor` says which end of the old pile stays put.
    public mutating func resize(toWidth width: Double, anchor: ResizeAnchor) {
        let count = SnowPile.cellCount(width: width, cellWidth: cellWidth)
        guard count != heights.count else { return }
        let old = heights
        var new = Array(repeating: Float(0), count: count)
        switch anchor {
        case .leading:
            for i in 0..<min(count, old.count) { new[i] = old[i] }
        case .trailing:
            let shift = old.count - count
            for i in 0..<count where i + shift >= 0 && i + shift < old.count { new[i] = old[i + shift] }
        case .stretch:
            for i in 0..<count {
                let source = Int(Float(i) * Float(old.count) / Float(count))
                new[i] = old[min(old.count - 1, source)]
            }
        }
        baseCaps = makeCaps(count: count)
        caps = baseCaps.map { $0 * ceilingScale }
        heights = zip(new, caps).map { min($0, $1) }
    }

    /// Let snow land on the visible cells for `dt` seconds. `rate` is the mean height gained per
    /// second while the pile is empty, in points; growth slows as each cell nears its ceiling.
    public mutating func accumulate(dt: Float, rate: Float, visible: [Range<Int>]) {
        let visibleCells = visible.reduce(0) { $0 + $1.count }
        guard dt > 0, rate > 0, visibleCells > 0 else { return }

        let even = rate * dt * SnowPile.evenShare
        for segment in visible {
            for i in segment where caps[i] > 0 {
                heights[i] = min(caps[i], heights[i] + even * max(0, 1 - heights[i] / caps[i]))
            }
        }

        let bumpVolume = SnowPile.bumpPeak * SnowPile.bumpKernel.reduce(0, +)
        let expected = rate * dt * (1 - SnowPile.evenShare) * Float(visibleCells) / bumpVolume
        var landings = Int(expected)
        if Float.random(in: 0..<1, using: &rng) < expected - Float(landings) { landings += 1 }

        let half = SnowPile.bumpKernel.count / 2
        for _ in 0..<landings {
            // Pick a visible cell uniformly across all visible segments.
            var pick = Int.random(in: 0..<visibleCells, using: &rng)
            var centre = 0
            for segment in visible {
                if pick < segment.count { centre = segment.lowerBound + pick; break }
                pick -= segment.count
            }
            for (k, weight) in SnowPile.bumpKernel.enumerated() {
                let i = centre + k - half
                guard i >= 0, i < heights.count, caps[i] > 0 else { continue }
                let room = max(0, 1 - heights[i] / caps[i])
                heights[i] = min(caps[i], heights[i] + SnowPile.bumpPeak * weight * room)
            }
        }
        relax()
    }

    /// Remove snow uniformly (melting, or knocked off), in points.
    public mutating func remove(_ amount: Float) {
        for i in heights.indices { heights[i] = max(0, heights[i] - amount) }
    }

    /// Melt a hollow around `cell`: `amount` points at the centre, easing to nothing at `radius` cells.
    public mutating func melt(around cell: Int, radius: Int, amount: Float) {
        guard radius > 0, !heights.isEmpty else { return }
        let lower = max(0, cell - radius), upper = min(heights.count - 1, cell + radius)
        guard lower <= upper else { return }
        for i in lower...upper {
            let t = Float(abs(i - cell)) / Float(radius)
            let falloff = 0.5 + 0.5 * cos(t * .pi)
            heights[i] = max(0, heights[i] - amount * falloff)
        }
    }

    /// Takes `fraction` of the snow in cells `range` (a rolling snowball) and returns the heights removed, summed.
    public mutating func take(_ range: Range<Int>, fraction: Float) -> Float {
        let lower = max(0, range.lowerBound), upper = min(heights.count, range.upperBound)
        guard lower < upper else { return 0 }
        var taken: Float = 0
        for i in lower..<upper {
            let amount = heights[i] * fraction
            heights[i] -= amount
            taken += amount
        }
        return taken
    }

    public mutating func clear() {
        for i in heights.indices { heights[i] = 0 }
    }

    /// A lump of snow taken off the pile.
    public struct Clump: Equatable {
        /// Centre, in cells from the left end (fractional).
        public var centre: Float
        /// Cross-section area in square points (height times width).
        public var volume: Float
        public var meanHeight: Float
    }

    /// Knocks snow off as clumps of 2 to 4 cells. Each clump is taken with probability `fraction`
    /// (1 takes everything in `segments`). Clumps too small to see are dropped silently.
    public mutating func takeClumps(from segments: [Range<Int>], fraction: Float) -> [Clump] {
        var clumps: [Clump] = []
        for segment in segments {
            var i = segment.lowerBound
            while i < segment.upperBound {
                let size = min(Int.random(in: 2...4, using: &rng), segment.upperBound - i)
                let take = fraction >= 1 || Float.random(in: 0..<1, using: &rng) < fraction
                if take {
                    var sum: Float = 0
                    for c in i..<(i + size) { sum += heights[c]; heights[c] = 0 }
                    let volume = sum * cellWidth
                    if volume >= 0.6 {
                        clumps.append(Clump(centre: Float(i) + Float(size) / 2, volume: volume,
                                            meanHeight: sum / Float(size)))
                    }
                }
                i += size
            }
        }
        if fraction < 1 { relax() }
        return clumps
    }

    /// Takes up to `depth` points off the top of cells `range` (the pointer kicking the drift), as
    /// clumps of 2 to 4 cells. Clumps too small to see are dropped silently.
    public mutating func skim(_ range: Range<Int>, depth: Float) -> [Clump] {
        let lower = max(0, range.lowerBound), upper = min(heights.count, range.upperBound)
        guard lower < upper, depth > 0 else { return [] }
        var clumps: [Clump] = []
        var i = lower
        while i < upper {
            let size = min(Int.random(in: 2...4, using: &rng), upper - i)
            var sum: Float = 0
            for c in i..<(i + size) {
                let taken = min(heights[c], depth)
                heights[c] -= taken
                sum += taken
            }
            let volume = sum * cellWidth
            if volume >= 0.6 {
                clumps.append(Clump(centre: Float(i) + Float(size) / 2, volume: volume, meanHeight: sum / Float(size)))
            }
            i += size
        }
        relax()
        return clumps
    }

    /// Adds a landed clump's snow around `cell`, up to the ceiling there.
    public mutating func deposit(at cell: Int, volume: Float) {
        let weights: [Float] = [0.25, 0.5, 1, 0.5, 0.25]
        let total = weights.reduce(0, +)
        let dh = volume / cellWidth / total
        for (k, weight) in weights.enumerated() {
            let i = cell + k - weights.count / 2
            guard i >= 0, i < heights.count else { continue }
            heights[i] = min(caps[i], heights[i] + dh * weight)
        }
        relax()
    }

    /// Whether a clump landing on `cell` has room to stay (otherwise it slides off and keeps falling).
    public func hasRoom(at cell: Int) -> Bool {
        cell >= 0 && cell < heights.count && heights[cell] < caps[cell] - 0.3
    }

    /// Slump wherever neighbouring cells differ by more than the angle of repose.
    private mutating func relax() {
        guard heights.count > 1 else { return }
        for pass in 0..<2 {
            let forward = pass == 0
            var i = forward ? 0 : heights.count - 2
            while forward ? i < heights.count - 1 : i >= 0 {
                let diff = heights[i] - heights[i + 1]
                if abs(diff) > SnowPile.maxStep {
                    let move = (abs(diff) - SnowPile.maxStep) / 2 * (diff > 0 ? 1 : -1)
                    heights[i] -= move
                    heights[i + 1] += move
                }
                i += forward ? 1 : -1
            }
        }
        for i in heights.indices { heights[i] = min(heights[i], caps[i]) }
    }

    private mutating func makeCaps(count: Int) -> [Float] {
        // Smooth noise between 0.7 and 1.0: random knots, cosine-interpolated. Deeper piles get
        // wider waves, so a deep drift rolls gently instead of looking spiky.
        let spacing = max(8, Int((maxHeight * 1.5 / cellWidth).rounded()))
        let knots = (0...(count / spacing + 1)).map { _ in Float.random(in: 0.7...1.0, using: &rng) }
        let width = Float(count) * cellWidth
        return (0..<count).map { i in
            let k = i / spacing
            let t = Float(i % spacing) / Float(spacing)
            let s = (1 - cos(t * .pi)) / 2
            let noise = knots[k] * (1 - s) + knots[k + 1] * s
            let centre = (Float(i) + 0.5) * cellWidth
            let fromEnd = min(centre, width - centre)
            return maxHeight * noise * SnowPile.taper(fromEnd, radius: cornerRadius)
        }
    }

    static func taper(_ distance: Float, radius: Float) -> Float {
        guard radius > 0 else { return 1 }
        let start: Float = radius * 0.25
        let t = min(max((distance - start) / (radius - start), 0), 1)
        return t * t * (3 - 2 * t)
    }
}
