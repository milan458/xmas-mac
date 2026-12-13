import Foundation

/// Wind in points per second: a steady drift, slow swells and, in a storm, sudden gusts that blow
/// the snow sideways for a few seconds. Everything is a function of time, so every screen agrees.
public struct WindModel: Sendable {
    public var base: Double
    public var gust: Double
    /// Peak sideways speed of a full-strength gust in a full storm.
    public var burstSpeed: Double

    public init(base: Double = 8, gust: Double = 18, burstSpeed: Double = 420) {
        self.base = base
        self.gust = gust
        self.burstSpeed = burstSpeed
    }

    /// - Parameters:
    ///   - gustScale: 1 normally, lower for Reduce Motion.
    ///   - storm: 0 (calm) to 1 (blizzard). Strengthens the drift and brings in gusts.
    public func velocity(at t: Double, gustScale: Double = 1, storm: Double = 0) -> Double {
        let g = 0.6 * sin(t * 0.11 + 0.3) + 0.3 * sin(t * 0.23 + 1.7) + 0.1 * sin(t * 0.71 + 4.1)
        let steady = base * (1 + 3 * storm) + gust * gustScale * (1 + storm) * g
        return steady + storm * gustScale * burstSpeed * burst(at: t, storm: storm)
    }

    /// Slot length for gusts; at most one gust starts in each slot.
    static let gustSlot: Double = 9

    /// How hard a gust is blowing at `t`, 0...1: a quick rise, a few seconds of hold, a slow fade.
    /// The stronger the storm, the more slots have a gust.
    public func burst(at t: Double, storm: Double) -> Double {
        guard storm > 0 else { return 0 }
        let slot = WindModel.gustSlot
        let index = (t / slot).rounded(.down)
        var level = 0.0
        // A gust can run past the end of its slot, so look at the previous slot too.
        for k in [index - 1, index] {
            guard WindModel.noise(k, 1) < 0.35 + 0.5 * storm else { continue }
            let start = k * slot + WindModel.noise(k, 2) * slot * 0.5
            let hold = 2 + WindModel.noise(k, 3) * 3.5
            let strength = 0.55 + 0.45 * WindModel.noise(k, 4)
            let x = t - start
            guard x >= 0 else { continue }
            let rise = WindModel.smoothstep(0, 0.8, x)
            let fade = 1 - WindModel.smoothstep(hold, hold + 2.5, x)
            level = max(level, rise * fade * strength)
        }
        return level
    }

    /// A blizzard from the snowfall slider: nothing below Heavy, full at the top of Blizzard.
    public static func storm(intensity: Double) -> Double {
        smoothstep(0.6, 0.95, intensity)
    }

    /// Storm from a forecast wind speed in metres per second: a breeze is calm, 15 m/s and up is a gale.
    public static func storm(windSpeed: Double) -> Double {
        smoothstep(6, 15, windSpeed)
    }

    static func smoothstep(_ a: Double, _ b: Double, _ x: Double) -> Double {
        let t = min(max((x - a) / (b - a), 0), 1)
        return t * t * (3 - 2 * t)
    }

    /// Repeatable 0..<1 value for a slot and a channel.
    static func noise(_ k: Double, _ channel: Double) -> Double {
        let v = sin(k * 127.1 + channel * 311.7) * 43758.5453
        return v - v.rounded(.down)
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
