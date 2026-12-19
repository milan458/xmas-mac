using CozyKit;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.Mathematics;
using Double2 = CozyKit.Double2;

namespace SkyDrift;

/// One screen's falling snow: its flake field, its motion and the draw calls. The Mac's twin is the snow
/// part of SnowRenderer.swift. It draws into whatever render target it is given, which is the screen's
/// swap chain in the app and an offscreen texture in the render test.
internal sealed class SnowLayer : IDisposable
{
    readonly Gpu gpu;
    readonly IReadOnlyList<SnowLayerSpec> layers = SnowPreset.layers;
    readonly SnowField field;
    readonly ID3D11Buffer flakeBuffer;
    readonly ID3D11ShaderResourceView flakeView;
    SnowMotion motion = new();
    readonly WindModel wind = new();
    double opacity;

    /// The screen's size in points (Windows DIPs), the same unit the Mac uses.
    public readonly Double2 viewSize;
    public double targetOpacity = 1;
    const double fadeDuration = 1.5;

    public SnowLayer(Gpu gpu, Double2 viewSize, ulong seed)
    {
        this.gpu = gpu;
        this.viewSize = viewSize;
        field = SnowField.make(viewSize, seed: seed);
        (flakeBuffer, flakeView) = gpu.MakeFlakeBuffer(field.instances);
    }

    public bool faded => opacity == 0 && targetOpacity == 0;

    /// Advances the snow by `dt` seconds. The same sums as the Mac's `draw(in:)`.
    public void Step(double dt, SnowTuning tuning)
    {
        dt = Math.Min(dt, 1.0 / 15.0); // a pause must not make the snow leap forward
        var step = dt / fadeDuration;
        opacity = opacity < targetOpacity ? Math.Min(targetOpacity, opacity + step) : Math.Max(targetOpacity, opacity - step);

        var margin = SnowPreset.margin;
        var wrapSize = new Double2(viewSize.x + 2 * margin.x, viewSize.y + 2 * margin.y);
        var raining = tuning.rain;
        var gustFall = 1 + 0.6 * tuning.storm * tuning.gustScale * wind.burst(motion.clock, tuning.storm);
        motion.advance(dt,
                       speedMultiplier: tuning.speedMultiplier * (raining ? 12 : 1) * gustFall,
                       windVelocity: wind.velocity(motion.clock, tuning.gustScale, tuning.storm),
                       layers: layers,
                       wrapSize: wrapSize);
    }

    /// Draws into `target`, which must already be bound with a viewport covering the screen. Returns the
    /// number of flakes drawn.
    public int Draw(SnowTuning tuning, Float4 cursor)
    {
        if (opacity <= 0) return 0;
        var raining = tuning.rain;
        var uniforms = motion.uniforms(viewSize.toFloat(), (float)opacity,
                                       (float)(raining ? 0 : tuning.swayScale), rain: raining);
        var context = gpu.context;
        context.UpdateSubresource(in uniforms, gpu.uniforms);
        context.IASetPrimitiveTopology(PrimitiveTopology.TriangleStrip);
        context.IASetInputLayout(null);
        context.VSSetShader(gpu.snowVertex);
        context.VSSetConstantBuffers(0, new[] { gpu.uniforms, gpu.layerConstants });
        context.VSSetShaderResource(0, flakeView);
        context.PSSetShader(raining ? gpu.rainPixel : gpu.snowPixel);
        context.OMSetBlendState(gpu.premultipliedOver);
        context.RSSetState(gpu.noCull);

        var drawn = 0;
        for (int layer = 0; layer < field.layerRanges.Count; layer++)
        {
            var count = field.drawCount(layer, tuning.intensity);
            if (count <= 0) continue;
            drawn += count;
            var constants = new SnowLayerConstants((uint)layer, (uint)field.layerRanges[layer].lowerBound,
                                                   raining ? Float4.zero : cursor);
            context.UpdateSubresource(in constants, gpu.layerConstants);
            context.DrawInstanced(4, (uint)count, 0, 0);
        }
        return drawn;
    }

    public void Dispose()
    {
        flakeView.Dispose();
        flakeBuffer.Dispose();
    }
}

/// What the snow should do now, from settings. The Mac derives the same numbers in `OverlayConfig`.
internal readonly record struct SnowTuning(double intensity, bool rain = false, double speedMultiplier = 1,
                                           double swayScale = 1, double gustScale = 1)
{
    public double storm => WindModel.storm(intensity);
}
