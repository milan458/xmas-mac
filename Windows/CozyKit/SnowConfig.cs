// Twin of Sources/CozyKit/SnowConfig.swift
namespace CozyKit;

/// One depth layer of falling snow. Far layers are smaller, slower, dimmer and drift less.
public struct SnowLayerSpec
{
    public string name;
    /// Flakes in this layer at full intensity on a screen of `SnowPreset.referenceArea`.
    public int countAtReference;
    /// Flake diameter in points.
    public ClosedRange<float> size;
    /// Base fall speed in points per second (each flake scales it by its speed factor).
    public double fallSpeed;
    /// Side-to-side sway amplitude in points.
    public ClosedRange<float> sway;
    public ClosedRange<float> alpha;
    /// How much of the wind this layer shows (perspective: far snow appears to drift less).
    public double windParallax;

    public SnowLayerSpec(string name, int countAtReference, ClosedRange<float> size, double fallSpeed,
                         ClosedRange<float> sway, ClosedRange<float> alpha, double windParallax)
    {
        this.name = name;
        this.countAtReference = countAtReference;
        this.size = size;
        this.fallSpeed = fallSpeed;
        this.sway = sway;
        this.alpha = alpha;
        this.windParallax = windParallax;
    }
}

public static class SnowPreset
{
    /// A 14-inch MacBook Pro screen at its default scaled resolution, in points.
    public const double referenceArea = 1512.0 * 982;

    /// Fine, small, plain white flakes, lots of them (matches the reference footage in docs/PLAN.md, section 3).
    /// Drawn far to near. The shader supports at most 4 layers.
    public static readonly IReadOnlyList<SnowLayerSpec> layers = new List<SnowLayerSpec>
    {
        new("far", 1100, R.closed(1.2f, 2.2f), 34, R.closed(3f, 8f), R.closed(0.35f, 0.6f), 0.45),
        new("mid", 600, R.closed(2.0f, 3.2f), 56, R.closed(5f, 12f), R.closed(0.6f, 0.85f), 0.7),
        new("near", 220, R.closed(3.0f, 4.8f), 90, R.closed(8f, 16f), R.closed(0.85f, 1.0f), 1.0),
    };

    /// Flakes wrap around in an area slightly larger than the screen so they enter and leave off-screen.
    /// x is wide enough to hide sway and wind at the side edges; y covers the largest flake.
    public static readonly Float2 margin = new(48, 12);

    /// The snowfall slider goes past Blizzard (1) to a whiteout: the field holds this many times
    /// `countAtReference` flakes, and intensity 1 draws the same number as before.
    public const double maxIntensity = 1.5;
}

/// Constants shared by the CPU-side motion and the shader.
public static class SnowMath
{
    /// Offsets wrap after this many screen heights/widths. Every speed factor times this is a whole
    /// number, so wrapping an offset moves each flake by a whole number of screens: no visible jump.
    public const double wrapCycles = 10;
    /// A flake's speed factor is k / wrapCycles for k in this range (0.7x to 1.3x the layer speed).
    public static readonly ClosedRange<int> speedFactorSteps = R.closed(7, 13);
    /// Sway frequencies are whole multiples of this, so sway time can wrap at one base period.
    public const double swayBaseFrequency = 2 * Math.PI / 12;
    public static readonly ClosedRange<int> swayHarmonics = R.closed(1, 3);
    public static double swayPeriod => 2 * Math.PI / swayBaseFrequency;

    /// CPU mirror of the vertex shader's flake position (centre, points, origin bottom-left).
    /// Used by tests, and later by anything that needs to know where a falling flake is.
    public static Float2 position(FlakeInstance flake, int layer, SnowUniforms uniforms)
    {
        var u = uniforms;
        var w = u.viewSize.x + 2 * u.margin.x;
        var h = u.viewSize.y + 2 * u.margin.y;
        var fall = (flake.a.y * h + u.fallOffset[layer] * flake.a.w) % h;
        var y = u.viewSize.y + u.margin.y - fall;
        var sway = u.swayScale * flake.b.x * MathF.Sin(flake.b.y * u.swayTime + flake.b.z);
        var x = (flake.a.x * w + u.windOffset[layer] * flake.a.w + sway) % w;
        if (x < 0) x += w;
        return new Float2(x - u.margin.x, y);
    }
}
