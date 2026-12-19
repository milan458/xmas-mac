// Twin of Sources/CozyKit/SnowField.swift (SplitMix64 lives in Foundation/Random.cs)
namespace CozyKit;

/// The static set of flakes for one screen. Generated once; all motion happens in the shader.
public sealed class SnowField
{
    public readonly IReadOnlyList<FlakeInstance> instances;
    /// Index range of each layer in `instances`, far to near.
    public readonly IReadOnlyList<HalfOpenRange<int>> layerRanges;

    public SnowField(IReadOnlyList<FlakeInstance> instances, IReadOnlyList<HalfOpenRange<int>> layerRanges)
    {
        this.instances = instances;
        this.layerRanges = layerRanges;
    }

    public static SnowField make(Double2 viewSize, IReadOnlyList<SnowLayerSpec>? layers = null, ulong seed = 0)
    {
        layers ??= SnowPreset.layers;
        if (layers.Count > 4) throw new ArgumentException("The shader supports at most 4 layers");
        var rng = new SplitMix64(seed);
        var areaScale = Math.Max(0.25, (viewSize.x * viewSize.y) / SnowPreset.referenceArea);
        var steps = SnowMath.speedFactorSteps;
        var stepsCount = steps.upperBound - steps.lowerBound + 1;
        var instances = new List<FlakeInstance>();
        var ranges = new List<HalfOpenRange<int>>();

        foreach (var spec in layers)
        {
            var count = Math.Max(1, (int)(spec.countAtReference * areaScale * SnowPreset.maxIntensity).rounded());
            var start = instances.Count;
            instances.Capacity = Math.Max(instances.Capacity, start + count);
            for (int n = 0; n < count; n++)
            {
                // Bigger flakes in a layer tend to fall faster, with some jitter, which reads as depth.
                var sizeT = SwiftRandom.random(R.closed(0f, 1f), ref rng);
                var speedT = Math.Min(0.999f, sizeT * 0.7f + SwiftRandom.random(R.closed(0f, 0.3f), ref rng));
                var k = steps.lowerBound + (int)(speedT * (float)stepsCount);
                var size = spec.size.lowerBound + (spec.size.upperBound - spec.size.lowerBound) * sizeT;
                var harmonic = SwiftRandom.random(SnowMath.swayHarmonics, ref rng);
                // Swift evaluates the initialiser arguments left to right; so does C#.
                var a = new Float4(SwiftRandom.random(R.halfOpen(0f, 1f), ref rng),
                                   SwiftRandom.random(R.halfOpen(0f, 1f), ref rng),
                                   size,
                                   (float)k / (float)SnowMath.wrapCycles);
                var b = new Float4(SwiftRandom.random(spec.sway, ref rng),
                                   (float)SnowMath.swayBaseFrequency * (float)harmonic,
                                   SwiftRandom.random(R.halfOpen(0f, 2 * SwiftMath.floatPi), ref rng),
                                   SwiftRandom.random(spec.alpha, ref rng));
                instances.Add(new FlakeInstance(a, b));
            }
            ranges.Add(R.halfOpen(start, instances.Count));
        }
        return new SnowField(instances, ranges);
    }


    /// How many flakes of a layer to draw at an intensity of 0...maxIntensity. Flakes are in random
    /// order, so drawing the first n is a random subset and changing intensity never moves a flake.
    public int drawCount(int layer, double intensity)
    {
        var range = layerRanges[layer];
        var fraction = Math.Min(Math.Max(intensity, 0), SnowPreset.maxIntensity) / SnowPreset.maxIntensity;
        return (int)((double)(range.upperBound - range.lowerBound) * fraction).rounded();
    }
}
