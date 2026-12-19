// Twin of Sources/CozyApp/Toys/ToySprites.swift
using CozyKit;

namespace SkyDrift;

/// Turns placed toys into sprites: contact shadows, the pictures, bulb glows on the tree, and the
/// campfire's warm light, flame and embers. Light comes from the upper left in every picture.
internal static class ToySprites
{
    internal struct Textures
    {
        public Texture? tree;
        public Texture? felled;
        public Texture? stump;
        public Texture? gift;
        public Texture? logs;
        public Texture? flame;
    }

    public static void append(ToyDrawable toy, Float2 @base, double time, List<ToySystem.Bulb> bulbs,
                              Textures textures, SpriteBatch into)
    {
        var batch = into;
        var a = (float)toy.alpha;
        float w = (float)toy.size.x, h = (float)toy.size.y;
        switch (toy.kind)
        {
            case ToyKind.tree:
            {
                if (textures.tree is not Texture tree) return;
                if (toy.felled != 0)
                {
                    appendFelledTree(@base, h, (float)toy.felled, a, textures, batch);
                    return;
                }
                var tilt = (float)toy.tilt + treeSway(time, toy.tilt);
                var middle = treePoint(new Float2(0.5f, 0.5f), @base, new Float2(w, h), tilt);
                var lying = MathF.Abs(MathF.Sin(tilt));
                if (!toy.carried)
                {
                    shadow(new Float2(middle.x, @base.y), w * 0.62f + h * 0.5f * lying, MathF.Max(8, h * 0.06f),
                           0.5f * a, batch);
                }
                batch.add(new SpriteInstance(center: middle, size: new Float2(w, h), mode: SpriteInstance.Mode.texture,
                                             color: new Float4(1, 1, 1, a), rotation: -tilt), tree);
                break;
            }

            case ToyKind.gift:
            {
                if (textures.gift is not Texture gift) return;
                shadow(@base, w * 1.05f, MathF.Max(6, h * 0.16f), 0.5f * a, batch);
                batch.add(new SpriteInstance(center: new Float2(@base.x, @base.y + h / 2), size: new Float2(w, h),
                                             mode: SpriteInstance.Mode.texture, color: new Float4(1, 1, 1, a)), gift);
                break;
            }

            case ToyKind.campfire:
            {
                var flicker = (float)(0.82 + 0.10 * Math.Sin(time * 7.3) + 0.06 * Math.Sin(time * 13.1 + 1.7) + 0.04 * Math.Sin(time * 23.7 + 0.3));
                // Warm light on the snow and the desktop around the fire.
                batch.add(new SpriteInstance(center: new Float2(@base.x, @base.y + h * 0.45f), size: new Float2(w * 2.8f, h * 2.6f),
                                             mode: SpriteInstance.Mode.glow, color: new Float4(1, 0.45f, 0.12f, 0.6f * flicker * a)));
                shadow(new Float2(@base.x, @base.y + h * 0.04f), w * 1.05f, h * 0.2f, 0.3f * a, batch);

                // The flame sits in the teepee; the logs drawn after it hide its base.
                var flameBottom = @base.y + h * 0.2f;
                if (textures.flame is Texture flame)
                {
                    float fw = w * 0.56f, fh = fw / (float)ToySystem.flameAspect;
                    batch.add(new SpriteInstance(center: new Float2(@base.x, flameBottom + fh / 2), size: new Float2(fw, fh),
                                                 mode: SpriteInstance.Mode.lumaKey, color: new Float4(1, 1, 1, a)), flame);
                }
                else
                {
                    float[] offsets = [-0.1f, 0.08f, 0];
                    for (int i = 0; i < offsets.Length; i++)
                    {
                        float fw = w * (i == 2 ? 0.42f : 0.3f), fh = h * (i == 2 ? 1.25f : 0.9f);
                        batch.add(new SpriteInstance(center: new Float2(@base.x + w * offsets[i], flameBottom + fh / 2), size: new Float2(fw, fh),
                                                     mode: SpriteInstance.Mode.flame, color: new Float4(1, 1, 1, a), p2: i * 0.37f));
                    }
                }
                if (textures.logs is Texture logs)
                {
                    batch.add(new SpriteInstance(center: new Float2(@base.x, @base.y + h / 2), size: new Float2(w, h),
                                                 mode: SpriteInstance.Mode.texture, color: new Float4(1, 1, 1, a)), logs);
                }
                // A soft orange wash over the logs, pulsing with the flame.
                batch.add(new SpriteInstance(center: new Float2(@base.x, @base.y + h * 0.4f), size: new Float2(w * 0.9f, h * 0.9f),
                                             mode: SpriteInstance.Mode.glow, color: new Float4(1, 0.5f, 0.15f, 0.35f * flicker * a)));
                embers(new Float2(@base.x, flameBottom + h * 0.3f), w, h, time, a, batch);
                break;
            }
        }
    }

    public static void appendLights(LightsDrawable @string, Float2 origin, double time, Texture? bulb,
                                    SpriteBatch into, bool show = false)
    {
        var batch = into;
        var count = @string.lights.bulbs.Count;
        float bulbLevel(int i, float seed) =>
            show ? LightShow.level(index: i, count: count, time: time) : Twinkle.level(time, seed);
        var wire = @string.lights.wire;
        var wireColour = new Float4(0.09f, 0.1f, 0.09f, 0.95f);
        for (int i = 1; i < Math.Max(1, wire.Count); i++)
        {
            if (!@string.segmentVisible[i - 1]) continue;
            batch.add(SpriteInstance.line(origin + wire[i - 1], origin + wire[i], 1.3f, wireColour));
        }
        // Glows first, so a neighbour's glow never washes over a bulb.
        for (int i = 0; i < count; i++)
        {
            if (!@string.bulbVisible[i]) continue;
            var b = @string.lights.bulbs[i];
            var level = bulbLevel(i, b.seed);
            var c = LightString.palette[b.colour];
            batch.add(new SpriteInstance(center: origin + b.position - new Float2(0, 6), size: Float2.repeating(30),
                                         mode: SpriteInstance.Mode.glow, color: new Float4(c.x, c.y, c.z, 0.85f * level)));
        }
        for (int i = 0; i < count; i++)
        {
            if (!@string.bulbVisible[i]) continue;
            var b = @string.lights.bulbs[i];
            var level = bulbLevel(i, b.seed);
            var c = LightString.palette[b.colour];
            var brightness = 0.45f + 0.65f * level;
            var tint = new Float4(MathF.Min(1, c.x * brightness + 0.15f * level), MathF.Min(1, c.y * brightness + 0.15f * level),
                                  MathF.Min(1, c.z * brightness + 0.15f * level), 1);
            // The bulb hangs from its socket at `position`; turn it about that point.
            var hang = new Float2(MathF.Sin(b.tilt) * 7, -MathF.Cos(b.tilt) * 7);
            batch.add(new SpriteInstance(center: origin + b.position + hang, size: new Float2(7, 14), mode: SpriteInstance.Mode.texture,
                                         color: tint, rotation: b.tilt), bulb);
        }
    }

    /// A snowball, or a snowman when `role` says which part of a stack it is.
    internal enum SnowmanPart { none, bottom, middle, head }

    /// `appear` grows the face, buttons and arms in when a snowman has just been finished.
    public static void appendSnowball(Snowball ball, Float2 centre, SnowmanPart part, bool onSurface,
                                      Texture? carrot, SpriteBatch into, float appear = 1)
    {
        var batch = into;
        var r = (float)ball.radius;
        if (onSurface)
        {
            shadow(new Float2(centre.x + r * 0.15f, centre.y - r * 0.95f), r * 2.3f, MathF.Max(5, r * 0.4f), 0.4f, batch);
        }
        batch.add(new SpriteInstance(center: centre, size: Float2.repeating(r * 2), mode: SpriteInstance.Mode.snowBall,
                                     p2: (float)ball.roll, p3: ball.seed));
        var coal = new Float4(0.08f, 0.08f, 0.09f, 1);
        var wood = new Float4(0.3f, 0.19f, 0.1f, 1);
        var a = MathF.Max(0, appear);
        if (!(a > 0.02f)) return;
        switch (part)
        {
            case SnowmanPart.none:
            case SnowmanPart.bottom:
                break;
            case SnowmanPart.middle:
                for (int i = 0; i < 3; i++)
                {
                    batch.add(new SpriteInstance(center: centre + new Float2(0, r * (0.45f - i * 0.42f)),
                                                 size: Float2.repeating(r * 0.16f * a), mode: SpriteInstance.Mode.disc, color: coal));
                }
                // Stick arms with a twig each.
                foreach (var side in new float[] { -1, 1 })
                {
                    var shoulder = centre + new Float2(side * r * 0.8f, r * 0.25f);
                    var hand = shoulder + new Float2(side * r * 1.3f, r * 0.75f) * a;
                    batch.add(SpriteInstance.line(shoulder, hand, MathF.Max(1.6f, r * 0.09f), wood));
                    var fork = shoulder + (hand - shoulder) * 0.72f;
                    batch.add(SpriteInstance.line(fork, fork + new Float2(side * r * 0.12f, r * 0.4f) * a, MathF.Max(1.2f, r * 0.06f), wood));
                }
                break;
            case SnowmanPart.head:
                foreach (var side in new float[] { -1, 1 })
                {
                    batch.add(new SpriteInstance(center: centre + new Float2(side * r * 0.34f, r * 0.24f),
                                                 size: Float2.repeating(r * 0.2f * a), mode: SpriteInstance.Mode.disc, color: coal));
                }
                for (int i = 0; i < 5; i++)
                {
                    var t = i / 4f - 0.5f;
                    batch.add(new SpriteInstance(center: centre + new Float2(t * r * 0.9f, -r * 0.42f + t * t * r * 0.5f),
                                                 size: Float2.repeating(r * 0.11f * a), mode: SpriteInstance.Mode.disc, color: coal));
                }
                if (carrot is not null)
                {
                    // The carrot grows out from the face.
                    batch.add(new SpriteInstance(center: centre + new Float2(r * 0.05f + r * 0.5f * a, -r * 0.02f),
                                                 size: new Float2(r * 1.0f * a, r * 0.3f * a), mode: SpriteInstance.Mode.texture, rotation: -0.12f),
                              carrot);
                }
                break;
        }
    }

    /// Where a point of the tree picture (fractions, x from the left, y up from the bottom) is drawn,
    /// for a tree standing at `base` (bottom centre) and leaning by `tilt` (radians, positive to the
    /// right). It leans about the edge of its base on the side it leans to, so lying down it rests
    /// on its widest branches. The tree, its ornaments and whoever carries it share this.
    public static Float2 treePoint(Float2 f, Float2 @base, Float2 size, float tilt)
    {
        var pivot = new Float2(@base.x + MathF.Max(-1, MathF.Min(1, tilt / 0.3f)) * size.x * 0.45f, @base.y);
        var p = new Float2(@base.x + (f.x - 0.5f) * size.x, @base.y + f.y * size.y);
        float c = MathF.Cos(-tilt), s = MathF.Sin(-tilt);
        var d = p - pivot;
        return pivot + new Float2(d.x * c - d.y * s, d.x * s + d.y * c);
    }

    /// The standing tree sways a little, as if in a breeze; knocked over, it lies still.
    public static float treeSway(double time, double tilt)
    {
        if (!(Math.Abs(tilt) < 0.4)) return 0;
        return (float)(0.014 * Math.Sin(time * 1.15) + 0.006 * Math.Sin(time * 2.7 + 1.3));
    }

    /// Felled by the yeti: the stump stays in the stand and the tree lies beside it, top away from him.
    static void appendFelledTree(Float2 @base, float h, float direction, float a, Textures textures, SpriteBatch batch)
    {
        var scale = h / 720;
        if (textures.felled is Texture felled)
        {
            var pic = RaidArt.picture("tree2_felled");
            var size = new Float2((float)pic.size.x * scale, (float)pic.size.y * scale);
            // The cut end lies by the stump; the picture's top points right.
            var x = @base.x + direction * size.x * 0.48f;
            shadow(new Float2(x, @base.y), size.x * 0.9f, MathF.Max(8, size.y * 0.12f), 0.4f * a, batch);
            var sprite = new SpriteInstance(center: new Float2(x, @base.y + size.y / 2 - 2), size: size, mode: SpriteInstance.Mode.texture,
                                            color: new Float4(1, 1, 1, a));
            if (direction < 0) sprite.flipX();
            batch.add(sprite, felled);
        }
        if (textures.stump is Texture stump)
        {
            var pic = RaidArt.picture("tree2_stump");
            var size = new Float2((float)pic.size.x * scale, (float)pic.size.y * scale);
            var x = @base.x + (0.5f - (float)pic.anchor.x) * size.x;
            batch.add(new SpriteInstance(center: new Float2(x, @base.y + size.y / 2), size: size, mode: SpriteInstance.Mode.texture,
                                         color: new Float4(1, 1, 1, a)), stump);
        }
    }

    /// One ornament hanging from `hook` (screen-local), swung by `swing`; the star stands on its hook,
    /// turned with the tree by `standTilt`. `scale` is points per picture pixel.
    public static void appendOrnament(Ornament ornament, Float2 hook, float scale, float standTilt, float alpha,
                                      bool glow, Texture texture, SpriteBatch into)
    {
        var batch = into;
        var pic = RaidArt.picture(ornament.kind.file);
        var size = new Float2((float)pic.size.x * scale, (float)pic.size.y * scale);
        var offset = new Float2((float)(0.5 - pic.anchor.x) * size.x, (float)(0.5 - pic.anchor.y) * size.y);
        var angle = ornament.isTopper ? -standTilt : (float)ornament.swing;
        float c = MathF.Cos(angle), s = MathF.Sin(angle);
        var centre = hook + new Float2(offset.x * c - offset.y * s, offset.x * s + offset.y * c);
        if (glow)
        {
            batch.add(new SpriteInstance(center: centre, size: size * 1.8f, mode: SpriteInstance.Mode.glow,
                                         color: new Float4(1, 0.92f, 0.65f, 0.55f * alpha)));
        }
        batch.add(new SpriteInstance(center: centre, size: size, mode: SpriteInstance.Mode.texture, color: new Float4(1, 1, 1, alpha),
                                     rotation: angle), texture);
    }

    static void shadow(Float2 at, float width, float height, float alpha, SpriteBatch into)
    {
        var @base = at;
        into.add(new SpriteInstance(center: new Float2(@base.x, @base.y + height * 0.15f), size: new Float2(width, height),
                                    mode: SpriteInstance.Mode.shadow, color: new Float4(0, 0, 0, alpha)));
    }

    /// Sparks rising from the fire. Stateless: each one's position is a function of time.
    static void embers(Float2 @base, float width, float height, double time, float alpha, SpriteBatch batch)
    {
        const int count = 16;
        for (int i = 0; i < count; i++)
        {
            var seed = i * 0.6180339887;
            var life = 1.6 + (seed * 7) % 1 * 1.2;
            var phase = ((time / life) + seed) % 1;
            var rise = (float)phase * height * 1.9f;
            var drift = (float)(Math.Sin(time * 1.7 + seed * 11) * 0.12 + (seed * 3) % 1 * 0.3 - 0.15) * width;
            var fade = (float)(1 - phase) * (float)Math.Min(1, phase * 8);
            var twinkle = (float)(0.6 + 0.4 * Math.Sin(time * 17 + seed * 29));
            var size = (float)(1.6 + (seed * 13) % 1 * 1.6);
            var p = new Float2(@base.x + drift * (float)phase, @base.y + rise);
            batch.add(new SpriteInstance(center: p, size: Float2.repeating(size * 3), mode: SpriteInstance.Mode.glow,
                                         color: new Float4(1, 0.5f, 0.12f, fade * twinkle * alpha)));
            batch.add(new SpriteInstance(center: p, size: Float2.repeating(size), mode: SpriteInstance.Mode.disc,
                                         color: new Float4(1, 0.78f, 0.4f, fade * twinkle * alpha)));
        }
    }
}
