// Twin of Sources/CozyKit/SnowShaderSource.swift
namespace CozyKit;

/// The falling-snow shader in HLSL (Direct3D 11, shader model 5.0): a line-for-line translation of the
/// `snow_vertex`, `snow_fragment` and `rain_fragment` Metal functions in SnowShaderSource.swift. The
/// piles and chunks come with step 3.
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
