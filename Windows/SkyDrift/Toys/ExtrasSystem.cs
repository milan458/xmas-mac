// Twin of Sources/CozyApp/Toys/ExtrasSystem.swift
using CozyKit;

namespace SkyDrift;

/// The smaller seasonal touches, shared by every screen's renderer:
/// - snow along the top of the screen with stockings hanging from it, and a puff of snow from it when
///   the computer wakes (the Mac hangs them from the notch);
/// - the advent surprise, sitting on a window top or in the drift;
/// - Seasons mode: autumn leaves and spring petals, which settle on window tops as well as the ground
///   (the top of the taskbar); summer fireflies;
/// - New Year fireworks;
/// - the pointer: a quick move parts the falling snow; passing over snow, leaves or petals on a
///   window top knocks them off, and a quick sweep kicks up the fallen ones; a resting pointer melts
///   the drift under it.
/// Runs on the UI thread. Positions are global points (y up) unless noted.
///
/// Windows differences: there is no notch or menu bar, so the stockings hang from the top edge of the
/// screen (or under a taskbar docked along the top); the ground is the top of the taskbar
/// (`SettledSnow.groundY`), not the bottom of the screen, so the leaves and petals of each screen live in
/// coordinates whose origin is the left end of that screen's ground line ("fall-local"), which is where
/// the Mac's screen-local origin sits relative to its ground.
///
/// Register it in every renderer's `toyLayers`, after the toys and before play and the companion, and
/// assign `cursorUniform` to every renderer's `cursorUniform`.
internal sealed class ExtrasSystem : ISpriteLayer
{
    public bool showStockings = false;
    /// The season's pictures (Seasons mode, out of winter).
    public bool showSeasonPictures = true;
    public (string file, string title)? advent { get; set; }
    Season? _season;
    public Season? season
    {
        get => _season;
        set
        {
            var oldValue = _season;
            _season = value;
            if (_season != oldValue) falls.Clear();
        }
    }
    public double intensity = 0.6;
    public bool cursorPlay = true;
    /// Fireworks are launching (the first minutes of New Year, or a preview).
    public bool fireworksOn = false;
    /// Whether flakes are falling at all (the pointer only parts snow that is there).
    public bool snowing = true;
    /// Rain is falling: it splashes on window tops and the ground, and drips off the ends of window tops.
    public bool raining = false;

    readonly SettledSnow settled;
    /// Each screen's frame and visible frame (`NSScreen.frame`, `visibleFrame`), the primary first.
    List<Rect> screens = new();
    List<Rect> visibleFrames = new();
    WindowSnapshot snapshot = WindowSnapshot.empty;
    double lastStep = -1;
    readonly double startTime = Clock.now;

    // Pointer.
    public Double2 pointer { get; private set; } = Double2.zero;
    double pointerSpeed = 0.0;
    Double2 pointerVelocity = Double2.zero;
    public float pushStrength { get; private set; } = 0;
    double restingSince = 0;
    double lastMelt = 0;

    // Notch snow and the wake puff.
    struct Puff
    {
        public Double2 position;
        public Double2 velocity;
        public double age;
        public float size;
    }
    readonly List<Puff> puffs = new();
    double? stockingsShownAt;

    // Advent.
    uint? adventHost;
    double adventAlpha = 0.0;

    // Seasons, one per screen (index into `screens`).
    readonly Dictionary<int, FlutterFall> falls = new();
    readonly Fireworks fireworks = new(SwiftRandom.random(R.closed(0UL, ulong.MaxValue)));
    readonly RainSplashes splashes = new(SwiftRandom.random(R.closed(0UL, ulong.MaxValue)));

    public ExtrasSystem(SettledSnow settled)
    {
        this.settled = settled;
    }

    /// Reads the screens again (after `Screens.Refresh`).
    public void updateScreens()
    {
        screens = Screens.all.Select(s => s.frame).ToList();
        visibleFrames = Screens.all.Select(s => s.visibleFrame).ToList();
        falls.Clear();
    }

    public void update(WindowSnapshot snapshot)
    {
        this.snapshot = snapshot;
    }

    public bool isActive =>
        showStockings || advent is not null || season is not null || fireworksOn || fireworks.sparks.Count > 0 || puffs.Count > 0
        || (cursorPlay && snowing) || raining || !splashes.isEmpty;

    // MARK: Notch

    /// Where snow sits along the top of a screen. Global coordinates. The Mac uses the bottom edge of
    /// the notch, or a short stretch at the middle of the top edge on screens without one. Windows has
    /// no notch: always the short stretch, from the very top (owner, 17 Dec 2026), or from the bottom
    /// edge of a taskbar docked along the top, with no gap (as under the Mac's opaque menu bar).
    public static (double minX, double maxX, double y, bool isNotch) notchEdge(Rect frame, Rect visibleFrame)
    {
        var width = 190.0;
        var top = frame.maxY;
        var topBarShown = visibleFrame.maxY < frame.maxY - 1;
        if (topBarShown) top = visibleFrame.maxY;
        return (frame.midX - width / 2, frame.midX + width / 2, top, false);
    }

    /// A puff of snow falls out of the notch (on wake and unlock).
    public void puffFromNotch()
    {
        if (!(showStockings || snowing) || screens.Count == 0) return;
        var edge = notchEdge(screens[0], visibleFrames[0]);
        for (int i = 0; i < 34; i++)
        {
            var x = SwiftRandom.random(R.closed(edge.minX, edge.maxX));
            puffs.Add(new Puff
            {
                position = new Double2(x, edge.y - 2),
                velocity = new Double2(SwiftRandom.random(R.closed(-40.0, 40.0)), SwiftRandom.random(R.closed(-60.0, 20.0))),
                age = 0,
                size = SwiftRandom.random(R.closed(2.5f, 6f)),
            });
        }
    }

    // MARK: Step

    /// Every screen's renderer calls this each frame; only the first call per frame does anything.
    public void step(double now)
    {
        // The first step only reads the pointer, so it does not count as a sweep from (0, 0).
        if (lastStep < 0)
        {
            lastStep = now;
            pointer = Pointer.location;
            return;
        }
        var dt = Math.Min(now - lastStep, 0.1);
        if (!(dt > 0.004)) return;
        var gap = now - lastStep;
        lastStep = now;

        stepPointer(dt, now, gap);

        if (puffs.Count > 0)
        {
            var span = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(puffs);
            for (int i = 0; i < span.Length; i++)
            {
                span[i].age += dt;
                span[i].velocity.y -= 260 * dt;
                span[i].velocity.x *= Math.Max(0, 1 - 0.8 * dt);
                span[i].position += span[i].velocity * dt;
            }
            puffs.RemoveAll(p => p.age > 2.4);
        }
        if (showStockings)
        {
            stockingsShownAt ??= now;
        }
        else
        {
            stockingsShownAt = null;
        }

        double adventTarget = advent is null ? 0 : 1;
        adventAlpha = adventTarget > adventAlpha ? Math.Min(1, adventAlpha + dt) : Math.Max(0, adventAlpha - dt * 2);

        if (season is Season s && s != Season.winter && s != Season.summer)
        {
            var surfaces = settled.landingSurfaces;
            // Only a window the user is dragging shakes its leaves off (not a snap or an animation).
            var dragging = Pointer.primaryDown;
            for (int index = 0; index < screens.Count; index++)
            {
                var frame = screens[index];
                var origin = fallOrigin(index);
                if (!falls.TryGetValue(index, out var fall)) fall = makeFall(s);
                fall.step(dt, frame.width, frame.maxY - origin.y,
                          wind: 18 * Math.Sin(now * 0.05), density: intensity,
                          ledges: leafLedges(surfaces, frame, origin, dragging),
                          floor: leafFloor(surfaces, index, frame, origin));
                falls[index] = fall;
            }
        }
        if (raining || !splashes.isEmpty)
        {
            // Window tops count when they are window surfaces (ids from 0 up); the ground splashes but
            // has no corners to drip from.
            var edges = raining ? RainSplashes.edges(settled.landingSurfaces, id => id >= 0) : new List<RainSplashes.Edge>();
            var floorY = (screens.Count > 0 ? screens.Min(f => f.minY) : 0) - 20;
            splashes.step(dt, edges, intensity, raining, floorY);
        }
        if ((fireworksOn || fireworks.sparks.Count > 0) && screens.Count > 0)
        {
            var main = screens[0];
            fireworks.step(dt, main.width, main.height, launching: fireworksOn);
        }
    }

    /// The origin of screen `index`'s leaves and petals in global points: the left end of its ground line
    /// (the top of the taskbar). The Mac's is the screen's bottom-left corner, where its ground is.
    Double2 fallOrigin(int index) => new(screens[index].minX, settled.groundY(index));

    /// The leaf blower's nozzle (global point): the fallen leaves ahead of it lift and tumble away.
    public void blowLeaves(Double2 nozzle, double direction)
    {
        if (season != Season.autumn) return;
        for (int index = 0; index < screens.Count; index++)
        {
            var frame = screens[index];
            var origin = fallOrigin(index);
            if (!(nozzle.x > frame.minX - 200 && nozzle.x < frame.maxX + 200 &&
                  nozzle.y >= origin.y - 10 && nozzle.y < frame.maxY) || !falls.TryGetValue(index, out var fall)) continue;
            var local = nozzle - origin;
            fall.blow(local, direction, reach: 170, strength: 240);
            falls[index] = fall;
        }
    }

    /// The window tops that leaves and petals can land on over one screen, moved into that screen's
    /// fall-local coordinates. (The Mac's Dock is a ledge too; Windows has none.)
    List<FlutterFall.Ledge> leafLedges(IReadOnlyList<LandingSurface> surfaces, Rect frame, Double2 origin, bool dragging)
    {
        // A window top hidden behind others stays in: the leaves on it wait, unseen, until it shows again.
        var ledges = new List<FlutterFall.Ledge>();
        foreach (var surface in surfaces)
        {
            if (SettledSnow.isGround(surface.id) ||
                !(surface.y >= origin.y && surface.y < frame.maxY - 4 &&
                  surface.minX < frame.maxX &&
                  surface.minX + surface.cellCount * surface.cellWidth > frame.minX)) continue;
            var isDock = surface.id == SettledSnow.dockSurfaceID;
            ledges.Add(new FlutterFall.Ledge(screenLocal(surface, origin),
                                             isDock ? FlutterFall.dockCatch : FlutterFall.windowCatch,
                                             dragging && !isDock ? settled.velocity(surface.id) : Double2.zero));
        }
        return ledges;
    }

    /// Where the ground of a screen holds a fallen leaf: all of it (on the Mac, all but in front of the Dock).
    LandingSurface? leafFloor(IReadOnlyList<LandingSurface> surfaces, int screenIndex, Rect frame, Double2 origin)
    {
        foreach (var ground in surfaces)
        {
            if (ground.id != -1 - screenIndex) continue;
            if (!(Math.Abs(ground.minX - frame.minX) < 1 && Math.Abs(ground.y - origin.y) < 1)) return null;
            return screenLocal(ground, origin);
        }
        return null;
    }

    static LandingSurface screenLocal(LandingSurface surface, Double2 origin) =>
        new(surface.id, surface.minX - origin.x, surface.y - origin.y, surface.cellWidth, surface.cellCount, surface.visible);

    /// The pointer passing over leaves or petals on a window top knocks them off; a quick sweep along
    /// the bottom kicks up the fallen ones. Global points.
    void brushLeaves(Double2 from, Double2 to, bool fast)
    {
        if (!(season == Season.autumn || season == Season.spring)) return;
        for (int index = 0; index < screens.Count; index++)
        {
            var frame = screens[index].insetBy(-40, -40);
            if (!(frame.contains(from) || frame.contains(to)) || !falls.TryGetValue(index, out var fall)) continue;
            var origin = fallOrigin(index);
            if (fall.brush(from - origin, to - origin, pointerVelocity, fast) > 0)
            {
                falls[index] = fall;
            }
        }
    }

    static FlutterFall makeFall(Season season)
    {
        switch (season)
        {
            case Season.autumn:
                return new FlutterFall(maxCount: 55, kinds: 8, sizes: R.closed(22.0, 38.0), fallSpeed: 55,
                                       seed: SwiftRandom.random(R.closed(0UL, ulong.MaxValue)));
            default:
                return new FlutterFall(maxCount: 80, kinds: 7, sizes: R.closed(12.0, 22.0), fallSpeed: 38,
                                       seed: SwiftRandom.random(R.closed(0UL, ulong.MaxValue)));
        }
    }

    /// Any mouse button held (`NSEvent.pressedMouseButtons != 0`).
    static bool anyButtonDown =>
        (Native.GetAsyncKeyState(0x01) & 0x8000) != 0 || (Native.GetAsyncKeyState(0x02) & 0x8000) != 0 ||
        (Native.GetAsyncKeyState(0x04) & 0x8000) != 0;

    /// `gap` is the real time since the last step: after a long one (the snow was paused) the pointer
    /// may be anywhere, which is not a sweep.
    void stepPointer(double dt, double now, double gap)
    {
        var current = Pointer.location;
        var previous = pointer;
        if (gap > 0.5) previous = current;
        var moved = current - previous;
        var instant = Math.Sqrt(moved.x * moved.x + moved.y * moved.y) / dt;
        pointerSpeed = pointerSpeed * 0.5 + instant * 0.5;
        pointerVelocity = pointerVelocity * 0.5 + moved / dt * 0.5;
        pointer = current;
        if (!cursorPlay)
        {
            pushStrength = 0;
            return;
        }
        var target = snowing ? CursorPush.strength(pointerSpeed) : 0;
        pushStrength = Math.Max(target, pushStrength - (float)dt * 2.2f);

        // Passing through settled snow, leaves or petals knocks them off a window top, and a quick sweep
        // kicks up the drift and the fallen leaves. Not while a button is down (dragging a window or a
        // snowball, selecting), nor with Alt (the Mac's Option: rolling a snowball out of the drift) or
        // Shift (the snowblower). A jump of more than a screen's width is the pointer arriving from
        // elsewhere, not a sweep.
        if (!anyButtonDown && !Pointer.option && !Pointer.shift &&
            moved != Double2.zero && Math.Abs(moved.x) < 1500 && Math.Abs(moved.y) < 1500)
        {
            var fast = pointerSpeed > PointerBrush.kickSpeed;
            settled.brush(previous, current, pointerVelocity, fast);
            brushLeaves(previous, current, fast);
        }

        // A pointer resting in the drift melts a little dip under it. The drift lies on the taskbar: a
        // pointer down on the taskbar itself is not in it.
        if (pointerSpeed > 25) restingSince = now;
        if (!(now - restingSince > 1.2 && now - lastMelt > 0.2)) return;
        if (settled.groundHeight(current.x) is not double depth || !(depth > 2)) return;
        if (settled.groundY(current.x) is not double ground || !(current.y < ground + depth + 4) || current.y < ground - 2) return;
        var meltDt = Math.Min(now - lastMelt, 0.5);
        lastMelt = now;
        settled.meltGround(current.x, 16, (float)(3.5 * meltDt));
    }

    /// The pointer for the flake shader on one screen: x, y (screen-local), radius, strength.
    /// Assign to `SnowRenderer.cursorUniform`.
    public Float4 cursorUniform(Rect screen)
    {
        if (!cursorPlay || !(pushStrength > 0)) return Float4.zero;
        return new Float4((float)(pointer.x - screen.minX), (float)(pointer.y - screen.minY), 80, pushStrength);
    }

    // MARK: Drawing

    /// Adds this screen's sprites. `screen` is the screen's frame in global coordinates.
    public void appendSprites(SpriteBatch sprites, Rect screen, double now, TextureLibrary textures)
    {
        var index = screens.IndexOf(screen);
        if (index < 0) return;
        Float2 local(Double2 p) => new((float)(p.x - screen.minX), (float)(p.y - screen.minY));

        appendSeason(index, screen, now, textures, sprites);
        appendSplashes(screen, local, sprites);

        if (index == 0)
        {
            if (showSeasonPictures)
            {
                appendSeasonDecor(screen, now, textures, local, sprites);
            }
            if (season == Season.summer)
            {
                appendButterflies(screen, now, textures, sprites);
            }
            appendAdvent(screen, now, textures, local, sprites);
            foreach (var spark in fireworks.sparks)
            {
                var colour = Fireworks.palette[spark.hue % Fireworks.palette.Count];
                var b = Fireworks.brightness(spark);
                sprites.add(new SpriteInstance(local(spark.position), Float2.repeating(10 + 8 * b), SpriteInstance.Mode.glow,
                                               color: new Float4(colour.x, colour.y, colour.z, b)));
                sprites.add(new SpriteInstance(local(spark.position), Float2.repeating(2.4f), SpriteInstance.Mode.disc,
                                               color: new Float4(1, 1, 0.95f, b)));
            }
            foreach (var puff in puffs)
            {
                var alpha = (float)Math.Max(0, 1 - puff.age / 2.4);
                sprites.add(new SpriteInstance(local(puff.position), Float2.repeating(puff.size), SpriteInstance.Mode.disc,
                                               color: new Float4(1, 1, 1, 0.9f * alpha)));
            }
            if (showStockings && stockingsShownAt is double shownAt)
            {
                appendNotch(index, now, now - shownAt, textures, local, sprites);
            }
        }
    }

    /// Rain splashes and drips over one screen.
    void appendSplashes(Rect screen, Func<Double2, Float2> local, SpriteBatch sprites)
    {
        if (splashes.isEmpty) return;
        double minX = screen.minX - 10, maxX = screen.maxX + 10;
        double minY = screen.minY - 10, maxY = screen.maxY + 10;
        bool onScreen(Double2 p) => p.x >= minX && p.x < maxX && p.y >= minY && p.y < maxY;
        var water = new Float3(0.8f, 0.86f, 0.95f);
        foreach (var ring in splashes.rings)
        {
            if (!onScreen(ring.position)) continue;
            var t = (float)(ring.age / ring.life);
            sprites.add(new SpriteInstance(local(ring.position), new Float2(ring.width * (0.5f + t), 2.2f), SpriteInstance.Mode.disc,
                                           color: new Float4(water.x, water.y, water.z, 0.55f * (1 - t))));
        }
        foreach (var drop in splashes.droplets)
        {
            if (!onScreen(drop.position)) continue;
            var fade = (float)Math.Max(0, 1 - drop.age / drop.life);
            var alpha = drop.isDrip ? 0.75f * Math.Min(1, fade * 4) : 0.7f * fade;
            var tail = drop.velocity * (drop.isDrip ? 0.022 : 0.016);
            var length = Math.Sqrt(tail.x * tail.x + tail.y * tail.y);
            var head = local(drop.position);
            var colour = new Float4(water.x, water.y, water.z, alpha);
            if (length < 1.5)
            {
                sprites.add(new SpriteInstance(head, Float2.repeating(drop.size * 1.3f), SpriteInstance.Mode.disc, color: colour));
            }
            else
            {
                sprites.add(SpriteInstance.line(local(drop.position - tail), head, drop.size, colour));
            }
        }
    }

    void appendNotch(int screenIndex, double now, double since, TextureLibrary textures,
                     Func<Double2, Float2> local, SpriteBatch sprites)
    {
        var edge = notchEdge(screens[screenIndex], visibleFrames[screenIndex]);
        var width = (float)(edge.maxX - edge.minX);
        // The snow builds up over the first minute, then stays.
        var grow = (float)Math.Min(1, 0.35 + since / 60);
        float rimHeight = 9 * grow;
        var centre = local(new Double2((edge.minX + edge.maxX) / 2, edge.y));
        var wavyBottom = (float)SpriteInstance.WavyEdges.bottom.rawValue;

        // Stockings hang from hooks just under the snow, swinging a little.
        string[] files = ["stocking_red", "stocking_green", "stocking_stripe"];
        float height = edge.isNotch ? 52 : 46;
        for (int i = 0; i < files.Length; i++)
        {
            if (textures.texture(files[i]) is not Texture texture) continue;
            var aspect = (float)texture.width / texture.height;
            var size = new Float2(height * aspect, height);
            var fraction = (float)(i + 1) / (files.Length + 1);
            var hook = new Float2(centre.x - width / 2 + width * fraction, centre.y - 2);
            var angle = (float)Math.Sin(now * (0.9 + i * 0.17) + i * 2.1) * 0.06f;
            // Rotate about the hook: the centre is half a stocking below it.
            var offset = new Float2(MathF.Sin(angle) * size.y / 2, -MathF.Cos(angle) * size.y / 2);
            sprites.add(new SpriteInstance(hook + offset, size, SpriteInstance.Mode.texture, rotation: angle), texture);
        }
        sprites.add(new SpriteInstance(new Float2(centre.x, centre.y - rimHeight / 2 + 2), new Float2(width + 10, rimHeight + 4),
                                       SpriteInstance.Mode.snowSheet, color: new Float4(1, 1, 1, 1), p2: 0.73f, p3: wavyBottom));
    }

    void appendAdvent(Rect screen, double now, TextureLibrary textures, Func<Double2, Float2> local, SpriteBatch sprites)
    {
        if (!(adventAlpha > 0) || advent is not { } item || textures.texture($"advent_{item.file}") is not Texture texture) return;
        var aspect = (float)texture.width / texture.height;
        float h = 60, w = h * aspect;
        if (w > 84) { w = 84; h = w / aspect; }

        Double2 @base;
        var velocity = Float2.zero;
        var windows = snapshot.windows;
        if (adventHostWindow(windows, screen) is TrackedWindow host)
        {
            var frame = host.frame;
            @base = new Double2(frame.maxX - Math.Max(70, frame.width * 0.16), frame.maxY - 1);
            velocity = new Float2((float)host.velocity.x, (float)host.velocity.y);
        }
        else
        {
            var x = screen.minX + screen.width * 0.62;
            // In the drift, which lies on the taskbar.
            @base = new Double2(x, (settled.groundY(x) ?? screen.minY) + (settled.groundHeight(x) ?? 0) * 0.6);
        }
        var b = local(@base);
        if (velocity != Float2.zero)
        {
            var age = now - snapshot.timestamp;
            if (age < 0.12) b += velocity * (float)(age + 1.0 / 60);
        }
        var alpha = (float)adventAlpha;
        var breathe = 1 + (float)Math.Sin(now * 1.7) * 0.008f;
        sprites.add(new SpriteInstance(new Float2(b.x, b.y + 2), new Float2(w * 0.95f, 7), SpriteInstance.Mode.shadow,
                                       color: new Float4(0, 0, 0, 0.35f * alpha)));
        sprites.add(new SpriteInstance(new Float2(b.x, b.y + h * breathe / 2), new Float2(w, h * breathe), SpriteInstance.Mode.texture,
                                       color: new Float4(1, 1, 1, alpha)), texture);
    }

    // MARK: Season pictures

    /// One picture on the front window's top (left side) and one in the bottom-left corner, changing
    /// daily. Winter has its Christmas decorations instead.
    static readonly Dictionary<Season, (string[] window, string[] ground)> seasonDecor = new()
    {
        [Season.spring] = (["season_bluebird", "season_nest", "season_ladybird"], ["season_tulips", "season_bunny", "season_daisies"]),
        [Season.summer] = (["season_lemonade", "season_icecream", "season_sunhat"], ["season_sunflower", "season_watermelon", "season_beachball"]),
        [Season.autumn] = (["season_acorns", "season_mushrooms", "season_squirrel"], ["season_pumpkin", "season_hedgehog", "season_leafpile"]),
    };

    /// The day of the year, 1 to 366 (`Calendar.ordinality(of: .day, in: .year)`).
    static int dayOfYear => DateTime.Now.DayOfYear;

    void appendSeasonDecor(Rect screen, double now, TextureLibrary textures, Func<Double2, Float2> local, SpriteBatch sprites)
    {
        if (season is not Season s || !seasonDecor.TryGetValue(s, out var decor)) return;
        var day = dayOfYear;
        static Float2 size(Texture texture, float height, float maxWidth)
        {
            var aspect = (float)texture.width / texture.height;
            float h = height, w = h * aspect;
            if (w > maxWidth) { w = maxWidth; h = w / aspect; }
            return new Float2(w, h);
        }
        void place(Texture texture, Float2 @base, Float2 size)
        {
            sprites.add(new SpriteInstance(new Float2(@base.x, @base.y + 2), new Float2(size.x * 0.95f, 7), SpriteInstance.Mode.shadow,
                                           color: new Float4(0, 0, 0, 0.35f)));
            sprites.add(new SpriteInstance(new Float2(@base.x, @base.y + size.y / 2), size, SpriteInstance.Mode.texture), texture);
        }

        // On the window: left part of the front window's top, riding with it.
        if (textures.texture(decor.window[day % decor.window.Length]) is Texture onWindow &&
            hostWindow(snapshot.windows, screen, f => f.minX + Math.Max(70, f.width * 0.2)) is TrackedWindow host)
        {
            var frame = host.frame;
            var b = local(new Double2(frame.minX + Math.Max(70, frame.width * 0.2), frame.maxY - 1));
            var v = new Float2((float)host.velocity.x, (float)host.velocity.y);
            if (v != Float2.zero && now - snapshot.timestamp < 0.12) b += v * (float)(now - snapshot.timestamp + 1.0 / 60);
            place(onWindow, b, size(onWindow, height: 56, maxWidth: 80));
        }
        // In the bottom-left corner of the main screen, standing on the taskbar.
        if (textures.texture(decor.ground[day % decor.ground.Length]) is Texture onGround)
        {
            var x = screen.minX + screen.width * 0.12;
            place(onGround, local(new Double2(x, settled.groundY(0) + 4)), size(onGround, height: 84, maxWidth: 110));
        }
    }

    /// Summer butterflies wandering across the main screen, flapping. Not part of the season pictures.
    void appendButterflies(Rect screen, double now, TextureLibrary textures, SpriteBatch sprites)
    {
        var day = dayOfYear;
        // Butterflies wander across, flapping.
        float w = (float)screen.width, h = (float)screen.height;
        var t = now - startTime;
        for (int i = 0; i < 3; i++)
        {
            if (textures.texture($"butterfly_{(i + day) % 6 + 1}") is not Texture texture) continue;
            var at = butterfly(i, t, w, h);
            float x = (float)at.x, y = (float)at.y;
            var flap = (float)(0.25 + 0.75 * Math.Abs(Math.Cos(t * 11 + i * 1.3)));
            float side = 30;
            var aspect = (float)texture.width / texture.height;
            sprites.add(new SpriteInstance(new Float2(x, y), new Float2(side * aspect * flap, side), SpriteInstance.Mode.texture,
                                           rotation: -0.35f + (float)Math.Sin(t * 0.7 + i) * 0.15f), texture);
        }
    }

    /// Where butterfly `i` is (screen-local points) `time` seconds in.
    static Double2 butterfly(int i, double time, double width, double height)
    {
        double t = time, w = width, h = height;
        var speed = 38.0 + i * 11;
        var x = (t * speed + i * 700) % (w + 200) - 100;
        var y = h * (0.25 + 0.18 * i) + Math.Sin(t * 0.7 + i * 2) * 60 + Math.Sin(t * 2.3 + i) * 14;
        return new Double2(x, y);
    }

    // MARK: For the fox

    /// What the fox can chase or watch (global points): butterflies, leaves and petals on their way
    /// down, glowing fireflies. Ids stay the same while each one lives.
    public List<Companion.Thing> foxThings(double now)
    {
        var @out = new List<Companion.Thing>();
        if (season is not Season s || screens.Count == 0) return @out;
        var main = screens[0];
        var origin = new Double2(main.minX, main.minY);
        var t = now - startTime;
        switch (s)
        {
            case Season.summer:
                for (int i = 0; i < 3; i++)
                {
                    var p = butterfly(i, t, main.width, main.height);
                    @out.Add(new Companion.Thing(1 + i, Companion.Thing.Kind.butterfly, origin + p));
                }
                for (int i = 0; i < 3 + (int)(intensity * 37); i++)
                {
                    var state = Fireflies.state(i, t + 1000);
                    if (!(state.glow > 0.3)) continue;
                    var p = new Double2(state.position.x * main.width, state.position.y * main.height);
                    @out.Add(new Companion.Thing(100 + i, Companion.Thing.Kind.firefly, origin + p));
                }
                break;
            case Season.autumn:
            case Season.spring:
                foreach (var (index, fall) in falls)
                {
                    if (index >= screens.Count) continue;
                    var frame = screens[index];
                    var o = fallOrigin(index);
                    foreach (var p in fall.particles)
                    {
                        // In the lower part of the screen.
                        if (!(p.restingFor is null && !p.blown && o.y + p.position.y < frame.minY + frame.height * 0.6)) continue;
                        @out.Add(new Companion.Thing(10_000 + index * 1_000_000 + p.id,
                                                     s == Season.autumn ? Companion.Thing.Kind.leaf : Companion.Thing.Kind.petal,
                                                     o + p.position));
                    }
                }
                break;
            case Season.winter:
                break;
        }
        return @out;
    }

    /// How many fallen leaves or petals lie within a fox's length of `x` on an edge (global).
    public int fallenLeaves(int surface, double nearGlobalX)
    {
        var x = nearGlobalX;
        if (!(season == Season.autumn || season == Season.spring)) return 0;
        var count = 0;
        foreach (var (index, fall) in falls)
        {
            if (index >= screens.Count) continue;
            var frame = screens[index];
            if (!(x >= frame.minX - 60 && x < frame.maxX + 60)) continue;
            var local = x - frame.minX;
            var ground = SettledSnow.isGround(surface);
            foreach (var p in fall.particles)
            {
                if (!(p.restingFor is not null && !p.covered && Math.Abs(p.position.x - local) < 60)) continue;
                if (ground ? p.perch is null : p.perch == surface) count += 1;
            }
        }
        return count;
    }

    /// The fox picks up a fallen leaf near `point` (global): it leaves the ground. Its kind, or null.
    public int? takeLeaf(Double2 near)
    {
        if (fallScreen(near) is not { } found || !falls.TryGetValue(found.index, out var fall)) return null;
        var kind = fall.take(near - found.origin, reach: 90);
        falls[found.index] = fall;
        return kind;
    }

    /// The fox lets go of a leaf at `point` (global): it flutters down from his mouth.
    public void dropLeaf(Double2 at, int kind)
    {
        if (fallScreen(at) is not { } found) return;
        if (!falls.TryGetValue(found.index, out var fall)) fall = makeFall(season ?? Season.autumn);
        fall.drop(at - found.origin, kind);
        falls[found.index] = fall;
    }

    /// The fox dives into the fallen leaves or shakes them off: a small, short gust from `point`.
    public void kickLeaves(Double2 at, double direction, double reach = 70, double strength = 110)
    {
        if (!(season == Season.autumn || season == Season.spring) || fallScreen(at) is not { } found ||
            !falls.TryGetValue(found.index, out var fall)) return;
        var local = at - found.origin;
        if (direction == 0)
        {
            // Both ways: up and out to each side.
            fall.blow(local, 1, reach * 0.6, strength * 0.7);
            fall.blow(local, -1, reach * 0.6, strength * 0.7);
        }
        else
        {
            fall.blow(local - new Double2(direction * 20, 0), direction, reach, strength);
        }
        falls[found.index] = fall;
    }

    /// The screen a global point is over (or just under its ground), and the origin of its leaves.
    (int index, Double2 origin)? fallScreen(Double2 point)
    {
        for (int index = 0; index < screens.Count; index++)
        {
            var f = screens[index];
            var origin = fallOrigin(index);
            if (point.x >= f.minX && point.x < f.maxX && point.y >= Math.Min(f.minY, origin.y) - 20 && point.y < f.maxY)
            {
                return (index, origin);
            }
        }
        return null;
    }

    /// The front window with room above it at `spotX`, not hidden there by a window in front.
    static TrackedWindow? hostWindow(List<TrackedWindow> windows, Rect screen, Func<Rect, double> spotX)
    {
        for (int index = 0; index < windows.Count; index++)
        {
            var window = windows[index];
            var frame = window.frame;
            if (!(window.layer == 0 && frame.width >= 300 && frame.height >= 120 &&
                  frame.midX >= screen.minX && frame.midX < screen.maxX &&
                  frame.maxY + 90 <= screen.maxY && frame.maxY > screen.minY + 60)) continue;
            var spot = new Double2(spotX(frame), frame.maxY + 20);
            if (coveredBefore(windows, index, spot)) continue;
            return window;
        }
        return null;
    }

    static bool coveredBefore(List<TrackedWindow> windows, int index, Double2 spot)
    {
        for (int i = 0; i < index; i++) if (windows[i].frame.contains(spot)) return true;
        return false;
    }

    /// The front window with room above it, kept while it stays usable so the picture does not jump.
    TrackedWindow? adventHostWindow(List<TrackedWindow> windows, Rect screen)
    {
        bool usable(int index)
        {
            var window = windows[index];
            var frame = window.frame;
            if (!(window.layer == 0 && frame.width >= 300 && frame.height >= 120 &&
                  frame.midX >= screen.minX && frame.midX < screen.maxX &&
                  frame.maxY + 90 <= screen.maxY && frame.maxY > screen.minY + 60)) return false;
            var spot = new Double2(frame.maxX - Math.Max(70, frame.width * 0.16), frame.maxY + 20);
            return !coveredBefore(windows, index, spot);
        }
        if (adventHost is uint id)
        {
            var current = windows.FindIndex(w => w.id == id);
            if (current >= 0 && usable(current)) return windows[current];
        }
        var first = -1;
        for (int i = 0; i < windows.Count; i++) if (usable(i)) { first = i; break; }
        adventHost = first >= 0 ? windows[first].id : null;
        return first >= 0 ? windows[first] : null;
    }

    void appendSeason(int index, Rect screen, double now, TextureLibrary textures, SpriteBatch sprites)
    {
        if (season is not Season s) return;
        switch (s)
        {
            case Season.winter:
                return;
            case Season.summer:
            {
                // Fireflies, on the main screen.
                if (index != 0) return;
                float w = (float)screen.width, h = (float)screen.height;
                var t = now - startTime;
                for (int i = 0; i < 3 + (int)(intensity * 37); i++)
                {
                    var state = Fireflies.state(i, t + 1000);
                    if (!(state.glow > 0.02)) continue;
                    var p = new Float2((float)state.position.x * w, (float)state.position.y * h);
                    var g = (float)state.glow;
                    sprites.add(new SpriteInstance(p, Float2.repeating(34), SpriteInstance.Mode.glow, color: new Float4(0.75f, 1, 0.35f, 0.55f * g)));
                    sprites.add(new SpriteInstance(p, Float2.repeating(3.2f), SpriteInstance.Mode.disc, color: new Float4(0.95f, 1, 0.7f, g)));
                }
                return;
            }
            case Season.autumn:
            case Season.spring:
            {
                if (!falls.TryGetValue(index, out var fall)) return;
                string[] names = s == Season.autumn
                    ? Enumerable.Range(1, 8).Select(n => $"leaf_{n}").ToArray()
                    : Enumerable.Range(1, 4).Select(n => $"petal_{n}").Concat(Enumerable.Range(1, 3).Select(n => $"blossom_{n}")).ToArray();
                // Fall-local to screen-local: the leaves' origin is on the ground line.
                var lift = (float)(fallOrigin(index).y - screen.minY);
                foreach (var p in fall.particles)
                {
                    if (p.covered) continue;
                    if (textures.texture(names[p.kind % names.Length]) is not Texture texture) continue;
                    var aspect = (float)texture.width / texture.height;
                    var side = (float)p.size;
                    var size = aspect >= 1 ? new Float2(side, side / aspect) : new Float2(side * aspect, side);
                    // Turning over in the air: squash one axis with the flutter.
                    var turn = p.restingFor is null ? (float)(0.55 + 0.45 * Math.Abs(Math.Cos(p.phase * 0.7))) : 1;
                    var alpha = (float)FlutterFall.alpha(p);
                    sprites.add(new SpriteInstance(new Float2((float)p.position.x, (float)p.position.y + lift),
                                                   new Float2(size.x, size.y * turn), SpriteInstance.Mode.texture,
                                                   color: new Float4(1, 1, 1, alpha), rotation: (float)p.angle), texture);
                }
                return;
            }
        }
    }
}
