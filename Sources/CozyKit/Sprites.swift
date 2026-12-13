import Foundation

/// One quad in the sprite pass. Layout must match `struct Sprite` in `SpriteShaderSource` (64 bytes).
public struct SpriteInstance: Equatable {
    public enum Mode: Float {
        /// Premultiplied texture, tinted by `color.rgb`, faded by `color.a`.
        case texture = 0
        /// Soft elliptical contact shadow.
        case shadow = 1
        /// Soft radial light: brightens what is under it more than it covers it.
        case glow = 2
        /// Video on black: brightness becomes alpha (fire).
        case lumaKey = 3
        /// Shaded ball of snow lit from the upper left; `params.z` is the roll angle.
        case snowBall = 4
        /// Procedural flame, a placeholder until the real fire clip exists; `params.z` is a seed.
        case flame = 5
        /// Frost sheet with fern crystals; the bound texture is the scrape mask.
        case frost = 6
        /// Deep snow sheet with wavy edges; `params.z` is a seed, `params.w` the wavy-edge flags.
        case snowSheet = 7
        /// Solid soft disc in `color`.
        case disc = 8
        /// A wire or thin bar, soft along its width (rotate with the rotation parameter).
        case line = 9
    }

    public struct WavyEdges: OptionSet, Sendable {
        public let rawValue: Int
        public init(rawValue: Int) { self.rawValue = rawValue }
        public static let top = WavyEdges(rawValue: 1)
        public static let left = WavyEdges(rawValue: 2)
        public static let right = WavyEdges(rawValue: 4)
        public static let bottom = WavyEdges(rawValue: 8)
    }

    /// Centre x, centre y, half width, half height (points, screen-local, y up).
    public var rect: SIMD4<Float>
    /// u0, v0, u1, v1 texture coordinates for the top-left and bottom-right corners.
    public var uv: SIMD4<Float>
    /// Tint (or colour) and opacity.
    public var color: SIMD4<Float>
    /// mode, rotation (radians, anticlockwise), p2, p3.
    public var params: SIMD4<Float>

    public init(center: SIMD2<Float>, size: SIMD2<Float>, mode: Mode,
                color: SIMD4<Float> = SIMD4(1, 1, 1, 1), uv: SIMD4<Float> = SIMD4(0, 0, 1, 1),
                rotation: Float = 0, p2: Float = 0, p3: Float = 0) {
        rect = SIMD4(center.x, center.y, size.x / 2, size.y / 2)
        self.uv = uv
        self.color = color
        params = SIMD4(mode.rawValue, rotation, p2, p3)
    }

    public var center: SIMD2<Float> {
        get { SIMD2(rect.x, rect.y) }
        set { rect.x = newValue.x; rect.y = newValue.y }
    }

    /// Mirror the texture horizontally.
    public mutating func flipX() {
        uv = SIMD4(uv.z, uv.y, uv.x, uv.w)
    }
}

public extension SpriteInstance {
    /// A line from `a` to `b`, `width` points thick.
    static func line(from a: SIMD2<Float>, to b: SIMD2<Float>, width: Float, color: SIMD4<Float>) -> SpriteInstance {
        let d = b - a
        let length = (d.x * d.x + d.y * d.y).squareRoot()
        return SpriteInstance(center: (a + b) / 2, size: SIMD2(length + width * 0.5, width), mode: .line,
                              color: color, rotation: atan2(d.y, d.x))
    }
}

/// Twinkle for light bulbs: a slow shimmer with occasional dips, different for every seed.
public enum Twinkle {
    public static func level(time: Double, seed: Float) -> Float {
        let s = Double(seed)
        let shimmer = 0.5 + 0.5 * sin(time * (1.3 + s * 1.7) + s * 40)
        // Every few seconds each bulb dips for a moment; dips are spread out by the seed.
        let cycle = (time * (0.17 + s * 0.11) + s * 7).truncatingRemainder(dividingBy: 1)
        let dip = cycle < 0.12 ? (0.5 - 0.5 * cos(cycle / 0.12 * 2 * .pi)) : 0
        return Float(max(0.08, (0.65 + 0.35 * shimmer) * (1 - 0.9 * dip)))
    }
}

/// Points along a sagging wire between two hooks (a parabola, close enough to a catenary).
public enum Catenary {
    public static func points(from a: SIMD2<Float>, to b: SIMD2<Float>, sag: Float, count: Int) -> [SIMD2<Float>] {
        guard count >= 2 else { return [a, b] }
        return (0..<count).map { i in
            let t = Float(i) / Float(count - 1)
            var p = a + (b - a) * t
            p.y -= sag * 4 * t * (1 - t)
            return p
        }
    }
}
