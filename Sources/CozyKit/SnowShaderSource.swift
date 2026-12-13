/// Metal source for the falling snow, compiled at runtime with `MTLDevice.makeLibrary(source:options:)`.
/// Kept as a string so `swift build` needs no Metal build step. Struct layouts must match
/// `FlakeInstance` and `SnowUniforms`, and the position maths must match `SnowMath.position`.
///
/// Each flake is one instanced quad. Its position is a pure function of its seed and the
/// accumulated per-layer offsets, so the CPU uploads 64 bytes per frame whatever the flake count.
public enum SnowShaderSource {
    public static let vertexFunction = "snow_vertex"
    public static let fragmentFunction = "snow_fragment"

    public static let metal = """
    #include <metal_stdlib>
    using namespace metal;

    struct Flake {
        float4 a; // x0 (0..1), y0 (0..1), diameter (pt), speed factor
        float4 b; // sway amplitude (pt), sway frequency (rad/s), sway phase, alpha
    };

    struct SnowUniforms {
        float2 viewSize;
        float2 margin;
        float4 fallOffset;
        float4 windOffset;
        float swayTime;
        float opacity;
        float swayScale;
        float padding;
    };

    struct FlakeOut {
        float4 position [[position]];
        float2 uv;
        float alpha;
    };

    // The quad is a little larger than the flake so the soft edge is not clipped.
    constant float kQuadScale = 1.35f;

    vertex FlakeOut snow_vertex(uint vid [[vertex_id]],
                                uint iid [[instance_id]],
                                const device Flake *flakes [[buffer(0)]],
                                constant SnowUniforms &u [[buffer(1)]],
                                constant uint &layer [[buffer(2)]])
    {
        Flake f = flakes[iid];
        float w = u.viewSize.x + 2.0f * u.margin.x;
        float h = u.viewSize.y + 2.0f * u.margin.y;

        float fall = fmod(f.a.y * h + u.fallOffset[layer] * f.a.w, h);
        float y = u.viewSize.y + u.margin.y - fall;

        float sway = u.swayScale * f.b.x * sin(f.b.y * u.swayTime + f.b.z);
        float x = fmod(f.a.x * w + u.windOffset[layer] * f.a.w + sway, w);
        if (x < 0.0f) { x += w; }
        x -= u.margin.x;

        float2 corner = float2((vid & 1u) ? 1.0f : -1.0f, (vid & 2u) ? 1.0f : -1.0f);
        float2 p = float2(x, y) + corner * (0.5f * f.a.z * kQuadScale);

        FlakeOut o;
        o.position = float4(p / u.viewSize * 2.0f - 1.0f, 0.0f, 1.0f);
        o.uv = corner * kQuadScale;
        o.alpha = f.b.w * u.opacity;
        return o;
    }

    // Plain white soft disc, premultiplied alpha.
    fragment float4 snow_fragment(FlakeOut in [[stage_in]])
    {
        float r = length(in.uv);
        float a = (1.0f - smoothstep(0.55f, kQuadScale, r)) * in.alpha;
        return float4(a, a, a, a);
    }
    """
}
