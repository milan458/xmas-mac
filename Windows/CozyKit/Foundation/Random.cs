namespace CozyKit;

/// Swift's `RandomNumberGenerator`: 64 random bits at a time.
public interface IRandomNumberGenerator
{
    ulong next();
}

/// Swift's `SystemRandomNumberGenerator`, for the calls that pass no generator.
public struct SystemRandomNumberGenerator : IRandomNumberGenerator
{
    public ulong next()
    {
        Span<byte> b = stackalloc byte[8];
        Random.Shared.NextBytes(b);
        return BitConverter.ToUInt64(b);
    }
}

/// The seeded generator CozyKit uses everywhere (SnowField.swift). Same constants, same stream.
public struct SplitMix64 : IRandomNumberGenerator
{
    private ulong state;

    public SplitMix64(ulong seed) { state = seed; }

    public ulong next()
    {
        unchecked
        {
            state += 0x9E3779B97F4A7C15UL;
            var z = state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}

/// Swift's `a...b`.
public readonly record struct ClosedRange<T>(T lowerBound, T upperBound) where T : IComparable<T>
{
    public bool contains(T v) => v.CompareTo(lowerBound) >= 0 && v.CompareTo(upperBound) <= 0;
    /// `range.clamped(value)`: Swift spells it `min(max(v, lower), upper)`.
    public T clamp(T v) => v.CompareTo(lowerBound) < 0 ? lowerBound : v.CompareTo(upperBound) > 0 ? upperBound : v;
}

/// Swift's `a..<b`.
public readonly record struct HalfOpenRange<T>(T lowerBound, T upperBound) where T : IComparable<T>
{
    public bool contains(T v) => v.CompareTo(lowerBound) >= 0 && v.CompareTo(upperBound) < 0;
    public bool isEmpty => lowerBound.CompareTo(upperBound) >= 0;
}

/// Short constructors: `R.closed(1, 3)` for `1...3`, `R.halfOpen(0, 1)` for `0..<1`.
public static class R
{
    public static ClosedRange<T> closed<T>(T lower, T upper) where T : IComparable<T> => new(lower, upper);
    public static HalfOpenRange<T> halfOpen<T>(T lower, T upper) where T : IComparable<T> => new(lower, upper);
}

/// Swift's standard-library random algorithms, bit for bit, so a seed gives the same numbers on the Mac
/// and on Windows. `Double.random(in: 1...3, using: &rng)` is `SwiftRandom.random(R.closed(1.0, 3.0), ref rng)`.
/// Closed and half-open ranges draw differently in Swift, so keep the range kind the Swift used.
public static class SwiftRandom
{
    // RandomNumberGenerator.next(upperBound:) for UInt64: Lemire's method, as in the Swift stdlib.
    internal static ulong nextUpTo<G>(ref G g, ulong upperBound) where G : struct, IRandomNumberGenerator
    {
        var random = g.next();
        var high = Math.BigMul(random, upperBound, out var low);
        if (low < upperBound)
        {
            var t = (0UL - upperBound) % upperBound;
            while (low < t)
            {
                random = g.next();
                high = Math.BigMul(random, upperBound, out low);
            }
        }
        return high;
    }

    // The same for UInt32 (Float's significand), fed by the low 32 bits of next().
    internal static uint nextUpTo32<G>(ref G g, uint upperBound) where G : struct, IRandomNumberGenerator
    {
        uint random = unchecked((uint)g.next());
        ulong m = (ulong)random * upperBound;
        uint low = unchecked((uint)m);
        if (low < upperBound)
        {
            uint t = unchecked(0u - upperBound) % upperBound;
            while (low < t)
            {
                random = unchecked((uint)g.next());
                m = (ulong)random * upperBound;
                low = unchecked((uint)m);
            }
        }
        return (uint)(m >> 32);
    }

    // MARK: Double

    public static double random<G>(ClosedRange<double> r, ref G g) where G : struct, IRandomNumberGenerator
    {
        var delta = r.upperBound - r.lowerBound;
        const ulong maxSignificand = 1UL << 53;
        var rand = nextUpTo(ref g, maxSignificand + 1);
        if (rand == maxSignificand) return r.upperBound;
        var unit = rand * Math.Pow(2, -53);
        return delta * unit + r.lowerBound;
    }

    public static double random<G>(HalfOpenRange<double> r, ref G g) where G : struct, IRandomNumberGenerator
    {
        if (r.isEmpty) throw new ArgumentException("Can't get random value with an empty range");
        while (true)
        {
            var delta = r.upperBound - r.lowerBound;
            var rand = g.next() & ((1UL << 53) - 1); // Swift masks here: the bound is a power of two
            var unit = rand * Math.Pow(2, -53);
            var value = delta * unit + r.lowerBound;
            if (value != r.upperBound) return value;
        }
    }

    // MARK: Float

    public static float random<G>(ClosedRange<float> r, ref G g) where G : struct, IRandomNumberGenerator
    {
        var delta = r.upperBound - r.lowerBound;
        const uint maxSignificand = 1u << 24;
        var rand = nextUpTo32(ref g, maxSignificand + 1);
        if (rand == maxSignificand) return r.upperBound;
        var unit = rand * MathF.Pow(2, -24);
        return delta * unit + r.lowerBound;
    }

    public static float random<G>(HalfOpenRange<float> r, ref G g) where G : struct, IRandomNumberGenerator
    {
        if (r.isEmpty) throw new ArgumentException("Can't get random value with an empty range");
        while (true)
        {
            var delta = r.upperBound - r.lowerBound;
            var rand = unchecked((uint)g.next()) & ((1u << 24) - 1);
            var unit = rand * MathF.Pow(2, -24);
            var value = delta * unit + r.lowerBound;
            if (value != r.upperBound) return value;
        }
    }

    // MARK: Integers (Swift Int is 64-bit; the draw is the same for any value that fits in int)

    public static long random<G>(ClosedRange<long> r, ref G g) where G : struct, IRandomNumberGenerator
    {
        var delta = unchecked((ulong)(r.upperBound - r.lowerBound));
        if (delta == ulong.MaxValue) return unchecked((long)g.next());
        return unchecked(r.lowerBound + (long)nextUpTo(ref g, delta + 1));
    }

    public static long random<G>(HalfOpenRange<long> r, ref G g) where G : struct, IRandomNumberGenerator
    {
        if (r.isEmpty) throw new ArgumentException("Can't get random value with an empty range");
        var delta = unchecked((ulong)(r.upperBound - r.lowerBound));
        return unchecked(r.lowerBound + (long)nextUpTo(ref g, delta));
    }

    public static int random<G>(ClosedRange<int> r, ref G g) where G : struct, IRandomNumberGenerator
        => (int)random(new ClosedRange<long>(r.lowerBound, r.upperBound), ref g);

    public static int random<G>(HalfOpenRange<int> r, ref G g) where G : struct, IRandomNumberGenerator
        => (int)random(new HalfOpenRange<long>(r.lowerBound, r.upperBound), ref g);

    public static ulong random<G>(ClosedRange<ulong> r, ref G g) where G : struct, IRandomNumberGenerator
    {
        var delta = r.upperBound - r.lowerBound;
        if (delta == ulong.MaxValue) return g.next();
        return r.lowerBound + nextUpTo(ref g, delta + 1);
    }

    public static ulong random<G>(HalfOpenRange<ulong> r, ref G g) where G : struct, IRandomNumberGenerator
    {
        if (r.isEmpty) throw new ArgumentException("Can't get random value with an empty range");
        return r.lowerBound + nextUpTo(ref g, r.upperBound - r.lowerBound);
    }

    /// `Bool.random(using:)`.
    public static bool randomBool<G>(ref G g) where G : struct, IRandomNumberGenerator => ((g.next() >> 17) & 1) == 0;

    /// `randomElement(using:)`. Swift returns nil for an empty list; this throws, so guard with `Count > 0`.
    public static T randomElement<T, G>(IReadOnlyList<T> list, ref G g) where G : struct, IRandomNumberGenerator
    {
        if (list.Count == 0) throw new InvalidOperationException("randomElement of an empty list");
        return list[random(R.halfOpen(0, list.Count), ref g)];
    }

    /// `shuffled(using:)`: Swift's Fisher–Yates, front to back.
    public static List<T> shuffled<T, G>(IEnumerable<T> items, ref G g) where G : struct, IRandomNumberGenerator
    {
        var a = items.ToList();
        int amount = a.Count, current = 0;
        while (amount > 1)
        {
            var j = current + random(R.halfOpen(0, amount), ref g);
            amount -= 1;
            (a[current], a[j]) = (a[j], a[current]);
            current += 1;
        }
        return a;
    }

    // MARK: Without a generator (Swift's SystemRandomNumberGenerator)

    public static double random(ClosedRange<double> r) { var g = new SystemRandomNumberGenerator(); return random(r, ref g); }
    public static double random(HalfOpenRange<double> r) { var g = new SystemRandomNumberGenerator(); return random(r, ref g); }
    public static float random(ClosedRange<float> r) { var g = new SystemRandomNumberGenerator(); return random(r, ref g); }
    public static float random(HalfOpenRange<float> r) { var g = new SystemRandomNumberGenerator(); return random(r, ref g); }
    public static int random(ClosedRange<int> r) { var g = new SystemRandomNumberGenerator(); return random(r, ref g); }
    public static int random(HalfOpenRange<int> r) { var g = new SystemRandomNumberGenerator(); return random(r, ref g); }
    public static ulong random(ClosedRange<ulong> r) { var g = new SystemRandomNumberGenerator(); return random(r, ref g); }
    public static bool randomBool() { var g = new SystemRandomNumberGenerator(); return randomBool(ref g); }
    public static T randomElement<T>(IReadOnlyList<T> list) { var g = new SystemRandomNumberGenerator(); return randomElement(list, ref g); }
    public static List<T> shuffled<T>(IEnumerable<T> items) { var g = new SystemRandomNumberGenerator(); return shuffled(items, ref g); }
}

/// Swift numeric idioms that differ from C#'s defaults.
public static class SwiftMath
{
    /// Swift's `.rounded()`: halves round away from zero (C#'s Math.Round rounds them to even).
    public static double rounded(this double v) => Math.Round(v, MidpointRounding.AwayFromZero);
    public static float rounded(this float v) => MathF.Round(v, MidpointRounding.AwayFromZero);
    /// Swift's `.truncatingRemainder(dividingBy:)`, which is C#'s `%` on doubles.
    public static double truncatingRemainder(this double v, double d) => v % d;
    public static float truncatingRemainder(this float v, float d) => v % d;
    /// `min(max(v, lo), hi)`.
    public static double clamp(double v, double lo, double hi) => Math.Min(Math.Max(v, lo), hi);
    public static float clamp(float v, float lo, float hi) => Math.Min(Math.Max(v, lo), hi);
    /// Swift's `Float.pi`, which is rounded toward zero: one bit below `MathF.PI`. Use it wherever the Swift
    /// says `Float.pi` (or `.pi` in Float context), or seeded draws and angles drift from the Mac.
    public static readonly float floatPi = BitConverter.Int32BitsToSingle(0x40490FDA);
    /// Swift's `Int(x)` on a double: truncates toward zero.
    public static int toInt(this double v) => (int)v;
}
