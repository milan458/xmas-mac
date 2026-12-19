// Swift SIMD stand-ins. Plain fields so `v.x += 1` works as in Swift.
using System.Runtime.InteropServices;

namespace CozyKit;



/// Stands in for Swift's `SIMD2<Double>`. Fields keep Swift's lane names, and the layout is 2 packed `double`s,
/// so it can go straight into a GPU buffer.
[StructLayout(LayoutKind.Sequential)]
public struct Double2 : IEquatable<Double2>
{
    public double x;
    public double y;

    public Double2(double x, double y) { this.x = x; this.y = y; }
    /// Swift's `init(repeating:)`.
    public static Double2 repeating(double v) => new(v, v);
    public static Double2 zero => default;
    public static Double2 one => repeating(1);

    public static Double2 operator +(Double2 a, Double2 b) => new(a.x + b.x, a.y + b.y);
    public static Double2 operator +(Double2 a, double s) => new(a.x + s, a.y + s);
    public static Double2 operator +(double s, Double2 a) => new(s + a.x, s + a.y);
    public static Double2 operator -(Double2 a, Double2 b) => new(a.x - b.x, a.y - b.y);
    public static Double2 operator -(Double2 a, double s) => new(a.x - s, a.y - s);
    public static Double2 operator -(double s, Double2 a) => new(s - a.x, s - a.y);
    public static Double2 operator *(Double2 a, Double2 b) => new(a.x * b.x, a.y * b.y);
    public static Double2 operator *(Double2 a, double s) => new(a.x * s, a.y * s);
    public static Double2 operator *(double s, Double2 a) => new(s * a.x, s * a.y);
    public static Double2 operator /(Double2 a, Double2 b) => new(a.x / b.x, a.y / b.y);
    public static Double2 operator /(Double2 a, double s) => new(a.x / s, a.y / s);
    public static Double2 operator /(double s, Double2 a) => new(s / a.x, s / a.y);
    public static Double2 operator -(Double2 a) => new(-a.x, -a.y);
    public static bool operator ==(Double2 a, Double2 b) => a.x == b.x && a.y == b.y;
    public static bool operator !=(Double2 a, Double2 b) => !(a == b);
    public bool Equals(Double2 o) => this == o;
    public override bool Equals(object? o) => o is Double2 v && this == v;
    public override int GetHashCode() => HashCode.Combine(x, y);
    public override string ToString() => $"SIMD2({x}, {y})";

    /// Swift's `.sum()`.
    public double sum() => x + y;
    public double this[int i]
    {
        get => i switch { 0 => x, 1 => y, _ => throw new IndexOutOfRangeException() };
        set { switch (i) { case 0: x = value; break; case 1: y = value; break; default: throw new IndexOutOfRangeException(); } }
    }
    /// Swift's `pointwiseMin` / `pointwiseMax`.
    public static Double2 pointwiseMin(Double2 a, Double2 b) => new(Math.Min(a.x, b.x), Math.Min(a.y, b.y));
    public static Double2 pointwiseMax(Double2 a, Double2 b) => new(Math.Max(a.x, b.x), Math.Max(a.y, b.y));
    /// The length (simd `length`).
    public double length() => Math.Sqrt(x * x + y * y);
    public double lengthSquared() => x * x + y * y;
    public static double dot(Double2 a, Double2 b) => a.x * b.x + a.y * b.y;
    public static double distance(Double2 a, Double2 b) => (a - b).length();
    public Double2 normalized() { var l = length(); return this / l; }
}

/// Stands in for Swift's `SIMD3<Double>`. Fields keep Swift's lane names, and the layout is 3 packed `double`s,
/// so it can go straight into a GPU buffer.
[StructLayout(LayoutKind.Sequential)]
public struct Double3 : IEquatable<Double3>
{
    public double x;
    public double y;
    public double z;

    public Double3(double x, double y, double z) { this.x = x; this.y = y; this.z = z; }
    /// Swift's `init(repeating:)`.
    public static Double3 repeating(double v) => new(v, v, v);
    public static Double3 zero => default;
    public static Double3 one => repeating(1);

    public static Double3 operator +(Double3 a, Double3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
    public static Double3 operator +(Double3 a, double s) => new(a.x + s, a.y + s, a.z + s);
    public static Double3 operator +(double s, Double3 a) => new(s + a.x, s + a.y, s + a.z);
    public static Double3 operator -(Double3 a, Double3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
    public static Double3 operator -(Double3 a, double s) => new(a.x - s, a.y - s, a.z - s);
    public static Double3 operator -(double s, Double3 a) => new(s - a.x, s - a.y, s - a.z);
    public static Double3 operator *(Double3 a, Double3 b) => new(a.x * b.x, a.y * b.y, a.z * b.z);
    public static Double3 operator *(Double3 a, double s) => new(a.x * s, a.y * s, a.z * s);
    public static Double3 operator *(double s, Double3 a) => new(s * a.x, s * a.y, s * a.z);
    public static Double3 operator /(Double3 a, Double3 b) => new(a.x / b.x, a.y / b.y, a.z / b.z);
    public static Double3 operator /(Double3 a, double s) => new(a.x / s, a.y / s, a.z / s);
    public static Double3 operator /(double s, Double3 a) => new(s / a.x, s / a.y, s / a.z);
    public static Double3 operator -(Double3 a) => new(-a.x, -a.y, -a.z);
    public static bool operator ==(Double3 a, Double3 b) => a.x == b.x && a.y == b.y && a.z == b.z;
    public static bool operator !=(Double3 a, Double3 b) => !(a == b);
    public bool Equals(Double3 o) => this == o;
    public override bool Equals(object? o) => o is Double3 v && this == v;
    public override int GetHashCode() => HashCode.Combine(x, y, z);
    public override string ToString() => $"SIMD3({x}, {y}, {z})";

    /// Swift's `.sum()`.
    public double sum() => x + y + z;
    public double this[int i]
    {
        get => i switch { 0 => x, 1 => y, 2 => z, _ => throw new IndexOutOfRangeException() };
        set { switch (i) { case 0: x = value; break; case 1: y = value; break; case 2: z = value; break; default: throw new IndexOutOfRangeException(); } }
    }
    /// Swift's `pointwiseMin` / `pointwiseMax`.
    public static Double3 pointwiseMin(Double3 a, Double3 b) => new(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Min(a.z, b.z));
    public static Double3 pointwiseMax(Double3 a, Double3 b) => new(Math.Max(a.x, b.x), Math.Max(a.y, b.y), Math.Max(a.z, b.z));
    /// The length (simd `length`).
    public double length() => Math.Sqrt(x * x + y * y + z * z);
    public double lengthSquared() => x * x + y * y + z * z;
    public static double dot(Double3 a, Double3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
    public static double distance(Double3 a, Double3 b) => (a - b).length();
    public Double3 normalized() { var l = length(); return this / l; }
}

/// Stands in for Swift's `SIMD4<Double>`. Fields keep Swift's lane names, and the layout is 4 packed `double`s,
/// so it can go straight into a GPU buffer.
[StructLayout(LayoutKind.Sequential)]
public struct Double4 : IEquatable<Double4>
{
    public double x;
    public double y;
    public double z;
    public double w;

    public Double4(double x, double y, double z, double w) { this.x = x; this.y = y; this.z = z; this.w = w; }
    /// Swift's `init(repeating:)`.
    public static Double4 repeating(double v) => new(v, v, v, v);
    public static Double4 zero => default;
    public static Double4 one => repeating(1);

    public static Double4 operator +(Double4 a, Double4 b) => new(a.x + b.x, a.y + b.y, a.z + b.z, a.w + b.w);
    public static Double4 operator +(Double4 a, double s) => new(a.x + s, a.y + s, a.z + s, a.w + s);
    public static Double4 operator +(double s, Double4 a) => new(s + a.x, s + a.y, s + a.z, s + a.w);
    public static Double4 operator -(Double4 a, Double4 b) => new(a.x - b.x, a.y - b.y, a.z - b.z, a.w - b.w);
    public static Double4 operator -(Double4 a, double s) => new(a.x - s, a.y - s, a.z - s, a.w - s);
    public static Double4 operator -(double s, Double4 a) => new(s - a.x, s - a.y, s - a.z, s - a.w);
    public static Double4 operator *(Double4 a, Double4 b) => new(a.x * b.x, a.y * b.y, a.z * b.z, a.w * b.w);
    public static Double4 operator *(Double4 a, double s) => new(a.x * s, a.y * s, a.z * s, a.w * s);
    public static Double4 operator *(double s, Double4 a) => new(s * a.x, s * a.y, s * a.z, s * a.w);
    public static Double4 operator /(Double4 a, Double4 b) => new(a.x / b.x, a.y / b.y, a.z / b.z, a.w / b.w);
    public static Double4 operator /(Double4 a, double s) => new(a.x / s, a.y / s, a.z / s, a.w / s);
    public static Double4 operator /(double s, Double4 a) => new(s / a.x, s / a.y, s / a.z, s / a.w);
    public static Double4 operator -(Double4 a) => new(-a.x, -a.y, -a.z, -a.w);
    public static bool operator ==(Double4 a, Double4 b) => a.x == b.x && a.y == b.y && a.z == b.z && a.w == b.w;
    public static bool operator !=(Double4 a, Double4 b) => !(a == b);
    public bool Equals(Double4 o) => this == o;
    public override bool Equals(object? o) => o is Double4 v && this == v;
    public override int GetHashCode() => HashCode.Combine(x, y, z, w);
    public override string ToString() => $"SIMD4({x}, {y}, {z}, {w})";

    /// Swift's `.sum()`.
    public double sum() => x + y + z + w;
    public double this[int i]
    {
        get => i switch { 0 => x, 1 => y, 2 => z, 3 => w, _ => throw new IndexOutOfRangeException() };
        set { switch (i) { case 0: x = value; break; case 1: y = value; break; case 2: z = value; break; case 3: w = value; break; default: throw new IndexOutOfRangeException(); } }
    }
    /// Swift's `pointwiseMin` / `pointwiseMax`.
    public static Double4 pointwiseMin(Double4 a, Double4 b) => new(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Min(a.z, b.z), Math.Min(a.w, b.w));
    public static Double4 pointwiseMax(Double4 a, Double4 b) => new(Math.Max(a.x, b.x), Math.Max(a.y, b.y), Math.Max(a.z, b.z), Math.Max(a.w, b.w));
    /// The length (simd `length`).
    public double length() => Math.Sqrt(x * x + y * y + z * z + w * w);
    public double lengthSquared() => x * x + y * y + z * z + w * w;
    public static double dot(Double4 a, Double4 b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;
    public static double distance(Double4 a, Double4 b) => (a - b).length();
    public Double4 normalized() { var l = length(); return this / l; }
}

/// Stands in for Swift's `SIMD2<Float>`. Fields keep Swift's lane names, and the layout is 2 packed `float`s,
/// so it can go straight into a GPU buffer.
[StructLayout(LayoutKind.Sequential)]
public struct Float2 : IEquatable<Float2>
{
    public float x;
    public float y;

    public Float2(float x, float y) { this.x = x; this.y = y; }
    /// Swift's `init(repeating:)`.
    public static Float2 repeating(float v) => new(v, v);
    public static Float2 zero => default;
    public static Float2 one => repeating(1);

    public static Float2 operator +(Float2 a, Float2 b) => new(a.x + b.x, a.y + b.y);
    public static Float2 operator +(Float2 a, float s) => new(a.x + s, a.y + s);
    public static Float2 operator +(float s, Float2 a) => new(s + a.x, s + a.y);
    public static Float2 operator -(Float2 a, Float2 b) => new(a.x - b.x, a.y - b.y);
    public static Float2 operator -(Float2 a, float s) => new(a.x - s, a.y - s);
    public static Float2 operator -(float s, Float2 a) => new(s - a.x, s - a.y);
    public static Float2 operator *(Float2 a, Float2 b) => new(a.x * b.x, a.y * b.y);
    public static Float2 operator *(Float2 a, float s) => new(a.x * s, a.y * s);
    public static Float2 operator *(float s, Float2 a) => new(s * a.x, s * a.y);
    public static Float2 operator /(Float2 a, Float2 b) => new(a.x / b.x, a.y / b.y);
    public static Float2 operator /(Float2 a, float s) => new(a.x / s, a.y / s);
    public static Float2 operator /(float s, Float2 a) => new(s / a.x, s / a.y);
    public static Float2 operator -(Float2 a) => new(-a.x, -a.y);
    public static bool operator ==(Float2 a, Float2 b) => a.x == b.x && a.y == b.y;
    public static bool operator !=(Float2 a, Float2 b) => !(a == b);
    public bool Equals(Float2 o) => this == o;
    public override bool Equals(object? o) => o is Float2 v && this == v;
    public override int GetHashCode() => HashCode.Combine(x, y);
    public override string ToString() => $"SIMD2({x}, {y})";

    /// Swift's `.sum()`.
    public float sum() => x + y;
    public float this[int i]
    {
        get => i switch { 0 => x, 1 => y, _ => throw new IndexOutOfRangeException() };
        set { switch (i) { case 0: x = value; break; case 1: y = value; break; default: throw new IndexOutOfRangeException(); } }
    }
    /// Swift's `pointwiseMin` / `pointwiseMax`.
    public static Float2 pointwiseMin(Float2 a, Float2 b) => new(Math.Min(a.x, b.x), Math.Min(a.y, b.y));
    public static Float2 pointwiseMax(Float2 a, Float2 b) => new(Math.Max(a.x, b.x), Math.Max(a.y, b.y));
    /// The length (simd `length`).
    public float length() => MathF.Sqrt(x * x + y * y);
    public float lengthSquared() => x * x + y * y;
    public static float dot(Float2 a, Float2 b) => a.x * b.x + a.y * b.y;
    public static float distance(Float2 a, Float2 b) => (a - b).length();
    public Float2 normalized() { var l = length(); return this / l; }
}

/// Stands in for Swift's `SIMD3<Float>`. Fields keep Swift's lane names, and the layout is 3 packed `float`s,
/// so it can go straight into a GPU buffer.
[StructLayout(LayoutKind.Sequential)]
public struct Float3 : IEquatable<Float3>
{
    public float x;
    public float y;
    public float z;

    public Float3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
    /// Swift's `init(repeating:)`.
    public static Float3 repeating(float v) => new(v, v, v);
    public static Float3 zero => default;
    public static Float3 one => repeating(1);

    public static Float3 operator +(Float3 a, Float3 b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
    public static Float3 operator +(Float3 a, float s) => new(a.x + s, a.y + s, a.z + s);
    public static Float3 operator +(float s, Float3 a) => new(s + a.x, s + a.y, s + a.z);
    public static Float3 operator -(Float3 a, Float3 b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
    public static Float3 operator -(Float3 a, float s) => new(a.x - s, a.y - s, a.z - s);
    public static Float3 operator -(float s, Float3 a) => new(s - a.x, s - a.y, s - a.z);
    public static Float3 operator *(Float3 a, Float3 b) => new(a.x * b.x, a.y * b.y, a.z * b.z);
    public static Float3 operator *(Float3 a, float s) => new(a.x * s, a.y * s, a.z * s);
    public static Float3 operator *(float s, Float3 a) => new(s * a.x, s * a.y, s * a.z);
    public static Float3 operator /(Float3 a, Float3 b) => new(a.x / b.x, a.y / b.y, a.z / b.z);
    public static Float3 operator /(Float3 a, float s) => new(a.x / s, a.y / s, a.z / s);
    public static Float3 operator /(float s, Float3 a) => new(s / a.x, s / a.y, s / a.z);
    public static Float3 operator -(Float3 a) => new(-a.x, -a.y, -a.z);
    public static bool operator ==(Float3 a, Float3 b) => a.x == b.x && a.y == b.y && a.z == b.z;
    public static bool operator !=(Float3 a, Float3 b) => !(a == b);
    public bool Equals(Float3 o) => this == o;
    public override bool Equals(object? o) => o is Float3 v && this == v;
    public override int GetHashCode() => HashCode.Combine(x, y, z);
    public override string ToString() => $"SIMD3({x}, {y}, {z})";

    /// Swift's `.sum()`.
    public float sum() => x + y + z;
    public float this[int i]
    {
        get => i switch { 0 => x, 1 => y, 2 => z, _ => throw new IndexOutOfRangeException() };
        set { switch (i) { case 0: x = value; break; case 1: y = value; break; case 2: z = value; break; default: throw new IndexOutOfRangeException(); } }
    }
    /// Swift's `pointwiseMin` / `pointwiseMax`.
    public static Float3 pointwiseMin(Float3 a, Float3 b) => new(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Min(a.z, b.z));
    public static Float3 pointwiseMax(Float3 a, Float3 b) => new(Math.Max(a.x, b.x), Math.Max(a.y, b.y), Math.Max(a.z, b.z));
    /// The length (simd `length`).
    public float length() => MathF.Sqrt(x * x + y * y + z * z);
    public float lengthSquared() => x * x + y * y + z * z;
    public static float dot(Float3 a, Float3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
    public static float distance(Float3 a, Float3 b) => (a - b).length();
    public Float3 normalized() { var l = length(); return this / l; }
}

/// Stands in for Swift's `SIMD4<Float>`. Fields keep Swift's lane names, and the layout is 4 packed `float`s,
/// so it can go straight into a GPU buffer.
[StructLayout(LayoutKind.Sequential)]
public struct Float4 : IEquatable<Float4>
{
    public float x;
    public float y;
    public float z;
    public float w;

    public Float4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
    /// Swift's `init(repeating:)`.
    public static Float4 repeating(float v) => new(v, v, v, v);
    public static Float4 zero => default;
    public static Float4 one => repeating(1);

    public static Float4 operator +(Float4 a, Float4 b) => new(a.x + b.x, a.y + b.y, a.z + b.z, a.w + b.w);
    public static Float4 operator +(Float4 a, float s) => new(a.x + s, a.y + s, a.z + s, a.w + s);
    public static Float4 operator +(float s, Float4 a) => new(s + a.x, s + a.y, s + a.z, s + a.w);
    public static Float4 operator -(Float4 a, Float4 b) => new(a.x - b.x, a.y - b.y, a.z - b.z, a.w - b.w);
    public static Float4 operator -(Float4 a, float s) => new(a.x - s, a.y - s, a.z - s, a.w - s);
    public static Float4 operator -(float s, Float4 a) => new(s - a.x, s - a.y, s - a.z, s - a.w);
    public static Float4 operator *(Float4 a, Float4 b) => new(a.x * b.x, a.y * b.y, a.z * b.z, a.w * b.w);
    public static Float4 operator *(Float4 a, float s) => new(a.x * s, a.y * s, a.z * s, a.w * s);
    public static Float4 operator *(float s, Float4 a) => new(s * a.x, s * a.y, s * a.z, s * a.w);
    public static Float4 operator /(Float4 a, Float4 b) => new(a.x / b.x, a.y / b.y, a.z / b.z, a.w / b.w);
    public static Float4 operator /(Float4 a, float s) => new(a.x / s, a.y / s, a.z / s, a.w / s);
    public static Float4 operator /(float s, Float4 a) => new(s / a.x, s / a.y, s / a.z, s / a.w);
    public static Float4 operator -(Float4 a) => new(-a.x, -a.y, -a.z, -a.w);
    public static bool operator ==(Float4 a, Float4 b) => a.x == b.x && a.y == b.y && a.z == b.z && a.w == b.w;
    public static bool operator !=(Float4 a, Float4 b) => !(a == b);
    public bool Equals(Float4 o) => this == o;
    public override bool Equals(object? o) => o is Float4 v && this == v;
    public override int GetHashCode() => HashCode.Combine(x, y, z, w);
    public override string ToString() => $"SIMD4({x}, {y}, {z}, {w})";

    /// Swift's `.sum()`.
    public float sum() => x + y + z + w;
    public float this[int i]
    {
        get => i switch { 0 => x, 1 => y, 2 => z, 3 => w, _ => throw new IndexOutOfRangeException() };
        set { switch (i) { case 0: x = value; break; case 1: y = value; break; case 2: z = value; break; case 3: w = value; break; default: throw new IndexOutOfRangeException(); } }
    }
    /// Swift's `pointwiseMin` / `pointwiseMax`.
    public static Float4 pointwiseMin(Float4 a, Float4 b) => new(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Min(a.z, b.z), Math.Min(a.w, b.w));
    public static Float4 pointwiseMax(Float4 a, Float4 b) => new(Math.Max(a.x, b.x), Math.Max(a.y, b.y), Math.Max(a.z, b.z), Math.Max(a.w, b.w));
    /// The length (simd `length`).
    public float length() => MathF.Sqrt(x * x + y * y + z * z + w * w);
    public float lengthSquared() => x * x + y * y + z * z + w * w;
    public static float dot(Float4 a, Float4 b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;
    public static float distance(Float4 a, Float4 b) => (a - b).length();
    public Float4 normalized() { var l = length(); return this / l; }
}

/// Stands in for Swift's `SIMD2<Int>`. Fields keep Swift's lane names, and the layout is 2 packed `int`s,
/// so it can go straight into a GPU buffer.
[StructLayout(LayoutKind.Sequential)]
public struct Int2 : IEquatable<Int2>
{
    public int x;
    public int y;

    public Int2(int x, int y) { this.x = x; this.y = y; }
    /// Swift's `init(repeating:)`.
    public static Int2 repeating(int v) => new(v, v);
    public static Int2 zero => default;
    public static Int2 one => repeating(1);

    public static Int2 operator +(Int2 a, Int2 b) => new(a.x + b.x, a.y + b.y);
    public static Int2 operator +(Int2 a, int s) => new(a.x + s, a.y + s);
    public static Int2 operator +(int s, Int2 a) => new(s + a.x, s + a.y);
    public static Int2 operator -(Int2 a, Int2 b) => new(a.x - b.x, a.y - b.y);
    public static Int2 operator -(Int2 a, int s) => new(a.x - s, a.y - s);
    public static Int2 operator -(int s, Int2 a) => new(s - a.x, s - a.y);
    public static Int2 operator *(Int2 a, Int2 b) => new(a.x * b.x, a.y * b.y);
    public static Int2 operator *(Int2 a, int s) => new(a.x * s, a.y * s);
    public static Int2 operator *(int s, Int2 a) => new(s * a.x, s * a.y);
    public static Int2 operator /(Int2 a, Int2 b) => new(a.x / b.x, a.y / b.y);
    public static Int2 operator /(Int2 a, int s) => new(a.x / s, a.y / s);
    public static Int2 operator /(int s, Int2 a) => new(s / a.x, s / a.y);
    public static Int2 operator -(Int2 a) => new(-a.x, -a.y);
    public static bool operator ==(Int2 a, Int2 b) => a.x == b.x && a.y == b.y;
    public static bool operator !=(Int2 a, Int2 b) => !(a == b);
    public bool Equals(Int2 o) => this == o;
    public override bool Equals(object? o) => o is Int2 v && this == v;
    public override int GetHashCode() => HashCode.Combine(x, y);
    public override string ToString() => $"SIMD2({x}, {y})";

    /// Swift's `.sum()`.
    public int sum() => x + y;
    public int this[int i]
    {
        get => i switch { 0 => x, 1 => y, _ => throw new IndexOutOfRangeException() };
        set { switch (i) { case 0: x = value; break; case 1: y = value; break; default: throw new IndexOutOfRangeException(); } }
    }
    /// Swift's `pointwiseMin` / `pointwiseMax`.
    public static Int2 pointwiseMin(Int2 a, Int2 b) => new(Math.Min(a.x, b.x), Math.Min(a.y, b.y));
    public static Int2 pointwiseMax(Int2 a, Int2 b) => new(Math.Max(a.x, b.x), Math.Max(a.y, b.y));
}

/// Lane-wise conversions, as Swift's `SIMD2<Float>(doubles)` and `SIMD2<Double>(floats)`.
public static class SimdConversions
{
    public static Float2 toFloat(this Double2 v) => new((float)v.x, (float)v.y);
    public static Double2 toDouble(this Float2 v) => new(v.x, v.y);
    public static Float4 toFloat(this Double4 v) => new((float)v.x, (float)v.y, (float)v.z, (float)v.w);
    public static Double4 toDouble(this Float4 v) => new(v.x, v.y, v.z, v.w);
    public static Float3 toFloat(this Double3 v) => new((float)v.x, (float)v.y, (float)v.z);
    public static Double2 toDouble(this Int2 v) => new(v.x, v.y);
}
