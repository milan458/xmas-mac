// Twin of Sources/CozyKit/SnowShaderSource.swift
namespace CozyKit;

/// The falling-snow shader in HLSL (Direct3D 11, shader model 5.0): a line-for-line translation of the
/// Metal functions in SnowShaderSource.swift: the falling flakes (`snow_vertex`, `snow_fragment`,
/// `rain_fragment`), the settled snow (`pile_vertex`, `pile_fragment`) and the falling clumps
/// (`chunk_vertex`, `chunk_fragment`).
///
/// Layout rules:
/// - `Flake` matches `FlakeInstance` (ShaderTypes.cs). The app sends the flakes as a structured buffer
///   in register t0.
/// - The `SnowUniforms` constant buffer (b0) matches `SnowUniforms` (64 bytes). HLSL packs it into four
///   16-byte registers in the same order.
/// - `LayerConstants` (b1) matches `SnowLayerConstants`. D3D11 doesn't add the draw's start instance
///   to `SV_InstanceID`, so the layer's first flake comes through here; Metal used a buffer offset.
///
/// Positions are in points, with y up and the origin at the bottom left of the screen, as on the Mac.
/// Direct3D's clip space is also y up, so `p / viewSize * 2 - 1` carries over unchanged.
public static class SnowShaderSource
{
    public const string vertexFunction = "snow_vertex";
    public const string fragmentFunction = "snow_fragment";
    public const string rainFragmentFunction = "rain_fragment";
    public const string pileVertexFunction = "pile_vertex";
    public const string pileFragmentFunction = "pile_fragment";
    public const string chunkVertexFunction = "chunk_vertex";
    public const string chunkFragmentFunction = "chunk_fragment";

    public const string hlsl = """
        struct Flake {
            float4 a; // x0 (0..1), y0 (0..1), diameter (pt), speed factor
            float4 b; // sway amplitude (pt), sway frequency (rad/s), sway phase, alpha
        };

        cbuffer SnowUniforms : register(b0) {
            float2 viewSize;
            float2 margin;
            float4 fallOffset;
            float4 windOffset;
            float swayTime;
            float opacity;
            float swayScale;
            float rain;
        };

        cbuffer LayerConstants : register(b1) {
            uint layer;
            uint firstFlake;
            float2 layerPadding;
            float4 cursor; // x, y, radius, strength
        };

        StructuredBuffer<Flake> flakes : register(t0);

        struct FlakeOut {
            float4 position : SV_Position;
            float2 uv : TEXCOORD0;
            float alpha : TEXCOORD1;
        };

        // The quad is a little larger than the flake so the soft edge is not clipped.
        static const float kQuadScale = 1.35f;

        FlakeOut snow_vertex(uint vid : SV_VertexID, uint iid : SV_InstanceID)
        {
            Flake f = flakes[firstFlake + iid];
            float w = viewSize.x + 2.0f * margin.x;
            float h = viewSize.y + 2.0f * margin.y;

            float fall = fmod(f.a.y * h + fallOffset[layer] * f.a.w, h);
            float y = viewSize.y + margin.y - fall;

            float sway = swayScale * f.b.x * sin(f.b.y * swayTime + f.b.z);
            float x = fmod(f.a.x * w + windOffset[layer] * f.a.w + sway, w);
            if (x < 0.0f) { x += w; }
            x -= margin.x;

            // A quick pointer parts the flakes around it (CursorPush.offset).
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
            if (rain > 0.5f) {
                // A thin streak, longer for nearer (bigger, faster) drops.
                float width = max(0.9f, f.a.z * 0.32f);
                float streak = f.a.z * 6.0f + 10.0f;
                p = float2(x, y) + corner * float2(width, streak * 0.5f);
                o.uv = corner;
            } else {
                p = float2(x, y) + corner * (0.5f * f.a.z * kQuadScale);
                o.uv = corner * kQuadScale;
            }
            o.position = float4(p / viewSize * 2.0f - 1.0f, 0.0f, 1.0f);
            o.alpha = f.b.w * opacity;
            return o;
        }

        // Rain: a pale streak, brightest at its leading (lower) end.
        float4 rain_fragment(FlakeOut i) : SV_Target
        {
            float across = 1.0f - smoothstep(0.2f, 1.0f, abs(i.uv.x));
            float along = lerp(1.0f, 0.1f, i.uv.y * 0.5f + 0.5f);
            float a = across * along * i.alpha * 0.6f;
            return float4(float3(0.78f, 0.83f, 0.9f) * a, a);
        }

        // Plain white soft disc, premultiplied alpha.
        float4 snow_fragment(FlakeOut i) : SV_Target
        {
            float r = length(i.uv);
            float a = (1.0f - smoothstep(0.55f, kQuadScale, r)) * i.alpha;
            return float4(a, a, a, a);
        }

        // MARK: Settled snow
        //
        // The piles and clumps use their own constant buffers in b2 and b3, so one compiled source holds
        // every pass. `PileVertex` (16 bytes) come as a structured buffer in t1, the clumps (float4 each) in t2.

        cbuffer PileUniforms : register(b2) {
            float2 pileViewSize;
            float pileOpacity;
            float pilePadding;
        };

        cbuffer PileDraw : register(b3) {
            float2 pileOffset;  // dead reckoning for a moving window (points)
            uint firstVertex;   // D3D11 has no buffer offsets, so each strip says where it starts
            float pileDrawPadding;
        };

        StructuredBuffer<float4> pileVertices : register(t1); // x, y (pt), height above the edge here, pile height

        struct PileOut {
            float4 position : SV_Position;
            float localY : TEXCOORD0;
            float height : TEXCOORD1;
        };

        static const float kShadowDepth = 1.5f; // PileGeometry.shadowDepth
        static const float kFeather = 1.0f;     // PileGeometry.feather

        PileOut pile_vertex(uint vid : SV_VertexID)
        {
            float4 p = pileVertices[firstVertex + vid];
            PileOut o;
            o.position = float4((p.xy + pileOffset) / pileViewSize * 2.0f - 1.0f, 0.0f, 1.0f);
            o.localY = p.z;
            o.height = p.w;
            return o;
        }

        // A thin bright strip: soft shadow below the edge, white snow with a faint cool shade at its
        // base, and an anti-aliased irregular top.
        float4 pile_fragment(PileOut i) : SV_Target
        {
            float h = i.height;
            float y = i.localY;
            if (y < 0.0f) {
                float s = saturate(1.0f + y / kShadowDepth);
                float a = 0.28f * s * s * saturate(h / 1.5f) * pileOpacity;
                return float4(0.0f, 0.0f, 0.0f, a);
            }
            float edge = saturate((h - y) / kFeather + 0.5f);
            float t = saturate(y / max(h, 0.001f));
            // Thin strips: a faint cool shade at the base. Deep drifts: snow gets bluer with depth.
            float thinShade = (1.0f - smoothstep(0.0f, 0.55f, t)) * 0.4f * (1.0f - smoothstep(6.0f, 20.0f, h));
            float deepShade = smoothstep(2.0f, 45.0f, h - y) * 0.55f;
            float3 c = lerp(float3(1.0f, 1.0f, 1.0f), float3(0.74f, 0.80f, 0.89f), saturate(thinShade + deepShade));
            float a = edge * saturate(h * 3.0f) * pileOpacity;
            return float4(c * a, a);
        }

        // MARK: Falling clumps

        StructuredBuffer<float4> chunks : register(t2); // x, y (pt, screen-local), radius (pt), seed

        struct ChunkOut {
            float4 position : SV_Position;
            float2 uv : TEXCOORD0;
            float seed : TEXCOORD1;
            float opacity : TEXCOORD2;
        };

        static const float kChunkQuad = 1.3f;

        ChunkOut chunk_vertex(uint vid : SV_VertexID, uint iid : SV_InstanceID)
        {
            float4 k = chunks[iid];
            float2 corner = float2((vid & 1u) ? 1.0f : -1.0f, (vid & 2u) ? 1.0f : -1.0f);
            float2 p = k.xy + corner * (k.z * kChunkQuad);
            ChunkOut o;
            o.position = float4(p / pileViewSize * 2.0f - 1.0f, 0.0f, 1.0f);
            o.uv = corner * kChunkQuad;
            o.seed = k.w;
            o.opacity = pileOpacity;
            return o;
        }

        // A lumpy, lit clump of snow. Light comes from the upper left, like every object in the app.
        float4 chunk_fragment(ChunkOut i) : SV_Target
        {
            float angle = atan2(i.uv.y, i.uv.x);
            float s = i.seed * 6.2831f;
            float outline = 1.0f + 0.12f * sin(angle * 3.0f + s) + 0.07f * sin(angle * 5.0f + s * 2.7f);
            float2 q = i.uv / outline;
            float d = length(q);
            float coverage = 1.0f - smoothstep(0.82f, 1.0f, d);
            if (coverage <= 0.0f) { discard; }
            float3 n = normalize(float3(q, sqrt(saturate(1.0f - d * d)) + 0.15f));
            float3 light = normalize(float3(-0.5f, 0.6f, 0.65f));
            float lambert = saturate(dot(n, light));
            float3 c = lerp(float3(0.70f, 0.76f, 0.86f), float3(1.0f, 1.0f, 1.0f), 0.3f + 0.7f * lambert);
            float a = coverage * i.opacity;
            return float4(c * a, a);
        }
        """;
}

/// The per-layer constants of the HLSL snow shader (`LayerConstants`, register b1). 32 bytes.
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
public struct SnowLayerConstants
{
    public uint layer;
    public uint firstFlake;
    public Float2 padding;
    /// Pointer x, y (points, this screen, y up), radius, strength (0 when off).
    public Float4 cursor;

    public SnowLayerConstants(uint layer, uint firstFlake, Float4 cursor)
    {
        this.layer = layer;
        this.firstFlake = firstFlake;
        padding = Float2.zero;
        this.cursor = cursor;
    }
}

/// The per-strip constants of the HLSL pile shader (`PileDraw`, register b3). 16 bytes.
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
public struct PileDrawConstants
{
    public Float2 offset;
    public uint firstVertex;
    public float padding;

    public PileDrawConstants(Float2 offset, uint firstVertex)
    {
        this.offset = offset;
        this.firstVertex = firstVertex;
        padding = 0;
    }
}
