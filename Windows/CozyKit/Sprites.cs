// Twin of Sources/CozyKit/Sprites.swift
using System.Runtime.InteropServices;

namespace CozyKit;

/// One quad in the sprite pass. Layout must match `struct Sprite` in `SpriteShaderSource` (64 bytes).
[StructLayout(LayoutKind.Sequential)]
public record struct SpriteInstance
{
    /// Swift's `enum Mode: Float`. C# enums can't be Float, so `rawValue` gives the Float.
    public enum Mode
    {
        /// Premultiplied texture, tinted by `color.rgb`, faded by `color.a`.
        texture = 0,
        /// Soft elliptical contact shadow.
        shadow = 1,
        /// Soft radial light: brightens what is under it more than it covers it.
        glow = 2,
        /// Video on black: brightness becomes alpha (fire).
        lumaKey = 3,
        /// Shaded ball of snow lit from the upper left; `params.z` is the roll angle.
        snowBall = 4,
        /// Procedural flame, a placeholder until the real fire clip exists; `params.z` is a seed.
        flame = 5,
        /// Frost sheet with fern crystals; the bound texture is the scrape mask.
        frost = 6,
        /// Deep snow sheet with wavy edges; `params.z` is a seed, `params.w` the wavy-edge flags.
        snowSheet = 7,
        /// Solid soft disc in `color`.
        disc = 8,
        /// A wire or thin bar, soft along its width (rotate with the rotation parameter).
        line = 9,
    }

    /// Swift's `OptionSet`.
    [Flags]
    public enum WavyEdges
    {
        top = 1,
        left = 2,
        right = 4,
        bottom = 8,
    }

    /// Centre x, centre y, half width, half height (points, screen-local, y up).
    public Float4 rect;
    /// u0, v0, u1, v1 texture coordinates for the top-left and bottom-right corners.
    public Float4 uv;
    /// Tint (or colour) and opacity.
    public Float4 color;
    /// mode, rotation (radians, anticlockwise), p2, p3.
    public Float4 @params;

    /// `color` defaults to (1, 1, 1, 1) and `uv` to (0, 0, 1, 1), as in the Swift.
    public SpriteInstance(Float2 center, Float2 size, Mode mode,
                          Float4? color = null, Float4? uv = null,
                          float rotation = 0, float p2 = 0, float p3 = 0)
    {
        rect = new Float4(center.x, center.y, size.x / 2, size.y / 2);
        this.uv = uv ?? new Float4(0, 0, 1, 1);
        this.color = color ?? new Float4(1, 1, 1, 1);
        @params = new Float4(mode.rawValue, rotation, p2, p3);
    }

    public Float2 center
    {
        readonly get => new(rect.x, rect.y);
        set { rect.x = value.x; rect.y = value.y; }
    }

    /// Mirror the texture horizontally.
    public void flipX()
    {
        uv = new Float4(uv.z, uv.y, uv.x, uv.w);
    }

    /// A line from `a` to `b`, `width` points thick.
    public static SpriteInstance line(Float2 from, Float2 to, float width, Float4 color)
    {
        Float2 a = from, b = to;
        var d = b - a;
        var length = MathF.Sqrt(d.x * d.x + d.y * d.y);
        return new SpriteInstance(center: (a + b) / 2, size: new Float2(length + width * 0.5f, width), mode: Mode.line,
                                  color: color, rotation: MathF.Atan2(d.y, d.x));
    }
}

public static class SpriteInstanceModeExtensions
{
    extension(SpriteInstance.Mode mode)
    {
        public float rawValue => (float)(int)mode;
    }

    extension(SpriteInstance.WavyEdges edges)
    {
        public int rawValue => (int)edges;
    }
}

/// Twinkle for light bulbs: a slow shimmer with occasional dips, different for every seed.
public static class Twinkle
{
    public static float level(double time, float seed)
    {
        var s = (double)seed;
        var shimmer = 0.5 + 0.5 * Math.Sin(time * (1.3 + s * 1.7) + s * 40);
        // Every few seconds each bulb dips for a moment; dips are spread out by the seed.
        var cycle = (time * (0.17 + s * 0.11) + s * 7) % 1;
        var dip = cycle < 0.12 ? (0.5 - 0.5 * Math.Cos(cycle / 0.12 * 2 * Math.PI)) : 0;
        return (float)Math.Max(0.08, (0.65 + 0.35 * shimmer) * (1 - 0.9 * dip));
    }
}

/// Points along a sagging wire between two hooks (a parabola, close enough to a catenary).
public static class Catenary
{
    public static List<Float2> points(Float2 from, Float2 to, float sag, int count)
    {
        Float2 a = from, b = to;
        if (!(count >= 2)) return [a, b];
        var result = new List<Float2>(count);
        for (int i = 0; i < count; i++)
        {
            var t = (float)i / (float)(count - 1);
            var p = a + (b - a) * t;
            p.y -= sag * 4 * t * (1 - t);
            result.Add(p);
        }
        return result;
    }
}
