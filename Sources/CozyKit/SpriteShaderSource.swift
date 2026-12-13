/// Metal source for the sprite pass: toys, glows, shadows, snowballs and full-screen effects.
/// Struct layout must match `SpriteInstance` (64 bytes) and `SpriteUniforms` (16 bytes).
public enum SpriteShaderSource {
    public static let vertexFunction = "sprite_vertex"
    public static let fragmentFunction = "sprite_fragment"

    public static let metal = """
    #include <metal_stdlib>
    using namespace metal;

    struct Sprite {
        float4 rect;   // centre x, centre y, half width, half height (pt)
        float4 uv;     // u0, v0 (top left), u1, v1 (bottom right)
        float4 color;  // tint and opacity
        float4 params; // mode, rotation, p2, p3
    };

    struct SpriteUniforms {
        float2 viewSize;
        float time;
        float opacity;
    };

    struct SpriteOut {
        float4 position [[position]];
        float2 uv;
        float2 local;    // -1...1 across the quad, y up
        float2 halfSize; // pt
        float4 color;
        float4 params;
    };

    vertex SpriteOut sprite_vertex(uint vid [[vertex_id]],
                                   uint iid [[instance_id]],
                                   const device Sprite *sprites [[buffer(0)]],
                                   constant SpriteUniforms &u [[buffer(1)]])
    {
        Sprite s = sprites[iid];
        float2 corner = float2((vid & 1u) ? 1.0f : -1.0f, (vid & 2u) ? 1.0f : -1.0f);
        float c = cos(s.params.y), sn = sin(s.params.y);
        float2 offset = corner * s.rect.zw;
        float2 rotated = float2(offset.x * c - offset.y * sn, offset.x * sn + offset.y * c);
        float2 p = s.rect.xy + rotated;
        SpriteOut o;
        o.position = float4(p / u.viewSize * 2.0f - 1.0f, 0.0f, 1.0f);
        o.uv = float2(mix(s.uv.x, s.uv.z, corner.x * 0.5f + 0.5f), mix(s.uv.w, s.uv.y, corner.y * 0.5f + 0.5f));
        o.local = corner;
        o.halfSize = s.rect.zw;
        o.color = s.color;
        o.params = s.params;
        return o;
    }

    float hash21(float2 p) {
        p = fract(p * float2(123.34f, 456.21f));
        p += dot(p, p + 45.32f);
        return fract(p.x * p.y);
    }

    float noise2(float2 p) {
        float2 i = floor(p), f = fract(p);
        float2 w = f * f * (3.0f - 2.0f * f);
        float a = hash21(i), b = hash21(i + float2(1, 0)), c = hash21(i + float2(0, 1)), d = hash21(i + float2(1, 1));
        return mix(mix(a, b, w.x), mix(c, d, w.x), w.y);
    }

    float fbm(float2 p) {
        float v = 0.0f, a = 0.5f;
        for (int i = 0; i < 5; i++) { v += a * noise2(p); p = p * 2.03f + 17.1f; a *= 0.5f; }
        return v;
    }

    // Light from the upper left, like every object in the app.
    float3 litSnow(float2 q, float bumps) {
        float d = length(q);
        float3 n = normalize(float3(q, sqrt(saturate(1.0f - d * d)) + 0.05f));
        float3 light = normalize(float3(-0.5f, 0.6f, 0.65f));
        float lambert = saturate(dot(n, light));
        float3 base = mix(float3(0.66f, 0.73f, 0.85f), float3(1.0f), 0.25f + 0.75f * lambert);
        return base * (0.94f + 0.06f * bumps);
    }

    fragment float4 sprite_fragment(SpriteOut in [[stage_in]],
                                    constant SpriteUniforms &u [[buffer(1)]],
                                    texture2d<float> tex [[texture(0)]],
                                    sampler smp [[sampler(0)]])
    {
        int mode = int(in.params.x + 0.5f);
        float opacity = in.color.a * u.opacity;
        float2 q = in.local;

        if (mode == 0) { // premultiplied texture
            float4 t = tex.sample(smp, in.uv);
            return float4(t.rgb * in.color.rgb, t.a) * opacity;
        }
        if (mode == 1) { // contact shadow
            float d = length(q);
            float a = (1.0f - smoothstep(0.15f, 1.0f, d)) * opacity;
            return float4(0.0f, 0.0f, 0.0f, a * a);
        }
        if (mode == 2) { // glow
            float d = length(q);
            float f = exp(-d * d * 4.5f) * (1.0f - smoothstep(0.8f, 1.0f, d));
            return float4(in.color.rgb * f * opacity, f * opacity * 0.35f);
        }
        if (mode == 3) { // luma-keyed video
            float4 t = tex.sample(smp, in.uv);
            float a = max(t.r, max(t.g, t.b));
            float edge = 1.0f - smoothstep(0.85f, 1.0f, max(abs(q.x), abs(q.y)));
            return float4(t.rgb, a) * opacity * edge;
        }
        if (mode == 4) { // snowball
            float d = length(q);
            float coverage = 1.0f - smoothstep(0.92f, 1.0f, d);
            if (coverage <= 0.0f) { discard_fragment(); }
            float roll = in.params.z;
            float c = cos(roll), s = sin(roll);
            float2 surface = float2(q.x * c - q.y * s, q.x * s + q.y * c);
            float bumps = fbm(surface * 3.0f + in.params.w * 13.0f);
            float3 col = litSnow(q, bumps);
            return float4(col, 1.0f) * coverage * opacity;
        }
        if (mode == 5) { // placeholder flame
            float2 p = q * 0.5f + 0.5f; // 0...1, y up
            float t = u.time;
            float seed = in.params.z;
            float n = fbm(float2(p.x * 3.0f + seed * 10.0f, p.y * 2.2f - t * 2.4f));
            float n2 = fbm(float2(p.x * 6.0f - seed * 3.0f, p.y * 4.0f - t * 3.6f));
            float width = (1.0f - p.y) * 0.55f + 0.05f;
            float dx = abs(p.x - 0.5f + (n - 0.5f) * 0.25f * p.y);
            float body = saturate(1.0f - dx / width);
            float heat = body * (1.15f - p.y) - (n2 - 0.5f) * 0.6f * p.y;
            heat = saturate(heat * 1.6f - 0.25f);
            float3 col = mix(float3(0.55f, 0.06f, 0.0f), float3(1.0f, 0.45f, 0.05f), smoothstep(0.0f, 0.45f, heat));
            col = mix(col, float3(1.0f, 0.86f, 0.45f), smoothstep(0.45f, 0.85f, heat));
            col = mix(col, float3(1.0f, 0.97f, 0.88f), smoothstep(0.85f, 1.0f, heat));
            float a = smoothstep(0.02f, 0.35f, heat);
            return float4(col * a, a) * opacity;
        }
        if (mode == 6) { // frost
            float2 pt = (q * 0.5f + 0.5f) * in.halfSize * 2.0f; // points from bottom left
            float2 size = in.halfSize * 2.0f;
            float edgeDist = min(min(pt.x, size.x - pt.x), min(pt.y, size.y - pt.y));
            float edge = 1.0f - smoothstep(0.0f, 320.0f, edgeDist);
            float2 w = pt / 90.0f;
            float warp = fbm(w + fbm(w * 1.7f) * 2.0f);
            float ferns = pow(saturate(1.0f - abs(sin(warp * 26.0f + fbm(pt / 23.0f) * 6.0f))), 6.0f);
            float grain = fbm(pt / 6.0f);
            float sheet = mix(0.10f, 0.62f, edge) + 0.10f * grain;
            float crystals = ferns * mix(0.15f, 0.85f, edge * edge);
            float mask = tex.sample(smp, in.uv).r;
            float a = saturate(sheet + crystals) * mask * opacity;
            float3 col = mix(float3(0.82f, 0.89f, 0.96f), float3(1.0f), saturate(crystals * 1.5f));
            return float4(col * a, a);
        }
        if (mode == 7) { // deep snow sheet with wavy edges
            float2 size = in.halfSize * 2.0f;
            float2 pt = (q * 0.5f + 0.5f) * size;
            int flags = int(in.params.w + 0.5f);
            float seed = in.params.z * 31.0f;
            float amp = 14.0f;
            float dist = 1e6f;
            if (flags & 1) { float wave = (fbm(float2(pt.x / 70.0f + seed, seed)) - 0.5f) * 2.0f * amp + amp; dist = min(dist, size.y - pt.y - wave); }
            if (flags & 8) { float wave = (fbm(float2(pt.x / 70.0f - seed, 3.0f)) - 0.5f) * 2.0f * amp + amp; dist = min(dist, pt.y - wave); }
            if (flags & 2) { float wave = (fbm(float2(pt.y / 60.0f + seed, 7.0f)) - 0.5f) * 2.0f * amp + amp; dist = min(dist, pt.x - wave); }
            if (flags & 4) { float wave = (fbm(float2(pt.y / 60.0f - seed, 11.0f)) - 0.5f) * 2.0f * amp + amp; dist = min(dist, size.x - pt.x - wave); }
            float coverage = smoothstep(-0.8f, 0.8f, dist);
            if (coverage <= 0.0f) { discard_fragment(); }
            // A faint blue shadow along cut edges, and soft texture over the surface.
            float shade = 1.0f - smoothstep(0.0f, 16.0f, dist);
            float grain = fbm(pt / 40.0f);
            float3 col = mix(float3(0.97f, 0.98f, 1.0f), float3(0.90f, 0.93f, 0.98f), grain * 0.6f);
            col = mix(col, float3(0.70f, 0.78f, 0.90f), shade * 0.55f);
            return float4(col, 1.0f) * coverage * opacity;
        }
        if (mode == 9) { // line: soft along its width, square at the ends
            float a = (1.0f - smoothstep(max(0.0f, 1.0f - 1.0f / max(in.halfSize.y, 0.5f)), 1.0f, abs(q.y))) * opacity;
            return float4(in.color.rgb * a, a);
        }
        if (mode == 8) { // solid disc
            float d = length(q);
            float a = (1.0f - smoothstep(0.8f, 1.0f, d)) * opacity;
            return float4(in.color.rgb * a, a);
        }
        return float4(0.0f);
    }
    """
}

/// Uniforms for the sprite pass. Layout must match `struct SpriteUniforms` (16 bytes).
public struct SpriteUniforms: Equatable {
    public var viewSize: SIMD2<Float>
    public var time: Float
    public var opacity: Float

    public init(viewSize: SIMD2<Float>, time: Float, opacity: Float) {
        self.viewSize = viewSize
        self.time = time
        self.opacity = opacity
    }
}
