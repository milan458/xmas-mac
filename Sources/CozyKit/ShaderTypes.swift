import simd

/// Per-flake data uploaded once. Layout must match `struct Flake` in `SnowShaderSource`.
public struct FlakeInstance: Equatable {
    /// x0 (0..1), y0 (0..1), diameter (pt), speed factor.
    public var a: SIMD4<Float>
    /// sway amplitude (pt), sway frequency (rad/s), sway phase, alpha.
    public var b: SIMD4<Float>

    public init(a: SIMD4<Float>, b: SIMD4<Float>) {
        self.a = a
        self.b = b
    }
}

/// Per-frame uniforms. Layout must match `struct SnowUniforms` in `SnowShaderSource` (64 bytes).
public struct SnowUniforms: Equatable {
    public var viewSize: SIMD2<Float>
    public var margin: SIMD2<Float>
    /// Accumulated fall distance per layer, in points.
    public var fallOffset: SIMD4<Float>
    /// Accumulated wind drift per layer, in points.
    public var windOffset: SIMD4<Float>
    public var swayTime: Float
    /// Global fade, 0...1.
    public var opacity: Float
    /// Multiplier on sway amplitude (Reduce Motion lowers it).
    public var swayScale: Float
    /// 0 draws snowflakes, 1 draws rain streaks from the same instances.
    public var rain: Float = 0

    public init(viewSize: SIMD2<Float>, margin: SIMD2<Float>, fallOffset: SIMD4<Float>,
                windOffset: SIMD4<Float>, swayTime: Float, opacity: Float, swayScale: Float) {
        self.viewSize = viewSize
        self.margin = margin
        self.fallOffset = fallOffset
        self.windOffset = windOffset
        self.swayTime = swayTime
        self.opacity = opacity
        self.swayScale = swayScale
    }
}
