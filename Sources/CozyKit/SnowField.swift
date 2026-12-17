import Foundation

/// The static set of flakes for one screen. Generated once; all motion happens in the shader.
public struct SnowField {
    public let instances: [FlakeInstance]
    /// Index range of each layer in `instances`, far to near.
    public let layerRanges: [Range<Int>]

    public static func make(viewSize: SIMD2<Double>,
                            layers: [SnowLayerSpec] = SnowPreset.layers,
                            seed: UInt64) -> SnowField {
        precondition(layers.count <= 4, "The shader supports at most 4 layers")
        var rng = SplitMix64(seed: seed)
        let areaScale = max(0.25, (viewSize.x * viewSize.y) / SnowPreset.referenceArea)
        let steps = SnowMath.speedFactorSteps
        var instances: [FlakeInstance] = []
        var ranges: [Range<Int>] = []

        for spec in layers {
            let count = max(1, Int((Double(spec.countAtReference) * areaScale * SnowPreset.maxIntensity).rounded()))
            let start = instances.count
            instances.reserveCapacity(start + count)
            for _ in 0..<count {
                // Bigger flakes in a layer tend to fall faster, with some jitter, which reads as depth.
                let sizeT = Float.random(in: 0...1, using: &rng)
                let speedT = min(0.999, sizeT * 0.7 + Float.random(in: 0...0.3, using: &rng))
                let k = steps.lowerBound + Int(speedT * Float(steps.count))
                let size = spec.size.lowerBound + (spec.size.upperBound - spec.size.lowerBound) * sizeT
                let harmonic = Int.random(in: SnowMath.swayHarmonics, using: &rng)
                instances.append(FlakeInstance(
                    a: SIMD4(Float.random(in: 0..<1, using: &rng),
                             Float.random(in: 0..<1, using: &rng),
                             size,
                             Float(k) / Float(SnowMath.wrapCycles)),
                    b: SIMD4(Float.random(in: spec.sway, using: &rng),
                             Float(SnowMath.swayBaseFrequency) * Float(harmonic),
                             Float.random(in: 0..<(2 * .pi), using: &rng),
                             Float.random(in: spec.alpha, using: &rng))))
            }
            ranges.append(start..<instances.count)
        }
        return SnowField(instances: instances, layerRanges: ranges)
    }

    /// How many flakes of a layer to draw at an intensity of 0...maxIntensity. Flakes are in random
    /// order, so drawing the first n is a random subset and changing intensity never moves a flake.
    public func drawCount(layer: Int, intensity: Double) -> Int {
        let range = layerRanges[layer]
        let fraction = min(max(intensity, 0), SnowPreset.maxIntensity) / SnowPreset.maxIntensity
        return Int((Double(range.count) * fraction).rounded())
    }
}

/// Small deterministic RNG so a seed always gives the same field (tests, and recordings that match).
public struct SplitMix64: RandomNumberGenerator {
    private var state: UInt64

    public init(seed: UInt64) { state = seed }

    public mutating func next() -> UInt64 {
        state &+= 0x9E37_79B9_7F4A_7C15
        var z = state
        z = (z ^ (z >> 30)) &* 0xBF58_476D_1CE4_E5B9
        z = (z ^ (z >> 27)) &* 0x94D0_49BB_1331_11EB
        return z ^ (z >> 31)
    }
}
