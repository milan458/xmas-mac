import Foundation

/// String lights hung along the top of a window: a sagging wire between hooks, with bulbs hanging
/// off it. Positions are relative to the window's top-left corner (y up, so the wire is at y < 0).
public struct LightString: Equatable {
    public struct Bulb: Equatable {
        public var position: SIMD2<Float>
        /// Index into `LightString.palette`.
        public var colour: Int
        public var seed: Float
        /// Slight tilt, radians.
        public var tilt: Float
    }

    public var wire: [SIMD2<Float>]
    public var bulbs: [Bulb]

    /// Classic multicolour set: red, green, blue, amber, warm white (linear-ish RGB).
    public static let palette: [SIMD3<Float>] = [
        SIMD3(1.0, 0.16, 0.12),
        SIMD3(0.2, 0.9, 0.35),
        SIMD3(0.25, 0.45, 1.0),
        SIMD3(1.0, 0.62, 0.12),
        SIMD3(1.0, 0.86, 0.6),
    ]

    public static let hookInset: Float = 14
    public static let hookSpacing: Float = 110
    public static let wireDrop: Float = 3
    public static let sag: Float = 7
    public static let bulbSpacing: Float = 24
    public static let bulbDrop: Float = 5

    /// Lights for a window `width` points wide. The same `seed` gives the same colours and tilts.
    public static func make(width: Float, seed: UInt64) -> LightString {
        guard width > hookInset * 2 + 20 else { return LightString(wire: [], bulbs: []) }
        let span = width - hookInset * 2
        let spans = max(1, Int((span / hookSpacing).rounded()))
        var wire: [SIMD2<Float>] = []
        for i in 0..<spans {
            let x0 = hookInset + span * Float(i) / Float(spans)
            let x1 = hookInset + span * Float(i + 1) / Float(spans)
            let points = Catenary.points(from: SIMD2(x0, -wireDrop), to: SIMD2(x1, -wireDrop), sag: sag, count: 10)
            wire.append(contentsOf: i == 0 ? points : Array(points.dropFirst()))
        }

        // Walk the wire and hang a bulb every `bulbSpacing` points of length.
        var rng = SplitMix64(seed: seed)
        var bulbs: [Bulb] = []
        var carried: Float = bulbSpacing / 2
        var colour = Int.random(in: 0..<palette.count, using: &rng)
        for i in 1..<wire.count {
            let a = wire[i - 1], b = wire[i]
            let d = b - a
            let length = (d.x * d.x + d.y * d.y).squareRoot()
            var along = bulbSpacing - carried
            while along <= length {
                let p = a + d * (along / length)
                colour = (colour + 1 + (Int.random(in: 0..<4, using: &rng) == 0 ? 1 : 0)) % palette.count
                bulbs.append(Bulb(position: SIMD2(p.x, p.y - bulbDrop), colour: colour,
                                  seed: Float.random(in: 0..<1, using: &rng),
                                  tilt: Float.random(in: -0.28...0.28, using: &rng)))
                along += bulbSpacing
            }
            carried = length - (along - bulbSpacing)
        }
        return LightString(wire: wire, bulbs: bulbs)
    }
}
