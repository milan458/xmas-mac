// Twin of Sources/CozyApp/Toys/CompanionSystem.swift
using System.Runtime.InteropServices;
using CozyKit;

namespace SkyDrift;

/// What the companion needs from `PlaySystem` (the Mac's `weak var play: PlaySystem?`): the snowmen
/// whose scarves he goes after, and word when he takes one or gives it back. PlaySystem implements it.
internal interface ICompanionPlay
{
    /// Snowmen on the bottom of the main screen, for the companion fox.
    List<Companion.Snowman> snowmenForFox { get; }
    void companionTookScarf(int id);
    void companionGaveScarfBack(int id);
}

/// The fox companion (docs/COMPANION.md): a cartoon fox who lives on the desktop. He walks the
/// bottom of the screen, the Dock and the tops of windows, rides a window you move, jumps down when it
/// closes or is flung, keeps off the window you are working in, naps while you type and wanders when
/// you step away. Click him and he laughs; pick him up by the scruff and throw him; stroke him with the
/// pointer and he leans into it. Each season gives him things to do with what is on the desktop: paw
/// prints and dives in the snow, butterflies to chase, leaves to dive into and carry up to a window.
///
/// The mind is `Companion` and the drawing `FoxPuppet` and `FoxRig` (CozyKit); this class feeds them
/// the windows, the pointer, idle time, the season and what lies about, and turns the rig's quads into
/// sprites from `fox_atlas`. Windows come from the same window-list snapshot as the snow (EnumWindows
/// and DWM frame bounds), the pointer from `Pointer.location`, and presses from the overlay, which takes
/// the pointer only while it is over him: none of them needs a permission.
/// Shared by every screen's renderer; runs on the UI thread; positions are global points (y up).
///
/// Windows: the ground he walks is the top of the taskbar (the settled snow's ground surfaces sit
/// there, `SettledSnow.groundY`), and there is no Dock, so the Mac's Dock edge never appears among his
/// surfaces and a "leap up to the Dock" finds none. Register this as the LAST of `SnowRenderer.toyLayers`.
internal sealed class CompanionSystem : ISpriteLayer
{
    bool _enabled;
    public bool enabled
    {
        get => _enabled;
        set
        {
            if (value == _enabled) return;
            _enabled = value;
            if (value) start(); else stop();
        }
    }
    /// The overlay is under the windows: window tops are hidden, so he keeps to the ground.
    public bool behindWindows { get; set; }
    /// Hidden for a while (the scarf fox is visiting: one fox at a time).
    public bool stepAside { get; set; }
    /// The snowmen, whose scarves he goes after; and the scarf's picture, for when it is in his mouth.
    public ICompanionPlay? play { get; set; }
    public string? scarfFile { get; set; }

    /// Seasons mode's season, or winter while it snows in the other modes; null otherwise.
    public Season? season { get; set; }
    public bool snowing { get; set; }
    public bool raining { get; set; }
    /// Counts lightning strikes: each new one startles him.
    public int thunder { get; set; }
    /// How busy he is (the Fox page): 0.6 calm, 1 normal, 1.5 playful.
    public double liveliness { get; set; } = 1.0;
    /// His coat and how many tails he has (the Fox page).
    public FoxSkin skin { get; set; } = FoxSkin.ember;
    /// What lies about (leaves, butterflies, fireflies) and the campfire.
    public ExtrasSystem? extras { get; set; }
    public ToySystem? toys { get; set; }

    /// The overlay should take the pointer: it is over him, or he is held.
    public bool catchesPointer { get; private set; }
    public Action<bool>? onCatchPointer { get; set; }

    /// What he is doing, for the Fox page (the Mac's `FoxStatus.shared.update(doing:asleep:)`, which
    /// lives with the Fox page): called once a second while he is on, and with "Off" when he goes.
    /// Wire it to the Windows Fox page's status.
    public static Action<string, bool>? onStatus { get; set; }
    /// The latest status, for a page opened in between.
    public static string statusDoing { get; private set; } = "";
    public static bool statusAsleep { get; private set; }

    /// Standing height, ears to paws (points).
    public const double size = 90.0;
    static float scale => (float)size / FoxRig.standingHeight;
    /// A window front edge in front of his spot, this high above the edge, hides it.
    const double standingBand = 34.0;

    readonly SettledSnow settled;
    List<Rect> screens = new();
    List<double> visibleTops = new();
    WindowSnapshot snapshot = WindowSnapshot.empty;
    Companion mind = new(size: CompanionSystem.size);
    FoxPuppet puppet = new(seed: SwiftRandom.random(R.closed(0UL, ulong.MaxValue)));
    double lastStep = 0;
    Double2 pointer = Double2.zero;
    Double2 pointerVelocity = Double2.zero;
    double idleSeconds = 0.0;
    /// Seconds since the last key press: typing is working, the mouse moving about is not.
    double typingIdle = 0.0;
    int hour = 12;
    double lastIdleCheck = 0;
    /// Fades him in when he arrives and out when he steps aside.
    double alpha = 0.0;
    /// The way he is drawn facing, and how far through turning round to face the other way (0...1):
    /// the rig turns each part in depth (`FoxPose.turn`).
    double drawnFacing = 1.0;
    double turning = 0.0;
    const double turnTime = 0.42;
    /// How far he sits up on the snow under him (points), smoothed.
    double lift = 0.0;
    /// This frame's pieces of the fox, shared by every screen.
    List<FoxQuad> quads = new();

    // The pointer on him.
    Double2? pressedAt;
    bool dragging = false;
    double strokeSign = 0.0;
    readonly List<double> strokeFlips = new();
    double pettedUntil = 0;

    /// The leaf or petal in his mouth (its picture's index).
    int? carried;
    /// Snow, water or leaf bits thrown up by a dive or a shake.
    struct Bit
    {
        public Double2 position;
        public Double2 velocity;
        public double age;
        public double life;
        public float size;
        public Float4 colour;
    }
    readonly List<Bit> bits = new();
    SplitMix64 rng = new(SwiftRandom.random(R.closed(0UL, ulong.MaxValue)));

    // Windows: the Mac reads the time since the last key press from `CGEventSource`
    // (`secondsSinceLastEventType(.keyDown)`). Windows only says when the last input of any kind was
    // (`GetLastInputInfo`), and reading keys any other way would take a hook, which SkyDrift never uses.
    // So each frame: if there was new input while the pointer stayed put and no mouse button is down,
    // it was (almost always) a key. A turn of the mouse wheel counts too, which is close enough.
    uint? lastInputTick;
    uint? lastKeyTick;

    public CompanionSystem(SettledSnow settled)
    {
        this.settled = settled;
    }

    public void updateScreens()
    {
        screens = Screens.all.Select(s => s.frame).ToList();
        // `NSScreen.visibleFrame.maxY`: under the menu bar on a Mac; on Windows the top of the work
        // area (under a taskbar docked at the top, else the top of the screen).
        visibleTops = Screens.all.Select(s => s.visibleFrame.maxY).ToList();
    }

    public void update(WindowSnapshot snapshot)
    {
        this.snapshot = snapshot;
    }

    void start()
    {
        mind = new Companion(size: CompanionSystem.size);
        alpha = 0;
        carried = null;
        bits.Clear();
        lastInputTick = null;
    }

    void stop()
    {
        pressedAt = null;
        dragging = false;
        setCatchesPointer(false);
        updateStatus("Off", false);
    }

    static void updateStatus(string doing, bool asleep)
    {
        if (doing == statusDoing && asleep == statusAsleep) return;
        statusDoing = doing;
        statusAsleep = asleep;
        onStatus?.Invoke(doing, asleep);
    }

    // MARK: The Fox page

    /// Drops a small snowball a few lengths in front of him (or behind, if he is near the end of his
    /// edge) and sets him playing with it.
    public void throwBall()
    {
        if (!(enabled && mind.placed) || mind.surfaceID is not int id) return;
        var edges = companionSurfaces();
        var found = edges.FindIndex(s => s.id == id);
        if (found < 0) return;
        var edge = edges[found];
        if (edge.span(containing: mind.position.x) is not ClosedRange<double> span) return;
        var size = CompanionSystem.size;
        var ahead = mind.position.x + mind.facing * size * 2.4;
        var x = span.contains(ahead - size) && span.contains(ahead + size) ? ahead : mind.position.x - mind.facing * size * 2.4;
        if (toys is null) return;
        var ball = toys.addSnowball(at: new Double2(x, edge.y + 150), radius: 11);
        mind.playWith(ball: ball);
    }

    public void rollOver() { if (enabled) mind.rollOver(); }
    public void nap() { if (enabled) mind.napNow(); }
    public void wake() { if (enabled) mind.wake(); }
    public void findAgain() { if (enabled) mind.findAgain(); }

    // MARK: The pointer

    /// A press on the overlay (it takes presses only while the pointer is over him). True if it is
    /// on him: a click makes him laugh (or wakes him), a drag picks him up. `point` is global.
    public bool press(Double2 at)
    {
        var p = at;
        if (!(enabled && alpha > 0.5 && mind.contains(p))) return false;
        pressedAt = p;
        dragging = false;
        return true;
    }

    /// The button came up: a click if it did not move, otherwise he is let go (thrown).
    public void release()
    {
        if (pressedAt is null) return;
        if (!dragging)
        {
            if (mind.isAsleep) mind.poke(); else puppet.laugh();
        }
        pressedAt = null;
        dragging = false;
    }

    void setCatchesPointer(bool catches)
    {
        if (catches == catchesPointer) return;
        catchesPointer = catches;
        onCatchPointer?.Invoke(catches);
    }

    /// The pointer stroking back and forth over him: three turns within a second and a half.
    void trackStroking(double now, bool over)
    {
        if (!(over && pressedAt is null && Math.Abs(pointerVelocity.x) > 70))
        {
            if (!over) strokeSign = 0;
            return;
        }
        double sign = pointerVelocity.x < 0 ? -1 : 1;
        if (strokeSign != 0 && sign != strokeSign) strokeFlips.Add(now);
        strokeSign = sign;
        strokeFlips.RemoveAll(t => now - t > 1.5);
        if (strokeFlips.Count >= 3) pettedUntil = now + 0.5;
    }

    /// Windows: watches for key presses (see `lastKeyTick`). Call before `pointer` takes this frame's
    /// position.
    void watchKeys(Double2 current)
    {
        var info = new Native.LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<Native.LASTINPUTINFO>() };
        if (!Native.GetLastInputInfo(ref info)) return;
        if (lastInputTick is uint before && info.dwTime != before && current == pointer &&
            (Native.GetAsyncKeyState(0x01) & 0x8000) == 0 && (Native.GetAsyncKeyState(0x02) & 0x8000) == 0 &&
            (Native.GetAsyncKeyState(0x04) & 0x8000) == 0)
        {
            lastKeyTick = info.dwTime;
        }
        lastInputTick = info.dwTime;
    }

    /// Seconds since the last key press seen; before the first, a long time.
    double secondsSinceKey() =>
        lastKeyTick is uint tick ? unchecked((uint)Environment.TickCount - tick) / 1000.0 : 999;

    // MARK: Step

    /// Every screen's renderer calls this each frame; only the first call per frame does anything.
    public void step(double now)
    {
        if (!enabled) return;
        var dt = Math.Min(now - lastStep, 0.1);
        if (!(dt > 0.004)) return;
        lastStep = now;

        var current = Pointer.location;
        watchKeys(current);
        pointerVelocity = pointerVelocity * 0.35 + (current - pointer) / dt * 0.65;
        pointer = current;
        if (now - lastIdleCheck >= 1)
        {
            lastIdleCheck = now;
            idleSeconds = Pointer.secondsIdle;
            typingIdle = secondsSinceKey();
            hour = DateTime.Now.Hour;
            updateStatus(mind.placed ? mind.doing : "On his way", mind.isAsleep);
        }
        mind.liveliness = liveliness;

        // Pressed on him: moving picks him up. Let go if the button came up where the overlay did not see it.
        if (pressedAt is Double2 at)
        {
            if (!Pointer.primaryDown)
            {
                release();
            }
            else if (!dragging && Math.Abs(current.x - at.x) + Math.Abs(current.y - at.y) > 5)
            {
                dragging = true;
            }
        }
        var over = alpha > 0.5 && mind.contains(current);
        trackStroking(now, over);
        setCatchesPointer(!stepAside && (over || pressedAt is not null));

        var surfaces = companionSurfaces();
        int? front = null;
        if (!behindWindows)
        {
            foreach (var w in snapshot.windows)
            {
                if (w.layer == 0) { front = (int)w.id; break; }
            }
        }
        var settled = this.settled;
        var extras = this.extras;
        var world = new Companion.World(
            season: season, snowing: snowing, raining: raining, thunder: thunder, campfire: toys?.campfireSpot,
            things: extras?.foxThings(now) ?? new(),
            cover: (id, x) =>
            {
                var snow = 0.0;
                foreach (var s in settled.landingSurfaces)
                {
                    if (s.id != id) continue;
                    if (s.cell(x) is int cell && settled.snowHeight(surface: id, cell: cell) is float h) snow = h;
                    break;
                }
                return (snow: snow, leaves: extras?.fallenLeaves(surface: id, nearGlobalX: x) ?? 0);
            },
            hour: hour,
            balls: toys?.looseSnowballs ?? new(),
            snowmen: play?.snowmenForFox ?? new());
        mind.step(dt, new Companion.Input(surfaces: surfaces, frontWindow: front, pointer: pointer,
                                          pointerVelocity: pointerVelocity, idleSeconds: idleSeconds,
                                          typingIdle: typingIdle,
                                          heldAt: dragging ? current : null, petting: now < pettedUntil,
                                          world: world),
                  puppetUp: puppet.isUp);
        handleEvents();

        var scale = (double)CompanionSystem.scale;
        var e = mind.expression;
        var drive = new FoxPuppet.Drive();
        drive.speed = (float)(mind.speed / scale);
        drive.whole = mind.wantsWhole;
        drive.crouch = (float)mind.crouch;
        drive.air = (float)mind.air;
        drive.tilt = (float)mind.tilt;
        drive.look = (float)mind.look;
        drive.stride = (float)e.stride;
        drive.bow = (float)e.bow;
        drive.shake = (float)e.shake;
        drive.wag = (float)e.wag;
        drive.swipe = (float)e.swipe;
        drive.belly = (float)mind.belly;
        drive.kick = (float)e.kick;
        drive.mouthOpen = e.mouthOpen;
        drive.eyesClosed = e.eyesClosed;
        drive.hang = mind.isHeld ? 1 : 0;
        drive.hangAngle = (float)mind.swing;
        var a = mind.isHeld ? Double2.zero : mind.acceleration;
        drive.acceleration = new Float2((float)(a.x * mind.facing / scale), (float)(-a.y / scale));
        puppet.step(dt, drive);
        pawPrints();

        // Turning round: head first, tails last. In the air or held he just faces the new way. If he
        // changes his mind half way, he turns back.
        if (mind.isAirborne || mind.isHeld)
        {
            drawnFacing = mind.facing;
            turning = 0;
        }
        else if (mind.facing != drawnFacing)
        {
            turning += dt / turnTime;
            if (turning >= 1) { drawnFacing = mind.facing; turning = 0; }
        }
        else
        {
            turning = Math.Max(0, turning - dt / turnTime);
        }

        var target = mind.placed && !stepAside ? 1.0 : 0.0;
        alpha += Math.Min(Math.Max(target - alpha, -dt / 0.4), dt / 0.6);
        if (stepAside && alpha == 0) { mind = new Companion(size: CompanionSystem.size); carried = null; }

        var wanted = mind.isAirborne || mind.isHeld ? 0 : snowLift() - e.sink;
        lift += (wanted - lift) * Math.Min(1, dt * 8);
        var pose = puppet.pose;
        pose.tails = skin.tails;
        pose.turn = (float)turning;
        quads = alpha > 0.001 && mind.placed ? FoxRig.quads(pose) : new();
        stepBits(dt);
    }

    /// Sends him after a snowman's scarf; false if he can't go now.
    public bool stealScarf(int from)
    {
        if (!(enabled && !stepAside && mind.placed)) return false;
        return mind.stealScarf(from: from);
    }

    /// A snowball thrown by the pointer at this point: true if it hit him (he drops a scarf he has).
    public bool hit(Double2 at)
    {
        var p = at;
        if (!(enabled && !stepAside && alpha > 0.5)) return false;
        var had = mind.scarf;
        if (!mind.hit(at: p)) return false;
        if (had is int id && mind.scarf is null) play?.companionGaveScarfBack(id);
        return true;
    }

    /// What the mind did this step that shows around him.
    void handleEvents()
    {
        foreach (var @event in mind.events)
        {
            switch (@event)
            {
                case Companion.Event.Burst b:
                    burst(b.at, b.kind, b.direction, b.strength);
                    break;
                case Companion.Event.PickedUp:
                    var mouth = mind.position + new Double2(mind.facing * CompanionSystem.size * 0.5, 0);
                    carried = extras?.takeLeaf(near: mouth) ?? SwiftRandom.random(R.halfOpen(0, 8), ref rng);
                    break;
                case Companion.Event.PutDown pd:
                    if (carried is int kind) extras?.dropLeaf(at: mouthPoint() ?? pd.at, kind: kind);
                    carried = null;
                    break;
                case Companion.Event.MakeBall mb:
                    toys?.addSnowball(at: mb.at, radius: mb.radius);
                    break;
                case Companion.Event.Bat bat:
                    toys?.batSnowball(bat.id, velocity: bat.velocity);
                    break;
                case Companion.Event.Shove sh:
                    toys?.shoveSnowball(sh.id, toX: sh.toX, speed: sh.speed);
                    break;
                case Companion.Event.Cradle c:
                    toys?.cradleSnowball(c.id, at: c.at);
                    break;
                case Companion.Event.Flatten f:
                    settled.clearSurface(id: f.surface, fromGlobalX: Math.Min(f.from, f.to), toGlobalX: Math.Max(f.from, f.to), fraction: 0.3f);
                    break;
                case Companion.Event.TookScarf t:
                    play?.companionTookScarf(t.snowman);
                    break;
                case Companion.Event.GaveScarfBack g:
                    play?.companionGaveScarfBack(g.snowman);
                    break;
            }
        }
    }

    delegate Float4 Colour(ref SplitMix64 rng);

    void burst(Double2 at, Companion.Burst kind, double direction, double strength)
    {
        switch (kind)
        {
            case Companion.Burst.leaves:
                extras?.kickLeaves(at: mind.position, direction: direction, strength: 90 + 80 * strength);
                // A few bits of leaf litter too.
                spray(at, count: (int)(10 * strength), direction: direction, speed: 260 * strength,
                      colour: (ref SplitMix64 g) => new Float4(0.72f, 0.38f + SwiftRandom.random(R.closed(0f, 0.2f), ref g), 0.12f, 1),
                      size: R.closed(2.4f, 4f));
                break;
            case Companion.Burst.snow:
                spray(at, count: (int)(34 * strength), direction: direction, speed: 340 * strength,
                      colour: (ref SplitMix64 _) => new Float4(1, 1, 1, 1), size: R.closed(2.2f, 5.5f));
                // A dive digs a little hole in the drift.
                if (strength >= 1 && mind.surfaceID is int id)
                {
                    var x = mind.position.x + mind.facing * CompanionSystem.size * 0.3;
                    settled.clearSurface(id: id, fromGlobalX: x - 16, toGlobalX: x + 16, fraction: 0.35f);
                }
                break;
            case Companion.Burst.water:
                spray(at, count: 26, direction: 0, speed: 230,
                      colour: (ref SplitMix64 _) => new Float4(0.75f, 0.86f, 1, 0.85f), size: R.closed(1.6f, 3f));
                break;
        }
    }

    void spray(Double2 at, int count, double direction, double speed, Colour colour, ClosedRange<float> size)
    {
        if (!(count > 0)) return;
        for (int i = 0; i < count; i++)
        {
            var spread = direction == 0 ? SwiftRandom.random(R.closed(-1.3, 1.3), ref rng) : SwiftRandom.random(R.closed(-0.35, 0.75), ref rng);
            var angle = Math.PI / 2 - spread * (direction == 0 ? 1 : direction);
            var v = new Double2(Math.Cos(angle), Math.Sin(angle)) * speed * SwiftRandom.random(R.closed(0.45, 1.0), ref rng);
            // Swift evaluates the arguments left to right: keep the draws in the same order.
            var px = SwiftRandom.random(R.closed(-10.0, 10.0), ref rng);
            var py = SwiftRandom.random(R.closed(0.0, 12.0), ref rng);
            var life = SwiftRandom.random(R.closed(0.6, 1.1), ref rng);
            var bitSize = SwiftRandom.random(size, ref rng);
            var c = colour(ref rng);
            bits.Add(new Bit { position = at + new Double2(px, py), velocity = v, age = 0, life = life, size = bitSize, colour = c });
        }
        if (bits.Count > 300) bits.RemoveRange(0, bits.Count - 300);
    }

    void stepBits(double dt)
    {
        if (bits.Count == 0) return;
        var span = CollectionsMarshal.AsSpan(bits);
        for (int i = 0; i < span.Length; i++)
        {
            span[i].age += dt;
            span[i].velocity.y -= 1400 * dt;
            span[i].velocity.x *= Math.Exp(-1.5 * dt);
            span[i].position += span[i].velocity * dt;
        }
        bits.RemoveAll(b => b.age > b.life);
    }

    /// Walking on snow, each paw that comes down presses a small print into the drift.
    void pawPrints()
    {
        if (puppet.planted.Count == 0 || mind.surfaceID is not int id || !(snowLift() > 1.2)) return;
        var pose = puppet.pose;
        var s = (double)CompanionSystem.scale;
        foreach (var leg in puppet.planted)
        {
            var x = mind.position.x + mind.facing * FoxRig.plantX(leg, pose) * s;
            settled.clearSurface(id: id, fromGlobalX: x - 2.5, toGlobalX: x + 2.5, fraction: 0.18f);
        }
    }

    /// His mouth (global), where a carried leaf hangs.
    Double2? mouthPoint()
    {
        if (!mind.placed) return null;
        var m = FoxRig.mouth(puppet.pose);
        var s = (double)CompanionSystem.scale;
        return new Double2(mind.position.x + drawnFacing * m.x * s, mind.position.y + lift - m.y * s);
    }

    /// The edges he can stand on: the bottom of each screen and the Dock (from the snow's own edges),
    /// and the tops of the windows with what is in front of them taken out.
    /// Windows: the snow's ground edges are the taskbar tops, and there is no Dock edge.
    List<CompanionSurface> companionSurfaces()
    {
        var @out = new List<CompanionSurface>();
        foreach (var s in settled.landingSurfaces)
        {
            if (s.id < 0) @out.Add(new CompanionSurface(s, isWindow: false));
        }
        if (behindWindows) return @out;
        var windows = snapshot.windows;
        var cellWidth = 4.0;
        for (int index = 0; index < windows.Count; index++)
        {
            var w = windows[index];
            if (w.layer != 0) continue;
            var f = w.frame;
            if (!(f.width >= CompanionSystem.size * 2.4 && f.height >= 60)) continue;
            // Room above it for him, under the menu bar (Windows: under the top of the work area).
            var screen = screens.FindIndex(s => s.minX <= f.midX && f.midX < s.maxX);
            if (screen < 0 || screen >= visibleTops.Count ||
                !(f.maxY + CompanionSystem.size * 0.8 <= visibleTops[screen])) continue;
            var count = (int)(f.width / cellWidth);
            var runs = EdgeVisibility.visibleCells(edgeMinX: f.minX, edgeY: f.maxY, cellCount: count,
                                                   cellWidth: cellWidth, bandHeight: standingBand,
                                                   occluders: windows.Take(index).Select(o => o.frame));
            var edge = new LandingSurface(id: (int)w.id, minX: f.minX, y: f.maxY, cellWidth: cellWidth,
                                          cellCount: count, visible: runs);
            @out.Add(new CompanionSurface(edge, isWindow: true, velocity: w.velocity));
        }
        return @out;
    }

    /// He stands on the snow, a little sunk into it.
    double snowLift()
    {
        if (mind.surfaceID is not int id) return 0;
        foreach (var s in settled.landingSurfaces)
        {
            if (s.id != id) continue;
            if (s.cell(mind.position.x) is int cell && settled.snowHeight(surface: id, cell: cell) is float h) return h * 0.6;
            return 0;
        }
        return 0;
    }

    // MARK: Drawing

    /// Adds this screen's sprites. `screen` is the screen's frame in global coordinates.
    public void appendSprites(SpriteBatch into, Rect screen, double now, TextureLibrary textures)
    {
        var sprites = into;
        if (!enabled) return;
        var origin = new Float2((float)screen.minX, (float)screen.minY);
        foreach (var bit in bits)
        {
            var fade = (float)Math.Max(0, 1 - bit.age / bit.life);
            var p = new Float2((float)bit.position.x, (float)bit.position.y) - origin;
            if (!(p.x > -10 && p.y > -10 && p.x < (float)screen.width + 10 && p.y < (float)screen.height + 10)) continue;
            sprites.add(new SpriteInstance(center: p, size: Float2.repeating(bit.size * 2), mode: SpriteInstance.Mode.disc,
                                           color: new Float4(bit.colour.x, bit.colour.y, bit.colour.z, bit.colour.w * fade * (float)alpha)));
        }
        if (quads.Count == 0 || (textures.texture(skin.atlas) ?? textures.texture("fox_atlas")) is not Texture atlas) return;
        var s = CompanionSystem.scale;
        var @base = new Float2((float)(mind.position.x - screen.minX), (float)(mind.position.y + lift - screen.minY));
        // Only the screens he is on.
        var reach = (float)CompanionSystem.size * 1.6f;
        if (!(@base.x > -reach && @base.x < (float)screen.width + reach && @base.y > -reach && @base.y < (float)screen.height + reach))
            return;
        var a = (float)alpha;

        if (!mind.isAirborne && !mind.isHeld)
        {
            float width = mind.wantsWhole == FoxWholePose.sleep ? 0.95f : 0.8f;
            sprites.add(new SpriteInstance(center: new Float2(@base.x, @base.y + 1.5f),
                                           size: new Float2((float)CompanionSystem.size * width, 9), mode: SpriteInstance.Mode.shadow,
                                           color: new Float4(0, 0, 0, 0.3f * a)));
        }

        float facing = drawnFacing < 0 ? -1 : 1;
        var x = facing;
        // Held up: the whole fox turns about the scruff (fox pixels from the ground under his middle).
        var swing = mind.isHeld ? (float)mind.swing : 0;
        var scruff = new Float2(80, -150);
        float cs = MathF.Cos(swing), sn = MathF.Sin(swing);
        Float2 place(Float2 q)
        {
            // Fox space (y down) to screen offsets facing right (y up), turned clockwise by the swing.
            var d = new Float2(q.x - scruff.x, -(q.y - scruff.y));
            if (swing != 0) d = new Float2(d.x * cs + d.y * sn, -d.x * sn + d.y * cs);
            var local = new Float2(scruff.x + d.x, -scruff.y + d.y);
            return new Float2(@base.x + x * local.x * s, @base.y + local.y * s);
        }
        var size = new Float2(FoxRigData.atlasSize.x, FoxRigData.atlasSize.y);
        foreach (var q in quads)
        {
            var uv = new Float4(q.atlas.x / size.x, q.atlas.y / size.y, (q.atlas.x + q.atlas.z) / size.x, (q.atlas.y + q.atlas.w) / size.y);
            var sprite = new SpriteInstance(center: place(q.center), size: new Float2(Math.Abs(q.size.x) * s, q.size.y * s),
                                            mode: SpriteInstance.Mode.texture,
                                            color: new Float4(1, 1, 1, a), uv: uv, rotation: -(q.rotation + swing) * facing);
            // A part seen from its other side (turning round, or on his back) is drawn mirrored.
            if ((facing < 0) != (q.size.x < 0)) sprite.flipX();
            sprites.add(sprite, atlas);
        }

        // The leaf or petal in his mouth.
        if (carried is int kind)
        {
            var names = season == Season.spring
                ? Enumerable.Range(1, 4).Select(i => $"petal_{i}").ToList()
                : Enumerable.Range(1, 8).Select(i => $"leaf_{i}").ToList();
            if (textures.texture(names[kind % names.Count]) is Texture texture)
            {
                var m = place(FoxRig.mouth(puppet.pose));
                float side = season == Season.spring ? 16 : 26;
                var aspect = (float)texture.width / texture.height;
                var dims = aspect >= 1 ? new Float2(side, side / aspect) : new Float2(side * aspect, side);
                sprites.add(new SpriteInstance(center: m + new Float2(facing * 6, -4), size: dims, mode: SpriteInstance.Mode.texture,
                                               color: new Float4(1, 1, 1, a),
                                               rotation: -0.9f * facing + (float)Math.Sin(now * 3) * 0.08f),
                            texture);
            }
        }

        // A snowman's scarf in his mouth, hanging down and swinging as he goes.
        if (mind.scarf is not null && scarfFile is string file && textures.texture(file) is Texture scarf)
        {
            var m = place(FoxRig.mouth(puppet.pose));
            float w = 44, h = w * 176 / 320;
            var sway = (float)Math.Sin(now * 5) * 0.1f - (float)(mind.speed / CompanionSystem.size) * 0.12f;
            sprites.add(new SpriteInstance(center: m + new Float2(facing * 4, -h * 0.35f), size: new Float2(w, h),
                                           mode: SpriteInstance.Mode.texture,
                                           color: new Float4(1, 1, 1, a), rotation: (-1.1f + sway) * facing),
                        scarf);
        }

        // Head first in a drift or a pile of leaves: a mound over his head.
        if (mind.activity is Companion.Activity.Buried buried)
        {
            var head = @base + new Float2(facing * (float)CompanionSystem.size * 0.42f, 4);
            if (buried.cover == Companion.Cover.snow)
            {
                (float dx, float dy, float r)[] mound = [(-16, 2, 15), (0, 8, 20), (16, 3, 16), (-6, 16, 13), (10, 14, 12)];
                foreach (var (dx, dy, r) in mound)
                {
                    sprites.add(new SpriteInstance(center: head + new Float2(dx * facing, dy), size: Float2.repeating(r * 2),
                                                   mode: SpriteInstance.Mode.disc,
                                                   color: new Float4(0.97f, 0.98f, 1, a)));
                }
            }
            else
            {
                for (int i = 0; i < 7; i++)
                {
                    if (textures.texture($"leaf_{i % 8 + 1}") is not Texture texture) continue;
                    var angle = i * 0.9f;
                    var offset = new Float2((i - 3) * 7 * facing, (i * 5) % 9 + 2);
                    sprites.add(new SpriteInstance(center: head + offset, size: new Float2(28, 22), mode: SpriteInstance.Mode.texture,
                                                   color: new Float4(1, 1, 1, a), rotation: angle), texture);
                }
            }
        }
    }
}
