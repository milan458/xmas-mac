// Twin of Sources/CozyKit/SpriteShaderSource.swift (the GPU struct only; the Metal source is not
// translated: Direct3D's HLSL comes in step 2).
using System.Runtime.InteropServices;

namespace CozyKit;

/// Uniforms for the sprite pass. Layout must match `struct SpriteUniforms` (16 bytes).
[StructLayout(LayoutKind.Sequential)]
public record struct SpriteUniforms
{
    public Float2 viewSize;
    public float time;
    public float opacity;

    public SpriteUniforms(Float2 viewSize, float time, float opacity)
    {
        this.viewSize = viewSize;
        this.time = time;
        this.opacity = opacity;
    }
}
