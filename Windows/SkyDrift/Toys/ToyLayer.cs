// The toy-drawing part of Sources/CozyApp/Snow/SnowRenderer.swift (`buildToySprites`, `appendOrnaments`,
// `appendLeafBlower`, `ploughArt` and `appendSanta`), as a sprite layer.
using CozyKit;

namespace SkyDrift;

/// Draws the toys on every screen: the lights, the snowballs and snowmen, Santa and his presents, the
/// plough or the leaf blower, the tree, the gift and the campfire, then the ornaments, in the Mac's
/// order. Register it first in `SnowRenderer.toyLayers` (before the extras, play and the companion,
/// as the Mac draws them). Hats and scarves are drawn by PlaySystem, after every ball.
internal sealed class ToyLayer : ISpriteLayer
{
    public readonly ToySystem toys;

    public ToyLayer(ToySystem toys) => this.toys = toys;

    public void step(double now) => toys.step(now);

    public void appendSprites(SpriteBatch into, Rect screen, double now, TextureLibrary textures)
    {
        var sprites = into;
        var maxExtrapolation = SnowRenderer.maxExtrapolation;
        var displayLead = SnowRenderer.displayLead;
        if (toys.lights.Count > 0 && (textures.texture("bulb") ?? ProceduralArt.bulb(textures)) is Texture bulb)
        {
            foreach (var @string in toys.lights)
            {
                var origin = new Float2((float)(@string.origin.x - screen.minX), (float)(@string.origin.y - screen.minY));
                if (!(origin.y > -20 && origin.y < (float)screen.height + 20)) continue;
                if (@string.velocity != Float2.zero)
                {
                    var age = now - @string.timestamp;
                    if (age < maxExtrapolation) origin += @string.velocity * (float)(age + displayLead);
                }
                ToySprites.appendLights(@string, origin, now, bulb, sprites, show: toys.lightShow);
            }
        }
        if (!toys.snowballs.isEmpty)
        {
            var snowmen = toys.snowballs.snowmen;
            var parts = new Dictionary<int, ToySprites.SnowmanPart>();
            var appear = new Dictionary<int, float>();
            foreach (var stack in snowmen)
            {
                parts[stack[0]] = ToySprites.SnowmanPart.bottom;
                parts[stack[1]] = ToySprites.SnowmanPart.middle;
                parts[stack[2]] = ToySprites.SnowmanPart.head;
                var grown = toys.snowmanAppear(stack, now);
                foreach (var id in stack) appear[id] = grown;
            }
            var carrot = snowmen.Count == 0 ? null : ProceduralArt.carrot(textures);
            var held = toys.snowballs.heldID;
            foreach (var ball in toys.snowballs.balls)
            {
                var centre = new Float2((float)(ball.position.x - screen.minX), (float)(ball.position.y - screen.minY));
                var r = (float)ball.radius * 3;
                if (!(centre.x > -r && centre.x < (float)screen.width + r && centre.y > -r && centre.y < (float)screen.height + r)) continue;
                var onSurface = ball.support is Snowball.Support.Surface;
                var radius = (float)ball.radius;
                if (ball.id == toys.dropTarget)
                {
                    // Where a carried ball will go: a warm glow that pulses.
                    var pulse = (float)(0.7 + 0.3 * Math.Sin(now * 7));
                    sprites.add(new SpriteInstance(center: centre, size: Float2.repeating(radius * 3.4f), mode: SpriteInstance.Mode.glow,
                                                   color: new Float4(1, 0.88f, 0.5f, 0.9f * pulse)));
                }
                else if (ball.id == toys.hoveredBall || ball.id == held)
                {
                    // Under the pointer: it can be picked up.
                    sprites.add(new SpriteInstance(center: centre, size: Float2.repeating(radius * 3.1f), mode: SpriteInstance.Mode.glow,
                                                   color: new Float4(0.78f, 0.9f, 1, ball.id == held ? 0.4f : 0.6f)));
                }
                ToySprites.appendSnowball(ball, centre, parts.GetValueOrDefault(ball.id, ToySprites.SnowmanPart.none), onSurface,
                                          carrot, sprites, appear: appear.TryGetValue(ball.id, out var a) ? a : 1);
            }
            // Hat, scarf and whatever the snowman holds are drawn by PlaySystem, after every ball.
        }
        appendSanta(sprites, screen, now, textures);
        if (toys.plough is ToySystem.PloughRun blower && blower.leafBlower)
        {
            appendLeafBlower(sprites, blower, screen, now, textures);
        }
        else if (toys.plough is ToySystem.PloughRun run && ploughArt(textures) is Texture art)
        {
            var size = ToySystem.ploughSize.toFloat();
            float x = (float)(run.x - screen.minX), y = (float)(run.baseY - screen.minY);
            var bounce = (float)(Math.Sin(now * 19) * 0.6);
            var blade = x + size.x / 2 * (float)run.direction;
            // The mound of snow ahead of the blade: the top half of a snow ball, sunk into the ground.
            float mw = (float)toys.moundWidth(run.mound), mh = (float)toys.moundHeight(run.mound);
            sprites.add(new SpriteInstance(center: new Float2(x, y + 3), size: new Float2(size.x * 0.95f, 12), mode: SpriteInstance.Mode.shadow,
                                           color: new Float4(0, 0, 0, 0.45f)));
            sprites.add(new SpriteInstance(center: new Float2(x, y + size.y / 2 + bounce), size: size, mode: SpriteInstance.Mode.texture), art);
            sprites.add(new SpriteInstance(center: new Float2(blade + mw * 0.32f * (float)run.direction, y), size: new Float2(mw, mh * 2),
                                           mode: SpriteInstance.Mode.snowBall, p2: (float)(run.x / 40), p3: 0.42f));
            // Amber beacon on the cab roof.
            var flash = (float)Math.Max(0, Math.Sin(now * 6));
            sprites.add(new SpriteInstance(center: new Float2(x - size.x * 0.31f, y + size.y * 0.96f + bounce), size: Float2.repeating(46),
                                           mode: SpriteInstance.Mode.glow, color: new Float4(1, 0.62f, 0.1f, 0.9f * flash)));
        }
        if (toys.drawables.Count == 0)
        {
            appendOrnaments(sprites, screen, now, textures);
            return;
        }
        var pictures = new ToySprites.Textures();
        foreach (var toy in toys.drawables)
        {
            switch (toy.kind)
            {
                case ToyKind.tree:
                    pictures.tree = textures.texture("tree");
                    if (toy.felled != 0)
                    {
                        pictures.felled = textures.texture("tree2_felled");
                        pictures.stump = textures.texture("tree2_stump");
                    }
                    break;
                case ToyKind.gift: pictures.gift = textures.texture("gift"); break;
                case ToyKind.campfire:
                    pictures.logs = textures.texture("campfire_logs");
                    pictures.flame = toys.flameTexture(now, textures);
                    break;
            }
        }
        foreach (var toy in toys.drawables)
        {
            var @base = new Float2((float)(toy.@base.x - screen.minX), (float)(toy.@base.y - screen.minY));
            var reach = (float)Math.Max(toy.size.x, toy.size.y) * 2;
            if (!(@base.x > -reach && @base.x < (float)screen.width + reach &&
                  @base.y > -reach && @base.y < (float)screen.height + reach)) continue;
            if (toy.velocity != Float2.zero)
            {
                var age = now - toy.timestamp;
                if (age < maxExtrapolation) @base += toy.velocity * (float)(age + displayLead);
            }
            ToySprites.append(toy, @base, now, toys.bulbs, pictures, sprites);
        }
        appendOrnaments(sprites, screen, now, textures);
    }

    /// The ornaments: on the tree they move with it (and its sway); anywhere else they hang where
    /// they were put. The one under the pointer glows.
    void appendOrnaments(SpriteBatch sprites, Rect screen, double now, TextureLibrary textures)
    {
        if (toys.ornaments.isEmpty) return;
        var origin = new Float2((float)screen.minX, (float)screen.minY);
        (Float2 @base, Float2 size, float tilt, float alpha)? tree = null;
        foreach (var t in toys.drawables)
        {
            if (t.kind != ToyKind.tree) continue;
            if (t.felled == 0)
            {
                var @base = t.@base.toFloat() - origin;
                if (t.velocity != Float2.zero)
                {
                    var age = now - t.timestamp;
                    if (age < SnowRenderer.maxExtrapolation) @base += t.velocity * (float)(age + SnowRenderer.displayLead);
                }
                tree = (@base, t.size.toFloat(), (float)t.tilt + ToySprites.treeSway(now, t.tilt), (float)t.alpha);
            }
            break;
        }
        foreach (var o in toys.ornaments.ornaments)
        {
            if (textures.texture(o.kind.file) is not Texture texture) continue;
            Float2 hook;
            float alpha, tilt;
            if (o.onTree)
            {
                if (tree is not { } t) continue;
                hook = ToySprites.treePoint(o.hook.toFloat(), t.@base, t.size, t.tilt);
                alpha = t.alpha;
                tilt = t.tilt;
            }
            else
            {
                hook = o.hook.toFloat() - origin;
                alpha = 1;
                tilt = 0;
            }
            if (!(hook.x > -80 && hook.x < (float)screen.width + 80 && hook.y > -80 && hook.y < (float)screen.height + 80)) continue;
            ToySprites.appendOrnament(o, hook, (float)toys.ornamentScale(o), tilt, alpha,
                                      glow: o.id == toys.hoveredOrnament || o.id == toys.heldOrnament,
                                      texture, sprites);
        }
    }

    /// Autumn's "plough": a gardener walking along the bottom with a leaf blower, two steps a second.
    void appendLeafBlower(SpriteBatch sprites, ToySystem.PloughRun run, Rect screen, double now, TextureLibrary textures)
    {
        var step = (int)(now * 3.4) % 2;
        if ((textures.texture(step == 0 ? "leafblower_walk1" : "leafblower_walk2") ?? textures.texture("leafblower_walk1"))
            is not Texture art) return;
        var size = ToySystem.leafBlowerSize.toFloat();
        float x = (float)(run.x - screen.minX), y = (float)(run.baseY - screen.minY);
        var bob = (float)(Math.Abs(Math.Sin(now * Math.PI * 3.4)) * 1.6);
        var facing = (float)run.direction;
        sprites.add(new SpriteInstance(center: new Float2(x, y + 2), size: new Float2(size.x * 0.9f, 9), mode: SpriteInstance.Mode.shadow,
                                       color: new Float4(0, 0, 0, 0.4f)));
        sprites.add(new SpriteInstance(center: new Float2(x, y + size.y / 2 + bob), size: new Float2(size.x * facing, size.y),
                                       mode: SpriteInstance.Mode.texture), art);
        // A faint rush of air from the nozzle, flickering.
        var nozzle = new Float2(x + ((float)ToySystem.leafBlowerNozzle.x - 0.5f) * size.x * facing,
                                y + (float)ToySystem.leafBlowerNozzle.y * size.y + bob);
        for (int i = 0; i < 5; i++)
        {
            var t = (float)((now * 2.6 + i * 0.2) % 1);
            var p = nozzle + new Float2(facing * (8 + t * 70), -t * 26 + (float)Math.Sin(now * 9 + i) * 3);
            sprites.add(new SpriteInstance(center: p, size: Float2.repeating(10 + t * 26), mode: SpriteInstance.Mode.glow,
                                           color: new Float4(0.92f, 0.95f, 1, 0.16f * (1 - t))));
        }
    }

    /// The snowcat picture, or the drawn stand-in if the picture is missing. EffectsSystem's bury
    /// effect draws the same plough.
    public static Texture? ploughArt(TextureLibrary textures) =>
        textures.texture("plough") ?? ProceduralArt.plough(textures);

    /// Santa's sleigh crossing the top of the screen, and the presents it has dropped.
    void appendSanta(SpriteBatch sprites, Rect screen, double now, TextureLibrary textures)
    {
        if (toys.sleigh is ToySystem.SleighRun run && textures.texture("sleigh") is Texture art)
        {
            var size = ToySystem.sleighSize.toFloat();
            var bob = (float)Math.Sin(now * 2.1) * 7;
            var centre = new Float2((float)(run.x - screen.minX), (float)(run.y - screen.minY) + bob);
            if (centre.x > -size.x && centre.x < (float)screen.width + size.x)
            {
                // A soft warm glow from the lantern and the sparkles behind.
                sprites.add(new SpriteInstance(center: centre + new Float2(-size.x * 0.3f, -size.y * 0.1f), size: new Float2(size.x * 0.7f, size.y),
                                               mode: SpriteInstance.Mode.glow, color: new Float4(1, 0.85f, 0.5f, 0.18f)));
                sprites.add(new SpriteInstance(center: centre, size: size, mode: SpriteInstance.Mode.texture,
                                               rotation: (float)Math.Cos(now * 2.1) * 0.025f), art);
            }
        }
        if (toys.presents.Count == 0 || textures.texture("gift") is not Texture gift) return;
        float h = (float)ToySystem.presentHeight, w = h * (float)ToySystem.giftAspect;
        foreach (var present in toys.presents)
        {
            var alpha = toys.presentAlpha(present, now);
            if (!(alpha > 0)) continue;
            var @base = new Float2((float)(present.position.x - screen.minX), (float)(present.position.y - screen.minY));
            if (!(@base.x > -w && @base.x < (float)screen.width + w && @base.y > -h * 2 && @base.y < (float)screen.height + h)) continue;
            if (present.velocity != Float2.zero)
            {
                var age = now - toys.snapshotTime;
                if (age < SnowRenderer.maxExtrapolation) @base += present.velocity * (float)(age + SnowRenderer.displayLead);
            }
            var landed = present.landedAt is not null;
            if (landed)
            {
                sprites.add(new SpriteInstance(center: new Float2(@base.x, @base.y + 2), size: new Float2(w * 1.1f, 6), mode: SpriteInstance.Mode.shadow,
                                               color: new Float4(0, 0, 0, 0.4f * alpha)));
            }
            sprites.add(new SpriteInstance(center: new Float2(@base.x, @base.y + h / 2), size: new Float2(w, h), mode: SpriteInstance.Mode.texture,
                                           color: new Float4(1, 1, 1, alpha), rotation: landed ? 0 : present.tilt), gift);
        }
    }
}
