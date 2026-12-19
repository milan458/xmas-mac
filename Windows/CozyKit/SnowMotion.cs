// Twin of Sources/CozyKit/SnowMotion.swift
namespace CozyKit;

/// Wind in points per second: a steady drift, slow swells and, in a storm, sudden gusts that blow
/// the snow sideways for a few seconds. Everything is a function of time, so every screen agrees.
public struct WindModel
{
    public double @base;
    public double gust;
    /// Peak sideways speed of a full-strength gust in a full storm.
    public double burstSpeed;

    public WindModel(double @base = 8, double gust = 18, double burstSpeed = 420)
    {
        this.@base = @base;
        this.gust = gust;
        this.burstSpeed = burstSpeed;
    }

    public WindModel() : this(8, 18, 420) { }

    /// - Parameters:
    ///   - gustScale: 1 normally, lower for Reduce Motion.
    ///   - storm: 0 (calm) to 1 (blizzard). Strengthens the drift and brings in gusts.
    public readonly double velocity(double t, double gustScale = 1, double storm = 0)
    {
        var g = 0.6 * Math.Sin(t * 0.11 + 0.3) + 0.3 * Math.Sin(t * 0.23 + 1.7) + 0.1 * Math.Sin(t * 0.71 + 4.1);
        var steady = @base * (1 + 3 * storm) + gust * gustScale * (1 + storm) * g;
        return steady + storm * gustScale * burstSpeed * burst(t, storm);
    }

    /// Slot length for gusts; at most one gust starts in each slot.
    internal const double gustSlot = 9;

    /// How hard a gust is blowing at `t`, 0...1: a quick rise, a few seconds of hold, a slow fade.
    /// The stronger the storm, the more slots have a gust.
    public readonly double burst(double t, double storm)
    {
        if (!(storm > 0)) return 0;
        var slot = gustSlot;
        var index = Math.Floor(t / slot);
        var level = 0.0;
        // A gust can run past the end of its slot, so look at the previous slot too.
        foreach (var k in new[] { index - 1, index })
        {
            if (!(noise(k, 1) < 0.35 + 0.5 * storm)) continue;
            var start = k * slot + noise(k, 2) * slot * 0.5;
            var hold = 2 + noise(k, 3) * 3.5;
            var strength = 0.55 + 0.45 * noise(k, 4);
            var x = t - start;
            if (!(x >= 0)) continue;
            var rise = smoothstep(0, 0.8, x);
            var fade = 1 - smoothstep(hold, hold + 2.5, x);
            level = Math.Max(level, rise * fade * strength);
        }
        return level;
    }

    /// A blizzard from the snowfall slider: nothing below Heavy, full at the top of Blizzard.
    public static double storm(double intensity) => smoothstep(0.6, 0.95, intensity);

    /// Storm from a forecast wind speed in metres per second: a breeze is calm, 15 m/s and up is a gale.
    /// Swift spells it `storm(windSpeed:)`; C# can't overload on the label alone.
    public static double stormFromWindSpeed(double windSpeed) => smoothstep(6, 15, windSpeed);

    internal static double smoothstep(double a, double b, double x)
    {
        var t = Math.Min(Math.Max((x - a) / (b - a), 0), 1);
        return t * t * (3 - 2 * t);
    }

    /// Repeatable 0..<1 value for a slot and a channel.
    internal static double noise(double k, double channel)
    {
        var v = Math.Sin(k * 127.1 + channel * 311.7) * 43758.5453;
        return v - Math.Floor(v);
    }
}

/// CPU-side integrator for the falling snow. It accumulates per-layer fall and drift distances, so
/// changing speed or wind changes the rate, never the position: nothing jumps when a setting moves.
public struct SnowMotion
{
    public Double4 fall { get; private set; }
    public Double4 drift { get; private set; }
    public double swayTime { get; private set; }
    /// Seconds of simulated time (drives the wind).
    public double clock { get; private set; }

    public SnowMotion() { }

    /// - Parameters:
    ///   - wrapSize: the wrap area (screen plus both margins) in points.
    public void advance(double dt, double speedMultiplier, double windVelocity,
                        IReadOnlyList<SnowLayerSpec> layers, Double2 wrapSize)
    {
        if (!(dt > 0)) return;
        clock += dt;
        var wrapX = wrapSize.x * SnowMath.wrapCycles;
        var wrapY = wrapSize.y * SnowMath.wrapCycles;
        var f = fall;
        var d = drift;
        for (int i = 0; i < layers.Count && i < 4; i++)
        {
            var layer = layers[i];
            f[i] = (f[i] + layer.fallSpeed * speedMultiplier * dt) % wrapY;
            d[i] = (d[i] + windVelocity * layer.windParallax * dt) % wrapX;
        }
        fall = f;
        drift = d;
        swayTime = (swayTime + dt * speedMultiplier) % SnowMath.swayPeriod;
    }

    public readonly SnowUniforms uniforms(Float2 viewSize, float opacity, float swayScale,
                                          Float2? margin = null, bool rain = false)
    {
        var uniforms = new SnowUniforms(viewSize,
                                        margin ?? SnowPreset.margin,
                                        fall.toFloat(),
                                        drift.toFloat(),
                                        (float)swayTime,
                                        opacity,
                                        swayScale);
        uniforms.rain = rain ? 1 : 0;
        return uniforms;
    }
}
