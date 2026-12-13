/// Metal source for the falling snow, compiled at runtime with `MTLDevice.makeLibrary(source:options:)`.
/// Kept as a string so `swift build` needs no Metal build step. Struct layouts must match
/// `FlakeInstance` and `SnowUniforms`, and the position maths must match `SnowMath.position`.
///
/// Each flake is one instanced quad. Its position is a pure function of its seed and the
/// accumulated per-layer offsets, so the CPU uploads 64 bytes per frame whatever the flake count.
public enum SnowShaderSource {
    public static let vertexFunction = "snow_vertex"
    public static let fragmentFunction = "snow_fragment"
    public static let pileVertexFunction = "pile_vertex"
    public static let pileFragmentFunction = "pile_fragment"
    public static let chunkVertexFunction = "chunk_vertex"
    public static let chunkFragmentFunction = "chunk_fragment"
    public static let rainFragmentFunction = "rain_fragment"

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
        float rain;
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
                                constant uint &layer [[buffer(2)]],
                                constant float4 &cursor [[buffer(3)]])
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

        // A quick pointer parts the flakes around it (CursorPush.offset): x, y, radius, strength.
        float2 d = float2(x, y) - cursor.xy;
        float dist = length(d);
        if (cursor.w > 0.0f && dist < cursor.z && dist > 0.001f) {
            float t = 1.0f - dist / cursor.z;
            float2 push = d / dist * (cursor.z * 0.55f * t * t * cursor.w);
            x += push.x;
            y += push.y;
        }

        float2 corner = float2((vid & 1u) ? 1.0f : -1.0f, (vid & 2u) ? 1.0f : -1.0f);
        float2 p;
        FlakeOut o;
        if (u.rain > 0.5f) {
            // A thin streak, longer for nearer (bigger, faster) drops.
            float width = max(0.9f, f.a.z * 0.32f);
            float streak = f.a.z * 6.0f + 10.0f;
            p = float2(x, y) + corner * float2(width, streak * 0.5f);
            o.uv = corner;
        } else {
            p = float2(x, y) + corner * (0.5f * f.a.z * kQuadScale);
            o.uv = corner * kQuadScale;
        }
        o.position = float4(p / u.viewSize * 2.0f - 1.0f, 0.0f, 1.0f);
        o.alpha = f.b.w * u.opacity;
        return o;
    }

    // Rain: a pale streak, brightest at its leading (lower) end.
    fragment float4 rain_fragment(FlakeOut in [[stage_in]])
    {
        float across = 1.0f - smoothstep(0.2f, 1.0f, abs(in.uv.x));
        float along = mix(1.0f, 0.1f, in.uv.y * 0.5f + 0.5f);
        float a = across * along * in.alpha * 0.6f;
        return float4(float3(0.78f, 0.83f, 0.9f) * a, a);
    }

    // Plain white soft disc, premultiplied alpha.
    fragment float4 snow_fragment(FlakeOut in [[stage_in]])
    {
        float r = length(in.uv);
        float a = (1.0f - smoothstep(0.55f, kQuadScale, r)) * in.alpha;
        return float4(a, a, a, a);
    }

    // MARK: Settled snow

    struct PileVertex {
        float4 p; // x, y (pt), height above the edge at this vertex, pile height here
    };

    struct PileUniforms {
        float2 viewSize;
        float opacity;
        float padding;
    };

    struct PileOut {
        float4 position [[position]];
        float localY;
        float height;
    };

    constant float kShadowDepth = 1.5f; // PileGeometry.shadowDepth
    constant float kFeather = 1.0f;     // PileGeometry.feather

    vertex PileOut pile_vertex(uint vid [[vertex_id]],
                               const device PileVertex *vertices [[buffer(0)]],
                               constant PileUniforms &u [[buffer(1)]],
                               constant float2 &offset [[buffer(2)]])
    {
        float4 p = vertices[vid].p;
        PileOut o;
        o.position = float4((p.xy + offset) / u.viewSize * 2.0f - 1.0f, 0.0f, 1.0f);
        o.localY = p.z;
        o.height = p.w;
        return o;
    }

    // A thin bright strip: soft shadow below the edge, white snow with a faint cool shade at its
    // base, and an anti-aliased irregular top.
    fragment float4 pile_fragment(PileOut in [[stage_in]],
                                  constant PileUniforms &u [[buffer(1)]])
    {
        float h = in.height;
        float y = in.localY;
        if (y < 0.0f) {
            float s = saturate(1.0f + y / kShadowDepth);
            float a = 0.28f * s * s * saturate(h / 1.5f) * u.opacity;
            return float4(0.0f, 0.0f, 0.0f, a);
        }
        float edge = saturate((h - y) / kFeather + 0.5f);
        float t = saturate(y / max(h, 0.001f));
        // Thin strips: a faint cool shade at the base. Deep drifts: snow gets bluer with depth.
        float thinShade = (1.0f - smoothstep(0.0f, 0.55f, t)) * 0.4f * (1.0f - smoothstep(6.0f, 20.0f, h));
        float deepShade = smoothstep(2.0f, 45.0f, h - y) * 0.55f;
        float3 c = mix(float3(1.0f), float3(0.74f, 0.80f, 0.89f), saturate(thinShade + deepShade));
        float a = edge * saturate(h * 3.0f) * u.opacity;
        return float4(c * a, a);
    }

    // MARK: Falling clumps

    struct ChunkInstance {
        float4 p; // x, y (pt, screen-local), radius (pt), seed
    };

    struct ChunkOut {
        float4 position [[position]];
        float2 uv;
        float seed;
        float opacity;
    };

    constant float kChunkQuad = 1.3f;

    vertex ChunkOut chunk_vertex(uint vid [[vertex_id]],
                                 uint iid [[instance_id]],
                                 const device ChunkInstance *chunks [[buffer(0)]],
                                 constant PileUniforms &u [[buffer(1)]])
    {
        float4 k = chunks[iid].p;
        float2 corner = float2((vid & 1u) ? 1.0f : -1.0f, (vid & 2u) ? 1.0f : -1.0f);
        float2 p = k.xy + corner * (k.z * kChunkQuad);
        ChunkOut o;
        o.position = float4(p / u.viewSize * 2.0f - 1.0f, 0.0f, 1.0f);
        o.uv = corner * kChunkQuad;
        o.seed = k.w;
        o.opacity = u.opacity;
        return o;
    }

    // A lumpy, lit clump of snow. Light comes from the upper left, like every object in the app.
    fragment float4 chunk_fragment(ChunkOut in [[stage_in]])
    {
        float angle = atan2(in.uv.y, in.uv.x);
        float s = in.seed * 6.2831f;
        float outline = 1.0f + 0.12f * sin(angle * 3.0f + s) + 0.07f * sin(angle * 5.0f + s * 2.7f);
        float2 q = in.uv / outline;
        float d = length(q);
        float coverage = 1.0f - smoothstep(0.82f, 1.0f, d);
        if (coverage <= 0.0f) { discard_fragment(); }
        float3 n = normalize(float3(q, sqrt(saturate(1.0f - d * d)) + 0.15f));
        float3 light = normalize(float3(-0.5f, 0.6f, 0.65f));
        float lambert = saturate(dot(n, light));
        float3 c = mix(float3(0.70f, 0.76f, 0.86f), float3(1.0f), 0.3f + 0.7f * lambert);
        float a = coverage * in.opacity;
        return float4(c * a, a);
    }
    """
}
