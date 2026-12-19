// Twin of Sources/CozyKit/LightString.swift
namespace CozyKit;

/// String lights hung along the top of a window: a sagging wire between hooks, with bulbs hanging
/// off it. Positions are relative to the window's top-left corner (y up, so the wire is at y < 0).
/// Equality compares the lists by value, as Swift's `Equatable` does.
public struct LightString : IEquatable<LightString>
{
    /// `colour`: index into `LightString.palette`. `tilt`: slight tilt, radians.
    public record struct Bulb(Float2 position, int colour, float seed, float tilt);

    public List<Float2> wire;
    public List<Bulb> bulbs;

    public LightString(List<Float2> wire, List<Bulb> bulbs)
    {
        this.wire = wire;
        this.bulbs = bulbs;
    }

    /// Classic multicolour set: red, green, blue, amber, warm white (linear-ish RGB).
    public static readonly List<Float3> palette = [
        new(1.0f, 0.16f, 0.12f),
        new(0.2f, 0.9f, 0.35f),
        new(0.25f, 0.45f, 1.0f),
        new(1.0f, 0.62f, 0.12f),
        new(1.0f, 0.86f, 0.6f),
    ];

    public static readonly float hookInset = 14;
    public static readonly float hookSpacing = 110;
    public static readonly float wireDrop = 3;
    public static readonly float sag = 7;
    public static readonly float bulbSpacing = 24;
    public static readonly float bulbDrop = 5;

    /// Lights for a window `width` points wide. The same `seed` gives the same colours and tilts.
    public static LightString make(float width, ulong seed)
    {
        if (!(width > hookInset * 2 + 20)) return new LightString(wire: new(), bulbs: new());
        var span = width - hookInset * 2;
        var spans = Math.Max(1, (int)(span / hookSpacing).rounded());
        var wire = new List<Float2>();
        for (int i = 0; i < spans; i++)
        {
            var x0 = hookInset + span * (float)i / (float)spans;
            var x1 = hookInset + span * (float)(i + 1) / (float)spans;
            var points = Catenary.points(from: new Float2(x0, -wireDrop), to: new Float2(x1, -wireDrop), sag: sag, count: 10);
            wire.AddRange(i == 0 ? points : points.Skip(1));
        }

        // Walk the wire and hang a bulb every `bulbSpacing` points of length.
        var rng = new SplitMix64(seed);
        var bulbs = new List<Bulb>();
        float carried = bulbSpacing / 2;
        var colour = SwiftRandom.random(R.halfOpen(0, palette.Count), ref rng);
        for (int i = 1; i < wire.Count; i++)
        {
            Float2 a = wire[i - 1], b = wire[i];
            var d = b - a;
            var length = MathF.Sqrt(d.x * d.x + d.y * d.y);
            var along = bulbSpacing - carried;
            while (along <= length)
            {
                var p = a + d * (along / length);
                colour = (colour + 1 + (SwiftRandom.random(R.halfOpen(0, 4), ref rng) == 0 ? 1 : 0)) % palette.Count;
                var bulbSeed = SwiftRandom.random(R.halfOpen(0f, 1f), ref rng);
                var tilt = SwiftRandom.random(R.closed(-0.28f, 0.28f), ref rng);
                bulbs.Add(new Bulb(position: new Float2(p.x, p.y - bulbDrop), colour: colour, seed: bulbSeed, tilt: tilt));
                along += bulbSpacing;
            }
            carried = length - (along - bulbSpacing);
        }
        return new LightString(wire: wire, bulbs: bulbs);
    }

    public bool Equals(LightString other) => wire.SequenceEqual(other.wire) && bulbs.SequenceEqual(other.bulbs);
    public override bool Equals(object? obj) => obj is LightString other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(wire.Count, bulbs.Count);
    public static bool operator ==(LightString a, LightString b) => a.Equals(b);
    public static bool operator !=(LightString a, LightString b) => !a.Equals(b);
}
