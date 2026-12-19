// The effect-drawing part of Sources/CozyApp/Snow/SnowRenderer.swift (`scrape`, `buildEffectSprites`,
// `buildBury`), with the per-screen frost mask it keeps.
using CozyKit;

namespace SkyDrift;

/// Draws the bury-and-dig-out sequence and frost on one screen, over the falling snow. One per screen
/// (each keeps its own frost mask and its texture); they share one `EffectsSystem`.
/// Register it in that screen renderer's `overLayers`, first (before `WeatherLayers`): on the Mac the
/// effects are the last thing the Metal pass draws, and the Core Animation weather layers sit over it.
internal sealed class EffectsLayer : ISpriteLayer, IDisposable
{
    readonly EffectsSystem effects;
    FrostMask? frostMask;
    Texture? frostTexture;
    int frostSession = -1;
    /// This screen's size in points, as of the last frame (the Mac's `viewSize`).
    Double2 viewSize;

    public EffectsLayer(EffectsSystem effects)
    {
        this.effects = effects;
    }

    public void step(double now)
    {
        // The Mac steps the effects only while one runs; repeats within a frame change nothing.
        if (effects.isActive) effects.step(now);
    }

    /// Scrape frost along a drag, in this screen's points (y up): `ScreenOverlay.onDrag`.
    public void scrape(Double2 from, Double2 to)
    {
        if (frostMask is null) return;
        frostMask.scrape(from, to, radius: 30);
    }

    public void appendSprites(SpriteBatch effectSprites, Rect screen, double now, TextureLibrary textures)
    {
        if (!effects.isActive) return;
        viewSize = new Double2(screen.width, screen.height);
        float w = (float)viewSize.x, h = (float)viewSize.y;
        var fade = effects.cancelFade(now);
        switch (effects.effect)
        {
            case EffectsSystem.Effect.Bury(var start):
                buildBury(now - start, w, h, fade, effects.timeline, now, textures, effectSprites);
                break;
            case EffectsSystem.Effect.Frost:
                if (frostSession != effects.session || frostMask is null)
                {
                    frostSession = effects.session;
                    frostMask = new FrostMask(new Double2(w, h));
                    frostTexture?.Dispose();
                    frostTexture = textures.makeMask(frostMask.width, frostMask.height);
                }
                if (frostMask is { } mask && frostTexture is { } texture)
                {
                    if (mask.dirty)
                    {
                        textures.UpdateMask(texture, mask.values);
                        mask.markClean();
                    }
                    var level = effects.frostLevel(now) * fade;
                    effectSprites.add(new SpriteInstance(new Float2(w / 2, h / 2), new Float2(w, h), SpriteInstance.Mode.frost,
                                                         color: new Float4(1, 1, 1, level)), texture);
                }
                break;
            case null:
                break;
        }
    }

    void buildBury(double t, float w, float h, float alpha, BuryTimeline timeline, double now, TextureLibrary textures,
                   SpriteBatch effectSprites)
    {
        var white = new Float4(1, 1, 1, alpha);
        var wavyTop = (float)SpriteInstance.WavyEdges.top.rawValue;
        switch (timeline.phase(t))
        {
            case BuryTimeline.Phase.Rising(var progress):
            {
                var eased = (float)(progress * progress * (3 - 2 * progress));
                var top = (h + 40) * eased;
                if (!(top > 1)) return;
                effectSprites.add(new SpriteInstance(new Float2(w / 2, top / 2 - 10), new Float2(w + 60, top + 20),
                                                     SpriteInstance.Mode.snowSheet, color: white, p2: 0.37f, p3: wavyTop));
                break;
            }
            case BuryTimeline.Phase.Whiteout:
                effectSprites.add(new SpriteInstance(new Float2(w / 2, h / 2), new Float2(w + 60, h + 60),
                                                     SpriteInstance.Mode.snowSheet, color: white, p2: 0.37f, p3: 0));
                break;
            case BuryTimeline.Phase.Clearing:
            {
                var bandHeight = h / 3;
                // The snowcat picture. (The Mac falls back to ProceduralArt.plough if it is missing; it is bundled.)
                var plough = textures.texture("plough");
                for (int band = 0; band < 3; band++)
                {
                    var (progress, rightToLeft) = timeline.bandProgress(band, t);
                    if (BuryTimeline.coveredRange(w, progress, rightToLeft) is not { } range) continue;
                    var bottom = h - (band + 1) * bandHeight;
                    float x0 = (float)range.lowerBound, x1 = (float)range.upperBound;
                    SpriteInstance.WavyEdges flags = 0;
                    if (progress > 0)
                    {
                        if (rightToLeft) flags |= SpriteInstance.WavyEdges.right; else flags |= SpriteInstance.WavyEdges.left;
                    }
                    if (!flags.HasFlag(SpriteInstance.WavyEdges.left)) x0 -= 30;
                    if (!flags.HasFlag(SpriteInstance.WavyEdges.right)) x1 += 30;
                    effectSprites.add(new SpriteInstance(new Float2((x0 + x1) / 2, bottom + bandHeight / 2),
                                                         new Float2(x1 - x0, bandHeight + 24), SpriteInstance.Mode.snowSheet, color: white,
                                                         p2: 0.21f * (band + 1), p3: flags.rawValue));
                    // The big plough at the cut edge while this band clears.
                    if (progress > 0 && progress < 1 && plough is not null)
                    {
                        float ph = bandHeight * 0.62f, pw = ph * 480 / 259;
                        var edge = rightToLeft ? x1 : x0;
                        var centreX = rightToLeft ? edge + pw * 0.5f : edge - pw * 0.5f;
                        var sprite = new SpriteInstance(new Float2(centreX, bottom + 10 + ph / 2), new Float2(pw, ph),
                                                        SpriteInstance.Mode.texture, color: white);
                        if (rightToLeft) sprite.flipX();
                        effectSprites.add(new SpriteInstance(new Float2(centreX, bottom + 12), new Float2(pw, 16),
                                                             SpriteInstance.Mode.shadow, color: new Float4(0, 0, 0, 0.4f * alpha)));
                        effectSprites.add(sprite, plough);
                        var flash = (float)Math.Max(0, Math.Sin(now * 6));
                        var beaconX = centreX + (rightToLeft ? pw * 0.31f : -pw * 0.31f);
                        effectSprites.add(new SpriteInstance(new Float2(beaconX, bottom + 10 + ph * 0.96f), Float2.repeating(ph * 0.5f),
                                                             SpriteInstance.Mode.glow, color: new Float4(1, 0.62f, 0.1f, 0.9f * flash * alpha)));
                    }
                }
                break;
            }
            case BuryTimeline.Phase.Strips(var fade):
            {
                var stripAlpha = (float)(1 - fade) * alpha;
                var flags = (float)(SpriteInstance.WavyEdges.top | SpriteInstance.WavyEdges.bottom).rawValue;
                for (int i = 1; i <= 2; i++)
                {
                    effectSprites.add(new SpriteInstance(new Float2(w / 2, h * i / 3), new Float2(w + 60, 34),
                                                         SpriteInstance.Mode.snowSheet, color: new Float4(1, 1, 1, stripAlpha),
                                                         p2: 0.5f + i * 0.1f, p3: flags));
                }
                break;
            }
            case BuryTimeline.Phase.Done:
                break;
        }
    }

    public void Dispose()
    {
        frostTexture?.Dispose();
        frostTexture = null;
        frostMask = null;
    }
}
