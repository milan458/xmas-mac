import Foundation

/// Gentle, never-repeating-looking wind: a steady drift plus slow gusts, in points per second.
public struct WindModel: Sendable {
    public var base: Double
    public var gust: Double

    public init(base: Double = 8, gust: Double = 18) {
        self.base = base
        self.gust = gust
    }

    public func velocity(at t: Double, gustScale: Double = 1) -> Double {
        let g = 0.6 * sin(t * 0.11 + 0.3) + 0.3 * sin(t * 0.23 + 1.7) + 0.1 * sin(t * 0.71 + 4.1)
        return base + gust * gustScale * g
    }
}

/// CPU-side integrator for the falling snow. It accumulates per-layer fall and drift distances, so
/// changing speed or wind changes the rate, never the position: nothing jumps when a setting moves.
public struct SnowMotion {
    public private(set) var fall = SIMD4<Double>(repeating: 0)
    public private(set) var drift = SIMD4<Double>(repeating: 0)
    public private(set) var swayTime: Double = 0
    /// Seconds of simulated time (drives the wind).
    public private(set) var clock: Double = 0

    public init() {}

    /// - Parameters:
    ///   - wrapSize: the wrap area (screen plus both margins) in points.
    public mutating func advance(dt: Double,
                                 speedMultiplier: Double,
                                 windVelocity: Double,
                                 layers: [SnowLayerSpec],
                                 wrapSize: SIMD2<Double>) {
        guard dt > 0 else { return }
        clock += dt
        let wrapX = wrapSize.x * SnowMath.wrapCycles
        let wrapY = wrapSize.y * SnowMath.wrapCycles
        for (i, layer) in layers.enumerated() where i < 4 {
            fall[i] = (fall[i] + layer.fallSpeed * speedMultiplier * dt).truncatingRemainder(dividingBy: wrapY)
            drift[i] = (drift[i] + windVelocity * layer.windParallax * dt).truncatingRemainder(dividingBy: wrapX)
        }
        swayTime = (swayTime + dt * speedMultiplier).truncatingRemainder(dividingBy: SnowMath.swayPeriod)
    }

    public func uniforms(viewSize: SIMD2<Float>, opacity: Float, swayScale: Float,
                         margin: SIMD2<Float> = SnowPreset.margin, rain: Bool = false) -> SnowUniforms {
        var uniforms = SnowUniforms(viewSize: viewSize,
                                    margin: margin,
                                    fallOffset: SIMD4<Float>(fall),
                                    windOffset: SIMD4<Float>(drift),
                                    swayTime: Float(swayTime),
                                    opacity: opacity,
                                    swayScale: swayScale)
        uniforms.rain = rain ? 1 : 0
        return uniforms
    }
}
