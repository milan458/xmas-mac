import Foundation

/// One depth layer of falling snow. Far layers are smaller, slower, dimmer and drift less.
public struct SnowLayerSpec: Sendable {
    public var name: String
    /// Flakes in this layer at full intensity on a screen of `SnowPreset.referenceArea`.
    public var countAtReference: Int
    /// Flake diameter in points.
    public var size: ClosedRange<Float>
    /// Base fall speed in points per second (each flake scales it by its speed factor).
    public var fallSpeed: Double
    /// Side-to-side sway amplitude in points.
    public var sway: ClosedRange<Float>
    public var alpha: ClosedRange<Float>
    /// How much of the wind this layer shows (perspective: far snow appears to drift less).
    public var windParallax: Double

    public init(name: String, countAtReference: Int, size: ClosedRange<Float>, fallSpeed: Double,
                sway: ClosedRange<Float>, alpha: ClosedRange<Float>, windParallax: Double) {
        self.name = name
        self.countAtReference = countAtReference
        self.size = size
        self.fallSpeed = fallSpeed
        self.sway = sway
        self.alpha = alpha
        self.windParallax = windParallax
    }
}

public enum SnowPreset {
    /// A 14-inch MacBook Pro screen at its default scaled resolution, in points.
    public static let referenceArea: Double = 1512 * 982

    /// Fine, small, plain white flakes, lots of them (matches the reference footage in docs/PLAN.md, section 3).
    /// Drawn far to near. The shader supports at most 4 layers.
    public static let layers: [SnowLayerSpec] = [
        SnowLayerSpec(name: "far", countAtReference: 1100, size: 1.2...2.2, fallSpeed: 34,
                      sway: 3...8, alpha: 0.35...0.6, windParallax: 0.45),
        SnowLayerSpec(name: "mid", countAtReference: 600, size: 2.0...3.2, fallSpeed: 56,
                      sway: 5...12, alpha: 0.6...0.85, windParallax: 0.7),
        SnowLayerSpec(name: "near", countAtReference: 220, size: 3.0...4.8, fallSpeed: 90,
                      sway: 8...16, alpha: 0.85...1.0, windParallax: 1.0),
    ]

    /// Flakes wrap around in an area slightly larger than the screen so they enter and leave off-screen.
    /// x is wide enough to hide sway and wind at the side edges; y covers the largest flake.
    public static let margin = SIMD2<Float>(48, 12)

    /// The snowfall slider goes past Blizzard (1) to a whiteout: the field holds this many times
    /// `countAtReference` flakes, and intensity 1 draws the same number as before.
    public static let maxIntensity: Double = 1.5
}

/// Constants shared by the CPU-side motion and the shader.
public enum SnowMath {
    /// Offsets wrap after this many screen heights/widths. Every speed factor times this is a whole
    /// number, so wrapping an offset moves each flake by a whole number of screens: no visible jump.
    public static let wrapCycles: Double = 10
    /// A flake's speed factor is k / wrapCycles for k in this range (0.7x to 1.3x the layer speed).
    public static let speedFactorSteps: ClosedRange<Int> = 7...13
    /// Sway frequencies are whole multiples of this, so sway time can wrap at one base period.
    public static let swayBaseFrequency: Double = 2 * .pi / 12
    public static let swayHarmonics: ClosedRange<Int> = 1...3
    public static var swayPeriod: Double { 2 * .pi / swayBaseFrequency }

    /// CPU mirror of the vertex shader's flake position (centre, points, origin bottom-left).
    /// Used by tests, and later by anything that needs to know where a falling flake is.
    public static func position(of flake: FlakeInstance, layer: Int, uniforms u: SnowUniforms) -> SIMD2<Float> {
        let w = u.viewSize.x + 2 * u.margin.x
        let h = u.viewSize.y + 2 * u.margin.y
        let fall = fmodf(flake.a.y * h + u.fallOffset[layer] * flake.a.w, h)
        let y = u.viewSize.y + u.margin.y - fall
        let sway = u.swayScale * flake.b.x * sinf(flake.b.y * u.swayTime + flake.b.z)
        var x = fmodf(flake.a.x * w + u.windOffset[layer] * flake.a.w + sway, w)
        if x < 0 { x += w }
        return SIMD2(x - u.margin.x, y)
    }
}
