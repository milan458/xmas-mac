// Twin of Sources/CozyKit/ShaderTypes.swift
using System.Runtime.InteropServices;

namespace CozyKit;

/// Per-flake data uploaded once. Layout must match `struct Flake` in the snow shader.
[StructLayout(LayoutKind.Sequential)]
public record struct FlakeInstance
{
    /// x0 (0..1), y0 (0..1), diameter (pt), speed factor.
    public Float4 a;
    /// sway amplitude (pt), sway frequency (rad/s), sway phase, alpha.
    public Float4 b;

    public FlakeInstance(Float4 a, Float4 b)
    {
        this.a = a;
        this.b = b;
    }
}

/// Per-frame uniforms. Layout must match `struct SnowUniforms` in the snow shader (64 bytes).
[StructLayout(LayoutKind.Sequential)]
public record struct SnowUniforms
{
    public Float2 viewSize;
    public Float2 margin;
    /// Accumulated fall distance per layer, in points.
    public Float4 fallOffset;
    /// Accumulated wind drift per layer, in points.
    public Float4 windOffset;
    public float swayTime;
    /// Global fade, 0...1.
    public float opacity;
    /// Multiplier on sway amplitude (Reduce Motion lowers it).
    public float swayScale;
    /// 0 draws snowflakes, 1 draws rain streaks from the same instances.
    public float rain;

    public SnowUniforms(Float2 viewSize, Float2 margin, Float4 fallOffset,
                        Float4 windOffset, float swayTime, float opacity, float swayScale)
    {
        this.viewSize = viewSize;
        this.margin = margin;
        this.fallOffset = fallOffset;
        this.windOffset = windOffset;
        this.swayTime = swayTime;
        this.opacity = opacity;
        this.swayScale = swayScale;
        this.rain = 0;
    }
}
