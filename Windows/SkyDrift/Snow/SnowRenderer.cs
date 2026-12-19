using CozyKit;
using Vortice.Direct3D;
using Vortice.Direct3D11;

namespace SkyDrift;

/// Something that draws sprites on every screen: the toys, the extras, play and the fox companion (drawn
/// between the settled snow and the falling snow), and the effects and weather (drawn over everything).
/// On the Mac each system has `step(now:)` and `appendSprites(into:screen:now:textures:)` with the same
/// meaning; `screen` is the screen's frame in global points, and sprites are in that screen's local
/// points (y up, origin at its bottom left).
internal interface ISpriteLayer
{
    /// Advances to `now`. Every screen's renderer calls this each frame; the layer must ignore repeats
    /// within a frame (the Mac's systems do the same).
    void step(double now);
    void appendSprites(SpriteBatch into, Rect screen, double now, TextureLibrary textures);
}

/// What the falling snow should do now. Twin of `SnowRenderer.Tuning`.
internal struct SnowTuning
{
    public double intensity = 0.6;
    public double speedMultiplier = 1;
    public double swayScale = 1;
    public double gustScale = 1;
    public double storm = 0;
    public Precipitation precipitation = Precipitation.snow;

    public SnowTuning() { }
}

/// Draws one screen: settled snow from `SettledSnow`, the toys, the falling clumps, the flakes, then the
/// effects on top. All flakes live in one static buffer; each frame the CPU only advances a few offsets.
/// Twin of SnowRenderer.swift. It draws into whatever render target is bound: the screen's swap chain in
/// the app, an offscreen texture in the render test.
internal sealed class SnowRenderer : IDisposable
{
    public SnowTuning tuning = new();
    /// 1 while snowing, 0 when switched off. Opacity eases toward it.
    public double targetOpacity = 1;
    public double opacity { get; private set; }
    /// Shared settled snow.
    public SettledSnow? settled;
    /// Toys, extras, play and the companion, in drawing order.
    public readonly List<ISpriteLayer> toyLayers = new();
    /// Effects and weather, drawn over the falling snow.
    public readonly List<ISpriteLayer> overLayers = new();
    /// The pointer pushing flakes aside (ExtrasSystem.cursorUniform), this screen's points.
    public Func<Rect, Float4>? cursorUniform;
    /// This screen's frame in global points.
    public Rect screenFrame;
    /// Flakes drawn in the last frame, for the cost monitor.
    public int flakesDrawn { get; private set; }

    readonly Gpu gpu;
    readonly IReadOnlyList<SnowLayerSpec> layers = SnowPreset.layers;
    const double fadeDuration = 1.5;
    readonly WindModel wind = new();
    SnowField field;
    ID3D11Buffer flakeBuffer;
    ID3D11ShaderResourceView flakeView;
    Double2 viewSize;
    SnowMotion motion = new();
    double? lastTimestamp;

    /// Stop extrapolating a moving pile when its last measurement is older than this.
    public const double maxExtrapolation = 0.12;
    public const double displayLead = 1.0 / 60;

    int pileVersion = -1;
    readonly List<PileVertex> scratchVertices = new();
    readonly List<(int start, int count, Float2 velocity, double timestamp)> pileDraws = new();
    readonly DynamicBuffer<PileVertex> pileBuffer;
    readonly DynamicBuffer<Float4> chunkBuffer;
    readonly List<Float4> scratchChunks = new();
    readonly SpriteBatch sprites = new();
    readonly SpriteBatch effectSprites = new();
    readonly DynamicBuffer<SpriteInstance> spriteBuffer;
    readonly DynamicBuffer<SpriteInstance> effectBuffer;

    public SnowRenderer(Gpu gpu, Double2 viewSize, ulong seed)
    {
        this.gpu = gpu;
        this.viewSize = viewSize;
        field = SnowField.make(viewSize, seed: seed);
        (flakeBuffer, flakeView) = gpu.MakeFlakeBuffer(field.instances);
        pileBuffer = new DynamicBuffer<PileVertex>(gpu);
        chunkBuffer = new DynamicBuffer<Float4>(gpu);
        spriteBuffer = new DynamicBuffer<SpriteInstance>(gpu);
        effectBuffer = new DynamicBuffer<SpriteInstance>(gpu);
    }

    public bool faded => opacity == 0 && targetOpacity == 0;

    /// Advances and draws one frame into the bound render target, whose viewport covers the screen.
    public void Draw(double now)
    {
        // Clamp so a pause (sleep, a full-screen app) does not make the snow leap forward.
        var dt = Math.Min(now - (lastTimestamp ?? now), 1.0 / 15.0);
        lastTimestamp = now;
        StepOpacity(dt);

        var margin = SnowPreset.margin;
        var wrapSize = new Double2(viewSize.x + 2 * margin.x, viewSize.y + 2 * margin.y);
        var raining = tuning.precipitation == Precipitation.rain;
        // In a gust the snow is driven down harder as well as sideways.
        var gustFall = 1 + 0.6 * tuning.storm * tuning.gustScale * wind.burst(motion.clock, tuning.storm);
        motion.advance(dt,
                       speedMultiplier: tuning.speedMultiplier * (raining ? 12 : 1) * gustFall,
                       windVelocity: wind.velocity(motion.clock, tuning.gustScale, tuning.storm),
                       layers: layers,
                       wrapSize: wrapSize);

        var context = gpu.context;
        context.IASetPrimitiveTopology(PrimitiveTopology.TriangleStrip);
        context.IASetInputLayout(null);
        context.OMSetBlendState(gpu.premultipliedOver);
        context.RSSetState(gpu.noCull);

        flakesDrawn = 0;
        if (opacity > 0)
        {
            settled?.step(now);
            DrawPiles(now);
            sprites.reset();
            foreach (var layer in toyLayers)
            {
                layer.step(now);
                layer.appendSprites(sprites, screenFrame, now, gpu.textures);
            }
            DrawBatch(sprites, spriteBuffer, now);
            DrawChunks();
        }

        if (opacity > 0 && tuning.precipitation != Precipitation.none)
        {
            var uniforms = motion.uniforms(viewSize.toFloat(), (float)opacity, (float)(raining ? 0 : tuning.swayScale), rain: raining);
            context.UpdateSubresource(in uniforms, gpu.uniforms);
            context.VSSetShader(gpu.snowVertex);
            context.VSSetConstantBuffers(0, new[] { gpu.uniforms, gpu.layerConstants });
            context.VSSetShaderResource(0, flakeView);
            context.PSSetShader(raining ? gpu.rainPixel : gpu.snowPixel);
            var cursor = raining ? Float4.zero : (cursorUniform?.Invoke(screenFrame) ?? Float4.zero);
            for (int layer = 0; layer < field.layerRanges.Count; layer++)
            {
                var count = field.drawCount(layer, tuning.intensity);
                if (count <= 0) continue;
                flakesDrawn += count;
                var constants = new SnowLayerConstants((uint)layer, (uint)field.layerRanges[layer].lowerBound, cursor);
                context.UpdateSubresource(in constants, gpu.layerConstants);
                context.DrawInstanced(4, (uint)count, 0, 0);
            }
        }

        if (opacity > 0 && overLayers.Count > 0)
        {
            effectSprites.reset();
            foreach (var layer in overLayers)
            {
                layer.step(now);
                layer.appendSprites(effectSprites, screenFrame, now, gpu.textures);
            }
            DrawBatch(effectSprites, effectBuffer, now);
        }
    }

    void DrawPiles(double now)
    {
        if (settled is null) return;
        if (pileVersion != settled.version)
        {
            BuildPileVertices(settled.drawables);
            pileVersion = settled.version;
            pileBuffer.Upload(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(scratchVertices));
        }
        if (pileDraws.Count == 0 || pileBuffer.view is null) return;

        var context = gpu.context;
        var uniforms = new PileUniforms(viewSize.toFloat(), (float)opacity);
        context.UpdateSubresource(in uniforms, gpu.pileUniforms);
        context.VSSetShader(gpu.pileVertex);
        context.PSSetShader(gpu.pilePixel);
        context.VSSetConstantBuffers(2, new[] { gpu.pileUniforms, gpu.pileDraw });
        context.PSSetConstantBuffers(2, new[] { gpu.pileUniforms, gpu.pileDraw });
        context.VSSetShaderResource(1, pileBuffer.view);
        foreach (var draw in pileDraws)
        {
            var offset = Float2.zero;
            if (draw.velocity != Float2.zero)
            {
                // Dead reckoning: where the window is now, plus about a frame the compositor adds.
                var age = now - draw.timestamp;
                if (age < maxExtrapolation) offset = draw.velocity * (float)(age + displayLead);
            }
            var constants = new PileDrawConstants(offset, (uint)draw.start);
            context.UpdateSubresource(in constants, gpu.pileDraw);
            context.Draw((uint)draw.count, 0);
        }
    }

    /// Converts the piles that touch this screen into screen-local triangle strips.
    void BuildPileVertices(List<PileDrawable> drawables)
    {
        scratchVertices.Clear();
        pileDraws.Clear();
        var screen = screenFrame;
        foreach (var pile in drawables)
        {
            if (!(pile.maxX > screen.minX && pile.originX < screen.maxX &&
                  pile.baselineY >= screen.minY - 2 && pile.baselineY <= screen.maxY + 2)) continue;
            var originX = (float)(pile.originX - screen.minX);
            var baselineY = (float)(pile.baselineY - screen.minY);
            foreach (var segment in pile.segments)
            {
                var start = scratchVertices.Count;
                var count = PileGeometry.appendStrip(pile.heights, segment, originX, baselineY, (float)pile.cellWidth, scratchVertices);
                if (count >= 4) pileDraws.Add((start, count, pile.velocity, pile.timestamp));
            }
        }
    }

    void DrawChunks()
    {
        if (settled is null || settled.chunks.Count == 0) return;
        var screen = screenFrame;
        scratchChunks.Clear();
        foreach (var chunk in settled.chunks)
        {
            var x = chunk.position.x - screen.minX;
            var y = chunk.position.y - screen.minY;
            var r = chunk.radius * 2.0;
            if (!(x > -r && x < screen.width + r && y > -r && y < screen.height + r)) continue;
            scratchChunks.Add(new Float4((float)x, (float)y, chunk.radius, chunk.seed));
        }
        if (scratchChunks.Count == 0) return;
        var view = chunkBuffer.Upload(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(scratchChunks));
        var context = gpu.context;
        var uniforms = new PileUniforms(viewSize.toFloat(), (float)opacity);
        context.UpdateSubresource(in uniforms, gpu.pileUniforms);
        context.VSSetShader(gpu.chunkVertex);
        context.PSSetShader(gpu.chunkPixel);
        context.VSSetConstantBuffers(2, new[] { gpu.pileUniforms });
        context.VSSetShaderResource(2, view);
        context.DrawInstanced(4, (uint)scratchChunks.Count, 0, 0);
    }

    /// Draws everything in a batch, one call per run of sprites sharing a texture.
    void DrawBatch(SpriteBatch batch, DynamicBuffer<SpriteInstance> buffer, double time)
    {
        if (batch.isEmpty) return;
        var view = buffer.Upload(batch.instances);
        var context = gpu.context;
        var uniforms = new SpriteUniforms(viewSize.toFloat(), (float)(time % 3600), (float)opacity);
        context.UpdateSubresource(in uniforms, gpu.spriteUniforms);
        context.VSSetShader(gpu.spriteVertex);
        context.PSSetShader(gpu.spritePixel);
        context.VSSetConstantBuffers(0, new[] { gpu.spriteUniforms, gpu.spriteRun });
        context.PSSetConstantBuffers(0, new[] { gpu.spriteUniforms, gpu.spriteRun });
        context.VSSetShaderResource(0, view);
        context.PSSetSampler(0, gpu.linearSampler);
        var white = gpu.textures.white;
        foreach (var run in batch.runs)
        {
            var constants = new SpriteRunConstants((uint)run.start);
            context.UpdateSubresource(in constants, gpu.spriteRun);
            context.PSSetShaderResource(1, (run.texture ?? white).view);
            context.DrawInstanced(4, (uint)run.count, 0, 0);
        }
    }

    void StepOpacity(double dt)
    {
        var step = dt / fadeDuration;
        if (opacity < targetOpacity) opacity = Math.Min(targetOpacity, opacity + step);
        else if (opacity > targetOpacity) opacity = Math.Max(targetOpacity, opacity - step);
    }

    public void Dispose()
    {
        effectBuffer.Dispose();
        spriteBuffer.Dispose();
        chunkBuffer.Dispose();
        pileBuffer.Dispose();
        flakeView.Dispose();
        flakeBuffer.Dispose();
    }
}
