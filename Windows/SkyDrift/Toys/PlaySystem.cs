// Twin of Sources/CozyApp/Toys/PlaySystem.swift
using System.Diagnostics;
using System.Runtime.InteropServices;
using CozyKit;

namespace SkyDrift;

/// The winter toys you play with, shared by every screen's renderer (docs/PLAN.md, step 14):
/// - Control + a flick of the pointer throws a snowball; it bursts on what it hits;
/// - the fox comes for a snowman's scarf; hit it with a snowball and it drops it;
/// - Shift + moving over snow runs the snowblower;
/// - Drive: the plough follows the pointer along the window top or ground under it;
/// - the gingerbread man runs along the drift; touch him three times to catch him;
/// - a snowball fight between two snowmen;
/// - icicles grow along the top of the screen and window tops while the computer is left alone;
/// - an ice rink with skaters on the Spotify or Apple Music window;
/// - what the snowman wears and holds.
/// Reads the pointer and modifier keys by polling (`Pointer`, which uses `GetCursorPos` and
/// `GetAsyncKeyState`) and idle time with `GetLastInputInfo`: no hooks and no permission. Runs on the
/// UI thread; positions are global points (y up) unless noted.
///
/// Windows differences:
/// - The ground is the top of the taskbar (`settled.groundY`), not the bottom of the screen: every place
///   the Mac uses `screen.minY` as the ground asks `groundBaseline` (as ToySystem does).
/// - There is no Dock and no menu bar. Santa's rope hangs from the top of the work area (the top of the
///   screen, or under a taskbar docked along the top), as the Mac's hangs from under the menu bar, and the
///   icicles hang from the same edge. The stretch where the stockings hang (`ExtrasSystem.notchEdge`) is
///   left clear, as the Mac leaves the notch clear.
/// - The ice rink looks for the Spotify, Apple Music or iTunes window by process name instead of bundle id.
/// - Driving the plough follows the pointer, as on the Mac: no keys are read for it.
///
/// Register it in every renderer's `toyLayers` after the ToyLayer and the ExtrasSystem (and before the
/// companion), as the Mac's SnowRenderer draws play after the extras.
internal sealed class PlaySystem : ISpriteLayer, ICompanionPlay
{
    // Settings.
    public bool foxEnabled = true;
    public bool throwEnabled = true;
    public bool snowblowerEnabled = true;
    public bool iciclesEnabled = true;
    public bool iceRinkEnabled = false;
    public bool behindWindows = false;
    public SnowmanScarf scarf = SnowmanScarf.red;
    public bool hat = true;
    public SnowmanHolding holding = SnowmanHolding.nothing;

    bool _santaVisits;
    /// Santa comes down a rope now and then (with the Santa decoration on).
    public bool santaVisits
    {
        get => _santaVisits;
        set
        {
            if (value == _santaVisits) return;
            _santaVisits = value;
            nextRopeVisit = value ? Clock.now + SwiftRandom.random(R.closed(150.0, 300.0), ref rng) : double.PositiveInfinity;
        }
    }

    /// Called when a lasting toy (the drive, the fight, the gingerbread man) starts or stops.
    public Action? onRunningChange { get; set; }
    /// The companion fox, when he is about: he goes for the scarf himself (the snowman's id; false if he
    /// can't now), and is hit by snowballs (true if one hit him).
    public Func<int, bool>? companionHeist { get; set; }
    public Func<Double2, bool>? companionHit { get; set; }

    readonly SettledSnow settled;
    readonly ToySystem toys;
    List<ScreenInfo> screens = new();
    WindowSnapshot snapshot = WindowSnapshot.empty;
    double lastStep = 0;
    SplitMix64 rng = new(SwiftRandom.random(R.closed(0UL, ulong.MaxValue)));

    // Pointer.
    Double2 pointer = Double2.zero;
    Double2 pointerVelocity = Double2.zero;
    double lastMove = 0;
    double lastThrow = 0;

    // Thrown snowballs and the bits they burst into.
    List<Projectile> projectiles = new();
    struct Bit
    {
        public Double2 position;
        public Double2 velocity;
        public double age;
        public double life;
        public float size;
        public Float4 colour;
        public bool glow;
    }
    readonly List<Bit> bits = new();

    // The fox.
    FoxRun? fox;
    int? foxTarget;
    double nextFox = double.PositiveInfinity;
    /// When the fox was called by hand (the shortcut): he comes as soon as there is a snowman.
    double? foxCalledAt;
    /// Snowmen (by bottom ball id) whose scarf the fox has, until when.
    Dictionary<int, double> scarfGone = new();

    // The snowblower.
    struct Blower
    {
        public Double2 position;
        public double direction;
        public double scale;
        public double alpha;
    }
    Blower? blower;

    // The driven plough.
    internal struct Drive
    {
        public double x;
        public double y;
        public double direction;
        public double scale;
    }
    public Drive? drive { get; private set; }

    // The gingerbread man.
    GingerbreadRun? gingerbread;
    double gingerbreadBaseY = 0.0;
    static readonly Double2 gingerbreadSize = new(56, 70);
    const string caughtKey = "gingerbreadCaught";

    // The snowball fight.
    double? fightUntil;
    /// Whose turn it is and how many hits each snowman has taken.
    SnowballFight? fight;

    // The yeti and the raccoon (docs/COMPANION.md has the tree visits).
    enum VisitKind { yeti, thief }
    /// Asked for while the tree was still coming out: starts when it stands, or soon anyway.
    VisitKind? pendingVisit;
    double pendingUntil = 0;
    /// Where a visitor's feet are, and how far he has walked (for the step pictures).
    struct Body
    {
        public double x;
        public double y;
        public double fall;
        public double stride;
        public string? pose;
        public double poseUntil;

        public Body(double x, double y)
        {
            this.x = x;
            this.y = y;
        }
    }
    YetiRaid? yeti;
    Body yetiBody = new(0, 0);
    /// Snowmen the yeti's next ball will break when it lands.
    HashSet<int> yetiBreaks = new();
    /// What he has picked up, carried on his back: a picture and its height in points.
    List<(string picture, double height)> yetiLoot = new();
    ThiefRaid? thief;
    Body thiefBody = new(0, 0);
    double thiefTreeX = 0.0;
    double thiefTreeHeight = 170.0;
    double thiefSince = 0;
    /// The two snowmen who came to see him off (bottom ball ids), and when the next throws.
    List<int> helpers = new();
    double nextHelperThrow = 0;
    int helperTurn = 0;
    /// Snowballs are the size of whoever throws them: the yeti's is the one in his paw in the pictures
    /// (about 55 of his 330 pixels); a snowman's is a bit over a third of its head.
    public const double yetiBallRadius = 8.5;
    static double ballRadius(Stack thrownBy) => Math.Min(11, Math.Max(3, thrownBy.head.radius * 0.4));
    /// Points tall per picture pixel.
    public const double yetiScale = 100.0 / 330;
    public const double thiefScale = 66.0 / 300;

    // Away: icicles.
    double icicleGrowth = 0.0;
    double idleSeconds = 0.0;
    double lastIdleCheck = 0;
    readonly Dictionary<string, List<Icicles.Spot>> icicleLayouts = new();
    /// Settings > Toys > Grow icicles now: full grown until then, whoever is at the computer.
    double iciclePreviewUntil = 0;

    // Santa on a rope. The rope in each picture runs to its top edge at this fraction of the width.
    RopeVisit? ropeVisit;
    double nextRopeVisit = double.PositiveInfinity;
    static readonly Dictionary<string, double> ropeX = new()
    {
        ["santa_rope_down"] = 0.275, ["santa_rope_wave"] = 0.759, ["santa_rope_give"] = 0.336, ["santa_rope_up"] = 0.345,
    };
    /// Where the present is in santa_rope_give, as fractions of its width and of its height from the top.
    static readonly Double2 presentInHand = new(0.66, 0.52);

    // The ice rink.
    Rink? rink;
    uint? rinkWindow;
    Rect? rinkRect;
    double rinkAlpha = 0.0;
    /// Each window owner's process name, lower case (the Mac keeps bundle ids).
    readonly Dictionary<uint, string> bundleIDs = new();
    /// Spotify, Apple Music and iTunes, by process name (the Mac's com.spotify.client and com.apple.Music).
    static readonly HashSet<string> musicApps = new() { "spotify", "applemusic", "itunes" };
    static readonly string[] skaterFiles = ["skater_child", "skater_woman", "skater_man", "skater_penguin"];

    public PlaySystem(SettledSnow settled, ToySystem toys)
    {
        this.settled = settled;
        this.toys = toys;
    }

    public void updateScreens()
    {
        screens = Screens.all.ToList();
        icicleLayouts.Clear();
    }

    public void update(WindowSnapshot snapshot)
    {
        this.snapshot = snapshot;
    }

    public bool isFighting => fightUntil is not null;

    double _yetiSpeed = 1.0;
    /// The speed sliders: they apply at once, also to a visit under way.
    public double yetiSpeed
    {
        get => _yetiSpeed;
        set { _yetiSpeed = value; if (yeti is not null) yeti.speed = value; }
    }
    double _thiefSpeed = 1.0;
    public double thiefSpeed
    {
        get => _thiefSpeed;
        set
        {
            _thiefSpeed = value;
            if (thief is ThiefRaid raid)
            {
                raid.speed = value;
                thief = raid;
            }
        }
    }
    public bool yetiVisiting => yeti is not null || pendingVisit == VisitKind.yeti;
    public bool thiefVisiting => thief is not null || pendingVisit == VisitKind.thief;
    public bool santaOnRope => ropeVisit is not null;
    public bool foxVisiting => fox is not null;

    /// Snowmen on the bottom of the main screen, for the companion fox.
    public List<Companion.Snowman> snowmenForFox
    {
        get
        {
            var ids = new HashSet<int>(groundSnowmen().Select(m => m.id));
            return snowmanStacks().Where(s => ids.Contains(s.bottom.id)).Select(stack =>
            {
                int? on = null;
                if (stack.bottom.support is Snowball.Support.Surface surface) on = surface.id;
                return new Companion.Snowman(id: stack.bottom.id,
                                             ground: new Double2(stack.bottom.position.x, stack.bottom.position.y - stack.bottom.radius),
                                             radius: stack.bottom.radius,
                                             hasScarf: wearsScarf(stack.bottom.id) && !scarfGone.ContainsKey(stack.bottom.id),
                                             surface: on);
            }).ToList();
        }
    }

    /// The companion took a snowman's scarf, or let go of it. Should he never let go (turned off, say),
    /// it goes back by itself after five minutes.
    public void companionTookScarf(int id) => scarfGone[id] = Clock.now + 300;
    public void companionGaveScarfBack(int id) => scarfGone.Remove(id);

    /// Calls the fox now. He comes for a snowman's scarf; with no snowman on the ground, one is
    /// built for him first.
    public void sendFox()
    {
        if (fox is not null) return;
        var now = Clock.now;
        scarfGone.Clear();
        foxCalledAt = now;
        if (groundSnowmen().Count == 0) toys.buildSnowman(atFraction: null);
        nextFox = now + 1.5;
    }
    public bool hasGingerbreadMan => gingerbread is not null;

    /// How many times the gingerbread man has been caught on this computer (toys.json, the Mac's
    /// UserDefaults key).
    public int gingerbreadCaught
    {
        get
        {
            try { return ToyStore.get(caughtKey)?.GetValue<int>() ?? 0; }
            catch (Exception) { return 0; }
        }
    }

    // MARK: Actions

    /// Drive: the plough appears under the pointer and follows it. Again to park it.
    public void toggleDrive()
    {
        if (drive is not null)
        {
            drive = null;
        }
        else
        {
            var at = Pointer.location;
            var surface = settled.surface(under: at, slack: 4);
            drive = new Drive
            {
                x = at.x, y = surface?.y ?? groundTop(at.x), direction = 1,
                scale = (surface?.id ?? -1) < 0 ? 1 : 0.6,
            };
            lastMove = Clock.now;
        }
        onRunningChange?.Invoke();
    }

    /// Santa comes down a rope over the front window (or over the drift) and leaves a present.
    public void callSanta()
    {
        if (ropeVisit is not null || screens.Count == 0) return;
        var main = screens[0];
        var frame = main.frame;
        // The Mac's top is under the menu bar; here the top of the work area (under a taskbar at the top).
        var top = main.visibleFrame.maxY;
        var x = frame.minX + frame.width * SwiftRandom.random(R.closed(0.55, 0.75), ref rng);
        var stop = groundTop(x) + RopeVisit.santaHeight + 4;
        var windows = snapshot.windows;
        for (int index = 0; index < windows.Count; index++)
        {
            var window = windows[index];
            if (window.layer != 0) continue;
            var w = window.frame;
            if (!(w.width >= 300 && w.height >= 160 && w.midX >= frame.minX && w.midX < frame.maxX &&
                  w.maxY + RopeVisit.santaHeight + 60 < top)) continue;
            var spotX = w.minX + w.width * SwiftRandom.random(R.closed(0.55, 0.8), ref rng);
            var spot = new Double2(spotX, w.maxY + 30);
            var covered = false;
            for (int i = 0; i < index; i++) if (windows[i].frame.contains(spot)) { covered = true; break; }
            if (covered) continue;
            x = spotX;
            stop = w.maxY + RopeVisit.santaHeight - 4;
            break;
        }
        ropeVisit = new RopeVisit(x: x, top: top, stop: stop);
        onRunningChange?.Invoke();
    }

    /// Grows the icicles at once and keeps them for half a minute, then they melt as usual.
    public void growIciclesNow()
    {
        iciclePreviewUntil = Clock.now + 30;
        icicleGrowth = 1;
    }

    public void sendGingerbreadMan()
    {
        if (gingerbread is not null || screens.Count == 0) return;
        var screen = screens[0].frame;
        gingerbread = new GingerbreadRun(minX: screen.minX, maxX: screen.maxX);
        onRunningChange?.Invoke();
    }

    /// Snowmen throw snowballs at each other by turns, wherever they stand (the ground or a window top),
    /// until one has been hit three times and breaks, or a minute has gone. Builds two on the ground if
    /// there are not two already.
    public void startFight()
    {
        if (fightUntil is not null)
        {
            endFight();
            return;
        }
        var standing = standingSnowmen();
        if (screens.Count == 0) return;
        var screen = screens[0].frame;
        if (standing.Count == 0)
        {
            toys.buildSnowman(atFraction: 0.22);
            toys.buildSnowman(atFraction: 0.78);
        }
        else if (standing.Count == 1)
        {
            var x = (standing[0].bottom.position.x - screen.minX) / screen.width;
            toys.buildSnowman(atFraction: x < 0.5 ? Math.Min(0.85, x + 0.5) : Math.Max(0.15, x - 0.5));
        }
        var now = Clock.now;
        fightUntil = now + 60;
        fight = new SnowballFight(now, ref rng);
        onRunningChange?.Invoke();
    }

    void endFight()
    {
        fightUntil = null;
        fight = null;
        onRunningChange?.Invoke();
    }

    // MARK: Step

    /// Every screen's renderer calls this each frame; only the first call per frame does anything.
    public void step(double now)
    {
        var dt = Math.Min(now - lastStep, 0.1);
        if (!(dt > 0.004)) return;
        lastStep = now;

        var current = Pointer.location;
        pointerVelocity = pointerVelocity * 0.35 + (current - pointer) / dt * 0.65;
        if (current != pointer) lastMove = now;
        pointer = current;

        stepAway(now);
        stepThrowing(dt, now);
        stepFox(dt, now);
        stepBlower(dt, now);
        stepDrive(dt, now);
        stepGingerbread(dt);
        stepFight(now);
        stepVisits(dt, now);
        stepRink(dt);
        stepRope(dt, now);
        if (bits.Count > 0)
        {
            var span = CollectionsMarshal.AsSpan(bits);
            for (int i = 0; i < span.Length; i++)
            {
                span[i].age += dt;
                span[i].velocity.y -= 700 * dt;
                span[i].velocity.x *= Math.Max(0, 1 - 1.2 * dt);
                span[i].position += span[i].velocity * dt;
            }
            bits.RemoveAll(b => b.age > b.life);
        }
        settled.flushToyChanges();
    }

    static readonly Float4 white95 = new(1, 1, 1, 0.95f);

    void burst(Double2 at, int count, Float4? colour = null, ClosedRange<double>? speed = null, bool glow = false)
    {
        var p = at;
        var c = colour ?? white95;
        var s0 = speed ?? R.closed(60.0, 220.0);
        for (int n = 0; n < count; n++)
        {
            var angle = SwiftRandom.random(R.closed(0.15, Math.PI - 0.15), ref rng);
            var s = SwiftRandom.random(s0, ref rng);
            bits.Add(new Bit
            {
                position = p, velocity = new Double2(Math.Cos(angle) * s, Math.Sin(angle) * s),
                life = SwiftRandom.random(R.closed(0.45, 0.9), ref rng),
                size = SwiftRandom.random(R.closed(2f, 4.5f), ref rng), colour = c, glow = glow,
            });
        }
        if (bits.Count > 400) bits.RemoveRange(0, bits.Count - 400);
    }

    /// A snowman has just been finished: a sparkle over its head and a puff of snow.
    public void celebrateSnowman(Double2 head, double radius)
    {
        burst(head + new Double2(0, radius * 0.7), 16, new Float4(1, 0.9f, 0.55f, 1), R.closed(70.0, 240.0), glow: true);
        burst(head, 10, speed: R.closed(50.0, 170.0));
    }

    // MARK: Throwing

    void stepThrowing(double dt, double now)
    {
        if (throwEnabled && Pointer.control && now - lastThrow > 0.22 &&
            Throwing.launch(pointerVelocity) is Double2 velocity)
        {
            lastThrow = now;
            projectiles.Add(new Projectile(position: pointer, velocity: velocity, radius: 7, owner: Projectile.Owner.pointer));
            if (projectiles.Count > 24) projectiles.RemoveAt(0);
        }
        if (projectiles.Count == 0) return;
        var surfaces = settled.landingSurfaces;
        var stacks = snowmanStacks();
        var floor = (screens.Count > 0 ? screens.Min(s => s.frame.minY) : 0) - 200;
        var kept = new List<Projectile>();
        foreach (var projectile in projectiles)
        {
            var p = projectile;
            var before = p.position;
            Throwing.step(ref p, dt);
            if (p.age > Throwing.maxAge || p.position.y < floor) continue;

            // The companion fox.
            if (p.owner is Projectile.Owner.Pointer && companionHit is { } hitCompanion && hitCompanion(p.position))
            {
                burst(p.position, 16);
                continue;
            }
            // The fox.
            if (p.owner is Projectile.Owner.Pointer && fox is FoxRun run)
            {
                var rect = foxRect(run);
                if (Throwing.hits(p, rect.minX, rect.minY, rect.width, rect.height))
                {
                    burst(p.position, 16);
                    if (run.hit() is FoxRun.Event.DroppedScarf && foxTarget is int id) scarfGone.Remove(id);
                    fox = run;
                    continue;
                }
            }
            // The raccoon: the snowmen's balls and yours.
            if (p.owner is not Projectile.Owner.Visitor && thief is ThiefRaid raid && thiefRect() is Rect thiefBox &&
                Throwing.hits(p, thiefBox.minX, thiefBox.minY, thiefBox.width, thiefBox.height))
            {
                burst(p.position, 18);
                // Under the tree he flinches and keeps hold; otherwise he takes it on the head.
                thiefBody.pose = raid.hasTree ? "thief_haul_hit" : "thief_hit";
                thiefBody.poseUntil = now + 0.45;
                if (raid.hit() is [ThiefRaid.Event.droppedTree]) toys.returnTree();
                thief = raid;
                continue;
            }
            // The gingerbread man ducks: a hit makes him jump, not stop.
            // Snowmen: a thrown ball bursts on any snowman but the one that threw it.
            Stack? hitSnowman = null;
            foreach (var stack in stacks)
            {
                if (p.owner is Projectile.Owner.Snowman { id: var owner } && owner == stack.bottom.id) continue;
                foreach (var ball in new[] { stack.bottom, stack.middle, stack.head })
                {
                    var d = p.position - ball.position;
                    if (Math.Sqrt(d.x * d.x + d.y * d.y) < ball.radius + p.radius)
                    {
                        hitSnowman = stack;
                        break;
                    }
                }
                if (hitSnowman is not null) break;
            }
            if (hitSnowman is Stack hitStack)
            {
                burst(p.position, 14);
                if (p.owner is Projectile.Owner.Visitor)
                {
                    // The yeti's second ball breaks it.
                    if (yetiBreaks.Remove(hitStack.bottom.id))
                    {
                        toys.breakSnowman(hitStack.bottom.id);
                        yetiBody.pose = "yeti_laugh";
                        yetiBody.poseUntil = now + 0.9;
                    }
                }
                else
                {
                    snowmanHit(hitStack);
                }
                continue;
            }
            // Window tops and the drift.
            var landed = false;
            if (p.velocity.y < 0)
            {
                foreach (var surface in surfaces)
                {
                    if (surface.cell(p.position.x) is not int cell) continue;
                    var top = surface.y + (settled.snowHeight(surface.id, cell) ?? 0) * 0.6;
                    if (before.y - p.radius >= top - 1 && p.position.y - p.radius <= top)
                    {
                        burst(new Double2(p.position.x, top + 2), 12);
                        landed = true;
                        break;
                    }
                }
            }
            if (!landed) kept.Add(p);
        }
        projectiles = kept;
    }

    // MARK: Snowmen

    struct Stack
    {
        public Snowball bottom;
        public Snowball middle;
        public Snowball head;
    }

    /// The snowman (by his bottom ball) has a scarf on, for the fox to take.
    bool wearsScarf(int id) => toys.wardrobe.outfit(id)[WearSlot.neck] is Wear neck && neck.isScarf;

    List<Stack> snowmanStacks()
    {
        var balls = toys.snowballs.balls;
        if (balls.Count < 3) return new();
        var byID = new Dictionary<int, Snowball>();
        foreach (var ball in balls) byID[ball.id] = ball;
        var output = new List<Stack>();
        foreach (var ids in toys.snowballs.snowmen)
        {
            if (!byID.TryGetValue(ids[0], out var b) || !byID.TryGetValue(ids[1], out var m) || !byID.TryGetValue(ids[2], out var h)) continue;
            output.Add(new Stack { bottom = b, middle = m, head = h });
        }
        return output;
    }

    /// Snowmen standing on an edge (the ground or a window top), not carried or falling.
    List<Stack> standingSnowmen() =>
        snowmanStacks().Where(stack => stack.bottom.support is Snowball.Support.Surface).ToList();

    /// Snowmen standing on the bottom of the main screen (the ground: the top of its taskbar).
    List<(int id, double x)> groundSnowmen()
    {
        if (screens.Count == 0) return new();
        var screen = screens[0].frame;
        var output = new List<(int id, double x)>();
        foreach (var stack in snowmanStacks())
        {
            if (stack.bottom.support is not Snowball.Support.Surface { id: var id } || !(id < 0) ||
                !(screen.minX <= stack.bottom.position.x && stack.bottom.position.x < screen.maxX)) continue;
            output.Add((id: stack.bottom.id, x: stack.bottom.position.x));
        }
        return output;
    }

    // MARK: The fox

    void stepFox(double dt, double now)
    {
        var men = groundSnowmen();
        var present = new HashSet<int>(men.Select(m => m.id));
        scarfGone = scarfGone.Where(e => e.Value > now && present.Contains(e.Key)).ToDictionary(e => e.Key, e => e.Value);
        if (!foxEnabled)
        {
            fox = null;
            nextFox = double.PositiveInfinity;
            return;
        }
        if (fox is not FoxRun run)
        {
            var candidates = men.Where(m => !scarfGone.ContainsKey(m.id) && wearsScarf(m.id)).ToList();
            if (candidates.Count == 0 || screens.Count == 0)
            {
                // A snowman built for a called fox takes a moment to land.
                if (foxCalledAt is double called && now - called < 10) return;
                foxCalledAt = null;
                nextFox = double.PositiveInfinity;
                return;
            }
            var screen = screens[0].frame;
            if (foxCalledAt is not null)
            {
                nextFox = Math.Min(nextFox, now + 1.5);
                foxCalledAt = null;
            }
            // The first visit comes a little while after a snowman is built.
            if (nextFox == double.PositiveInfinity) nextFox = now + SwiftRandom.random(R.closed(20.0, 45.0), ref rng);
            if (!(now >= nextFox)) return;
            var target = SwiftRandom.randomElement(candidates, ref rng);
            // The companion goes for it himself; if he can't just now (asleep, say), he tries again soon.
            if (companionHeist is { } heist)
            {
                nextFox = heist(target.id) ? now + SwiftRandom.random(R.closed(150.0, 300.0), ref rng) : now + 30;
                return;
            }
            fox = new FoxRun(targetX: target.x, screenMinX: screen.minX, screenMaxX: screen.maxX);
            foxTarget = target.id;
            onRunningChange?.Invoke();
            return;
        }
        double? targetX = null;
        foreach (var m in men) if (m.id == foxTarget) { targetX = m.x; break; }
        var @event = run.step(dt, targetX);
        switch (@event)
        {
            case FoxRun.Event.GrabbedScarf:
                if (foxTarget is int grabbed) scarfGone[grabbed] = double.PositiveInfinity;
                break;
            case FoxRun.Event.Escaped escaped:
                // Gets bored of it and gives it back after a couple of minutes.
                if (escaped.withScarf && foxTarget is int id) scarfGone[id] = now + 120;
                fox = null;
                foxTarget = null;
                nextFox = now + SwiftRandom.random(R.closed(150.0, 300.0), ref rng);
                onRunningChange?.Invoke();
                return;
        }
        fox = run;
    }

    struct FoxLook
    {
        public string file;
        public double height;
        public double spin;

        public FoxLook(string file, double height, double spin)
        {
            this.file = file;
            this.height = height;
            this.spin = spin;
        }
    }

    static FoxLook foxLook(FoxRun run) => run.phase switch
    {
        FoxRun.Phase.Sneaking => new FoxLook("fox_sneak", 46, 0),
        FoxRun.Phase.Gloating => new FoxLook("fox_smug", 76, 0),
        FoxRun.Phase.Fleeing f => new FoxLook(f.withScarf ? "fox_run" : "fox_sneak", f.withScarf ? 52 : 46, 0),
        _ => new FoxLook("fox_hit", 62, run.phaseTime * 7),
    };

    Rect foxRect(FoxRun run)
    {
        var @base = groundTop(run.x);
        return new Rect(run.x - 55, @base, 110, 58);
    }

    // MARK: The snowblower

    void stepBlower(double dt, double now)
    {
        var holding = snowblowerEnabled && Pointer.shift && now - lastMove < 0.5;
        if (holding && settled.surface(under: pointer, slack: 8) is LandingSurface surface && pointer.y - surface.y < 70)
        {
            var b = blower ?? new Blower { position = new Double2(pointer.x, surface.y), direction = 1, scale = 1, alpha = 0 };
            if (pointerVelocity.x > 25) b.direction = 1; else if (pointerVelocity.x < -25) b.direction = -1;
            b.position = new Double2(pointer.x, surface.y);
            b.scale = surface.id < 0 ? 1 : 0.65;
            b.alpha = Math.Min(1, b.alpha + dt * 6);
            var reach = 30 * b.scale;
            var area = settled.clearSurface(surface.id, fromGlobalX: pointer.x - reach, toGlobalX: pointer.x + reach,
                                            fraction: (float)Math.Min(1, dt * 7));
            if (area > 0.5)
            {
                // Out of the chute, up and forward.
                var chute = b.position + new Double2(b.direction * 30 * b.scale, 48 * b.scale);
                var count = Math.Min(5, 1 + (int)(area / 25));
                for (int n = 0; n < count; n++)
                {
                    bits.Add(new Bit
                    {
                        position = chute,
                        velocity = new Double2(b.direction * SwiftRandom.random(R.closed(90.0, 260.0), ref rng),
                                               SwiftRandom.random(R.closed(180.0, 360.0), ref rng)),
                        life = SwiftRandom.random(R.closed(0.5, 1.0), ref rng),
                        size = SwiftRandom.random(R.closed(2f, 4f), ref rng), colour = new Float4(1, 1, 1, 0.9f),
                    });
                }
            }
            blower = b;
        }
        else if (blower is Blower fading)
        {
            fading.alpha -= dt * 5;
            blower = fading.alpha > 0 ? fading : null;
        }
    }

    // MARK: The driven plough

    void stepDrive(double dt, double now)
    {
        if (drive is not Drive d) return;
        // Parked and forgotten: put it away.
        if (now - lastMove > 40)
        {
            drive = null;
            onRunningChange?.Invoke();
            return;
        }
        var surface = settled.surface(under: pointer, slack: 4);
        var targetY = surface?.y ?? groundTop(pointer.x);
        var targetScale = (surface?.id ?? -1) < 0 ? 1.0 : 0.6;
        d.scale += (targetScale - d.scale) * Math.Min(1, dt * 6);
        var dx = pointer.x - d.x;
        if (Math.Abs(dx) > 6) d.direction = dx > 0 ? 1 : -1;
        d.x += Math.Max(-280 * dt, Math.Min(280 * dt, dx));
        var dy = targetY - d.y;
        d.y += Math.Max(-900 * dt, Math.Min(900 * dt, dy));
        if (surface is LandingSurface under && Math.Abs(d.y - under.y) < 3)
        {
            var half = ToySystem.ploughSize.x / 2 * d.scale;
            var area = settled.clearSurface(under.id, fromGlobalX: d.x - half * 0.8 * d.direction, toGlobalX: d.x + half * 1.1 * d.direction);
            if (area > 1)
            {
                var blade = new Double2(d.x + half * d.direction, d.y + 10 * d.scale);
                var count = Math.Min(6, 1 + (int)(area / 30));
                for (int n = 0; n < count; n++)
                {
                    bits.Add(new Bit
                    {
                        position = blade,
                        velocity = new Double2(d.direction * SwiftRandom.random(R.closed(60.0, 200.0), ref rng),
                                               SwiftRandom.random(R.closed(80.0, 240.0), ref rng)),
                        life = SwiftRandom.random(R.closed(0.4, 0.8), ref rng),
                        size = SwiftRandom.random(R.closed(2.5f, 5f), ref rng), colour = white95,
                    });
                }
            }
        }
        drive = d;
    }

    // MARK: The gingerbread man

    void stepGingerbread(double dt)
    {
        if (gingerbread is not GingerbreadRun man) return;
        var @base = groundTop(man.x);
        var @event = man.step(dt, pointer, @base, gingerbreadSize);
        gingerbreadBaseY = @base;
        switch (@event)
        {
            case GingerbreadRun.Event.caught:
            {
                var centre = new Double2(man.x, @base + man.lift + gingerbreadSize.y / 2);
                burst(centre, 26, new Float4(1, 0.82f, 0.35f, 1), R.closed(80.0, 300.0), glow: true);
                burst(centre, 10, new Float4(0.62f, 0.36f, 0.16f, 1), R.closed(40.0, 160.0));
                ToyStore.set(caughtKey, gingerbreadCaught + 1);
                gingerbread = null;
                onRunningChange?.Invoke();
                return;
            }
            case GingerbreadRun.Event.left:
                gingerbread = null;
                onRunningChange?.Invoke();
                return;
            case GingerbreadRun.Event.touched:
                burst(new Double2(man.x, @base + 20), 8, new Float4(0.62f, 0.36f, 0.16f, 1), R.closed(40.0, 140.0));
                break;
        }
        gingerbread = man;
    }

    // MARK: The snowball fight

    void stepFight(double now)
    {
        if (fightUntil is not double until || fight is not SnowballFight current) return;
        if (now > until || current.isOver)
        {
            endFight();
            return;
        }
        var stacks = standingSnowmen();
        if (current.thrower(stacks.Select(s => s.bottom.id).ToList(), now, ref rng) is not int id) return;
        var found = stacks.FindIndex(s => s.bottom.id == id);
        if (found < 0) return;
        var stack = stacks[found];
        // At the nearest other snowman, wherever it stands.
        Stack? nearest = null;
        double best = 0;
        foreach (var s in stacks)
        {
            if (s.bottom.id == id) continue;
            var a = s.bottom.position - stack.bottom.position;
            var d2 = a.x * a.x + a.y * a.y;
            if (nearest is null || d2 < best)
            {
                nearest = s;
                best = d2;
            }
        }
        if (nearest is not Stack other) return;
        double side = other.bottom.position.x > stack.bottom.position.x ? 1 : -1;
        var r = stack.middle.radius;
        var hand = stack.middle.position + new Double2(side * r * 2.0, r * 1.0);
        // Mostly on target; now and then wide or short.
        var wide = SwiftRandom.random(R.halfOpen(0.0, 1.0), ref rng) < 0.25;
        var spread = wide ? other.middle.radius * 2.6 : 6;
        var aimAt = SwiftRandom.randomElement(new[] { other.head, other.middle }, ref rng).position
            + new Double2(SwiftRandom.random(R.closed(-spread, spread), ref rng), SwiftRandom.random(R.closed(-spread, spread), ref rng));
        var dv = aimAt - hand;
        var time = Math.Min(1.6, Math.Max(0.7, 0.55 + Math.Sqrt(dv.x * dv.x + dv.y * dv.y) / 1300));
        projectiles.Add(new Projectile(position: hand, velocity: Throwing.aim(hand, aimAt, time),
                                       radius: ballRadius(stack), owner: Projectile.Owner.snowman(id)));
    }

    /// A snowball hit this snowman. In a fight, the third hit breaks it into snow, which settles on
    /// whatever it stands on; the one left standing gives a little cheer.
    void snowmanHit(Stack stack)
    {
        if (fight is not SnowballFight current) return;
        var fighters = standingSnowmen().Select(s => s.bottom.id).ToList();
        var breaks = current.hit(stack.bottom.id, fighters);
        if (!breaks) return;
        toys.breakSnowman(stack.bottom.id);
        if (current.winner is int winner)
        {
            foreach (var w in standingSnowmen())
            {
                if (w.bottom.id != winner) continue;
                celebrateSnowman(w.head.position, w.head.radius);
                break;
            }
        }
    }

    // MARK: The yeti and the raccoon

    /// The yeti comes: he breaks each snowman (missing once first) and fells the tree, then vanishes.
    public void sendYeti()
    {
        // Pressed again while he's here: he goes at once.
        if (yeti is not null)
        {
            burst(new Double2(yetiBody.x, yetiBody.y + 50), 40, speed: R.closed(80.0, 300.0));
            yeti = null;
            yetiBreaks = new();
            yetiLoot = new();
            onRunningChange?.Invoke();
            return;
        }
        if (pendingVisit is not null) return;
        pendingVisit = VisitKind.yeti;
        pendingUntil = Clock.now + 2.5;
        onRunningChange?.Invoke();
    }

    /// The raccoon comes for the tree; two snowmen chase him off.
    public void sendTreeThief()
    {
        if (thief is ThiefRaid raid)
        {
            if (raid.hasTree) toys.returnTree();
            burst(new Double2(thiefBody.x, thiefBody.y + 30), 30, speed: R.closed(80.0, 260.0));
            thief = null;
            onRunningChange?.Invoke();
            return;
        }
        if (pendingVisit is not null) return;
        pendingVisit = VisitKind.thief;
        pendingUntil = Clock.now + 2.5;
        onRunningChange?.Invoke();
    }

    /// The screen whose span holds `x`, else the main screen.
    Rect? screenFrame(double x)
    {
        foreach (var s in screens) if (s.frame.minX <= x && x < s.frame.maxX) return s.frame;
        return screens.Count > 0 ? screens[0].frame : null;
    }

    /// Where a visitor sets off from: the edge of the screen nearer the tree on the ground, or the far end
    /// of the tree's window, where he pops up.
    (double x, double y, bool popsUp)? entrance((Double2 @base, double height, uint? host)? spot)
    {
        if (spot is { host: uint id } s)
        {
            foreach (var window in snapshot.windows)
            {
                if (window.id != id) continue;
                var frame = window.frame;
                double left = s.@base.x - frame.minX, right = frame.maxX - s.@base.x;
                return (left > right ? frame.minX + 40 : frame.maxX - 40, s.@base.y, true);
            }
        }
        Rect? found = null;
        if (spot is { } at)
        {
            foreach (var sc in screens) if (sc.frame.minX <= at.@base.x && at.@base.x < sc.frame.maxX) { found = sc.frame; break; }
        }
        if (found is null && screens.Count > 0) found = screens[0].frame;
        if (found is not Rect screen) return null;
        var target = spot?.@base.x ?? screen.midX;
        var x = target < screen.midX ? screen.minX - 60 : screen.maxX + 60;
        return (x, groundTop(Math.Min(Math.Max(x, screen.minX + 1), screen.maxX - 1)), false);
    }

    void stepVisits(double dt, double now)
    {
        if (pendingVisit is VisitKind kind && (toys.treeSpot is not null || now > pendingUntil))
        {
            pendingVisit = null;
            var spot = toys.treeSpot;
            if (entrance(spot) is { } start)
            {
                switch (kind)
                {
                    case VisitKind.yeti:
                    {
                        var near = spot?.@base.x ?? start.x;
                        var screen = screenFrame(near) ?? Rect.zero;
                        yeti = new YetiRaid(x: start.x, screenMinX: screen.minX, screenMaxX: screen.maxX) { speed = yetiSpeed };
                        yetiBody = new Body(start.x, start.y);
                        yetiBreaks = new();
                        yetiLoot = new();
                        if (start.popsUp) burst(new Double2(start.x, start.y + 40), 30, speed: R.closed(80.0, 260.0));
                        break;
                    }
                    case VisitKind.thief:
                    {
                        if (spot is { } treeSpot && screens.FirstOrDefault(s => s.frame.minX <= treeSpot.@base.x &&
                                                                                 treeSpot.@base.x < s.frame.maxX) is ScreenInfo info)
                        {
                            var screen = info.frame;
                            var raid = new ThiefRaid(x: start.x, screenMinX: screen.minX, screenMaxX: screen.maxX);
                            raid.speed = thiefSpeed;
                            thief = raid;
                            thiefBody = new Body(start.x, start.y);
                            thiefTreeX = treeSpot.@base.x;
                            thiefTreeHeight = treeSpot.height;
                            thiefSince = now;
                            helpers = new();
                            if (start.popsUp) burst(new Double2(start.x, start.y + 30), 24, speed: R.closed(80.0, 240.0));
                        }
                        break;
                    }
                }
            }
            onRunningChange?.Invoke();
        }
        stepYeti(dt, now);
        stepThief(dt, now);
    }

    /// Keeps a visitor's feet on whatever is under him; off the end of a window he drops.
    void settle(ref Body body, double dt)
    {
        var top = toys.floorTop(body.x, below: body.y + 30);
        if (top < body.y - 1)
        {
            body.fall -= 1600 * dt;
            body.y = Math.Max(top, body.y + body.fall * dt);
        }
        else
        {
            body.y = top;
            body.fall = 0;
        }
    }

    void stepYeti(double dt, double now)
    {
        if (yeti is not YetiRaid raid) return;
        var snowmen = standingSnowmen().Where(s => !yetiBreaks.Contains(s.bottom.id)).ToList();
        double? treeX = null;
        if (toys.treeSpot is { } spot && Math.Abs(spot.@base.y - yetiBody.y) < 30) treeX = spot.@base.x;
        var before = raid.x;
        var loot = new List<(int id, double x)>();
        if (raid.phase is YetiRaid.Phase.Looting) loot = toys.loot(near: yetiBody.x, floorY: yetiBody.y, reach: 420);
        var events = raid.step(dt, now, snowmen.Select(s => (id: s.bottom.id, x: s.bottom.position.x)).ToList(), treeX, loot);
        yetiBody.x = raid.x;
        yetiBody.stride += Math.Abs(raid.x - before);
        settle(ref yetiBody, dt);
        var facing = raid.facing;
        foreach (var @event in events)
        {
            switch (@event)
            {
                case YetiRaid.Event.ThrowAt throwAt:
                {
                    var index = snowmen.FindIndex(s => s.bottom.id == throwAt.snowman);
                    if (index < 0) break;
                    var stack = snowmen[index];
                    var hand = new Double2(yetiBody.x + facing * 26, yetiBody.y + 84);
                    // The first sails over its head; the second goes home.
                    var target = throwAt.hits ? stack.middle.position
                        : stack.head.position + new Double2(facing * stack.head.radius * 2, stack.head.radius * 2.5 + 34);
                    var d = target - hand;
                    var time = Math.Min(1.3, Math.Max(0.55, 0.5 + Math.Sqrt(d.x * d.x + d.y * d.y) / 1300));
                    // The size of the one in his paw in the pictures.
                    projectiles.Add(new Projectile(position: hand, velocity: Throwing.aim(hand, target, time),
                                                   radius: yetiBallRadius, owner: Projectile.Owner.visitor));
                    if (throwAt.hits) yetiBreaks.Add(throwAt.snowman);
                    yetiBody.pose = "yeti_throw";
                    yetiBody.poseUntil = now + 0.35;
                    break;
                }
                case YetiRaid.Event.Chop chop:
                {
                    yetiBody.pose = "yeti_chop";
                    yetiBody.poseUntil = now + 0.3;
                    if (toys.treeSpot is { } tree)
                    {
                        var cut = new Double2(tree.@base.x - facing * 8, tree.@base.y + tree.height * 0.08);
                        burst(cut, 10, new Float4(0.62f, 0.42f, 0.22f, 1), R.closed(60.0, 200.0));
                        burst(cut + new Double2(0, tree.height * 0.5), 8, speed: R.closed(40.0, 140.0));
                        toys.knockTree(facing * 1.6);
                    }
                    if (chop.fells)
                    {
                        toys.fellTree(direction: facing);
                        yetiLootStride = yetiBody.stride;
                    }
                    break;
                }
                case YetiRaid.Event.PickUp pickUp:
                    if (toys.takeLoot(pickUp.id) is { } item)
                    {
                        yetiLoot.Add(item);
                        burst(new Double2(yetiBody.x + facing * 10, yetiBody.y + 10), 8, new Float4(1, 0.9f, 0.55f, 1),
                              R.closed(40.0, 140.0), glow: true);
                    }
                    break;
                case YetiRaid.Event.Escaped:
                    yetiLoot = new();
                    break;
                case YetiRaid.Event.Vanish:
                {
                    var middle = new Double2(yetiBody.x, yetiBody.y + 50);
                    burst(middle, 44, speed: R.closed(80.0, 300.0));
                    burst(middle, 14, new Float4(0.75f, 0.88f, 1, 1), R.closed(60.0, 220.0), glow: true);
                    break;
                }
            }
        }
        yeti = raid.isGone ? null : raid;
        if (raid.isGone)
        {
            yetiBreaks = new();
            yetiLoot = new();
            onRunningChange?.Invoke();
        }
    }

    void stepThief(double dt, double now)
    {
        if (thief is not ThiefRaid raid) return;
        var before = raid.x;
        var events = raid.step(dt, now, thiefTreeX);
        thiefBody.x = raid.x;
        thiefBody.stride += Math.Abs(raid.x - before);
        settle(ref thiefBody, dt);
        foreach (var @event in events)
        {
            switch (@event)
            {
                case ThiefRaid.Event.grabbed:
                {
                    // Two snowmen pop up, one ahead of him and one by the tree's place.
                    var screen = screenFrame(raid.x) ?? Rect.zero;
                    var ahead = Math.Min(Math.Max(raid.x + raid.facing * 260, screen.minX + 60), screen.maxX - 60);
                    var behind = Math.Min(Math.Max(thiefTreeX - raid.facing * 150, screen.minX + 60), screen.maxX - 60);
                    helpers = new[] { ahead, behind }.Select(x =>
                    {
                        burst(new Double2(x, thiefBody.y + 60), 16, new Float4(1, 0.9f, 0.55f, 1), R.closed(60.0, 200.0), glow: true);
                        return toys.buildSnowman(atX: x, above: thiefBody.y + 20, size: 0.75);
                    }).ToList();
                    nextHelperThrow = now + 1.4;
                    thiefBody.pose = "thief_startled";
                    thiefBody.poseUntil = now + 0.6;
                    break;
                }
                case ThiefRaid.Event.droppedTree:
                    toys.returnTree();
                    break;
                case ThiefRaid.Event.gone:
                    break;
            }
        }
        if (raid.hasTree)
        {
            // Over his shoulder, leaning back the way he came.
            var tilt = -raid.facing * 0.95;
            var height = thiefTreeHeight;
            var width = height * ToySystem.treeAspect;
            // In his raised fists: those of the pose he is in, or the first hauling pose's.
            var pose = RaidArt.picture(thiefPicture(raid, now));
            var haul = RaidArt.picture("thief_haul1");
            var grip = pose.grip ?? haul.grip ?? new Double2(0.9, 0.95);
            var frame = pose.grip is not null ? pose : haul;
            var size = frame.size * thiefScale;
            var paws = new Double2(thiefBody.x + (grip.x - frame.anchor.x) * size.x * raid.facing, thiefBody.y + grip.y * size.y);
            // Held by the trunk, just above the stand.
            var offset = ToySprites.treePoint(new Float2(0.5f, 0.1f), Float2.zero, new Float2((float)width, (float)height), (float)tilt);
            toys.carryTree(@base: paws - new Double2(offset.x, offset.y), tilt: tilt);
            // The snowmen pelt him, taking turns.
            var standing = standingSnowmen().Where(s => helpers.Contains(s.bottom.id)).ToList();
            if (now >= nextHelperThrow && standing.Count > 0)
            {
                var stack = standing[helperTurn % standing.Count];
                helperTurn += 1;
                nextHelperThrow = now + 1.0;
                double side = raid.x > stack.bottom.position.x ? 1 : -1;
                var hand = stack.middle.position + new Double2(side * stack.middle.radius * 2, stack.middle.radius);
                var target0 = new Double2(raid.x, thiefBody.y + 40);
                var d = target0 - hand;
                var time = Math.Min(1.2, Math.Max(0.5, 0.45 + Math.Sqrt(d.x * d.x + d.y * d.y) / 1300));
                var target = target0 + new Double2(raid.facing * raid.currentSpeed * time, 0);
                projectiles.Add(new Projectile(position: hand, velocity: Throwing.aim(hand, target, time),
                                               radius: ballRadius(stack), owner: Projectile.Owner.snowman(stack.bottom.id)));
            }
            // If nothing gets him, he gives up the tree anyway.
            if (now - thiefSince > 30)
            {
                for (int n = 0; n < ThiefRaid.hitsToDrop; n++)
                {
                    if (raid.hit() is [ThiefRaid.Event.droppedTree]) toys.returnTree();
                }
            }
        }
        else if (raid.phase is ThiefRaid.Phase.Grabbing)
        {
            toys.knockTree(Math.Sin(now * 18) * 6 * dt);
        }
        var gone = raid.phase == ThiefRaid.Phase.gone;
        thief = gone ? null : raid;
        if (gone) onRunningChange?.Invoke();
    }

    /// The raccoon's body, for snowballs to hit.
    Rect? thiefRect()
    {
        if (thief is null) return null;
        var h = thiefScale * 300;
        return new Rect(thiefBody.x - h * 0.4, thiefBody.y, h * 0.8, h);
    }

    string yetiPicture(YetiRaid raid, double now)
    {
        if (now < yetiBody.poseUntil && yetiBody.pose is string pose) return pose;
        return raid.phase switch
        {
            YetiRaid.Phase.Walking => (int)(yetiBody.stride / 24) % 2 == 0 ? "yeti_walk1" : "yeti_walk2",
            YetiRaid.Phase.Throwing => "yeti_windup",
            YetiRaid.Phase.Chopping => "yeti_axe_up",
            YetiRaid.Phase.Lingering l => l.until - now < 0.45 ? "yeti_startled" : "yeti_smug",
            YetiRaid.Phase.Looting => raid.carried == 0 && yetiBody.stride == yetiLootStride ? "yeti_laugh"
                : (int)(yetiBody.stride / 24) % 2 == 0 ? "yeti_sack_walk1" : "yeti_sack_walk2",
            // Down for it, then into the sack.
            YetiRaid.Phase.PickingUp p => p.until - now > YetiRaid.pickSeconds / 2 ? "yeti_stoop" : "yeti_stash",
            YetiRaid.Phase.Gloating => "yeti_sack_gloat",
            YetiRaid.Phase.Running => (int)(yetiBody.stride / 34) % 2 == 0 ? "yeti_sack_run1" : "yeti_sack_run2",
            _ => "yeti_smug",
        };
    }

    /// How far he had walked when the tree came down (he looks pleased until he sets off for the loot).
    double yetiLootStride = -1.0;

    static readonly string[] haulPictures = ["thief_haul1", "thief_haul3", "thief_haul2", "thief_haul3"];

    string thiefPicture(ThiefRaid raid, double now)
    {
        if (now < thiefBody.poseUntil && thiefBody.pose is string pose) return pose;
        return raid.phase switch
        {
            ThiefRaid.Phase.Sneaking => (int)(thiefBody.stride / 18) % 2 == 0 ? "thief_tiptoe1" : "thief_tiptoe2",
            // A pleased look at the tree first, then a tug.
            ThiefRaid.Phase.Grabbing g => g.until - now > ThiefRaid.grabSeconds - 0.35 ? "thief_smug" : "thief_tug",
            ThiefRaid.Phase.Carrying => haulPictures[(int)(thiefBody.stride / 12) % 4],
            _ => (int)(thiefBody.stride / 30) % 2 == 0 ? "thief_run1" : "thief_run2",
        };
    }

    /// One visitor's picture standing at `feet`, facing right in the art, flipped for left.
    static void appendVisitor(string name, Float2 feet, double facing, double scale, float bob,
                              TextureLibrary textures, SpriteBatch into)
    {
        var sprites = into;
        if (textures.texture(name) is not Texture texture) return;
        var pic = RaidArt.picture(name);
        var size = new Float2((float)(pic.size.x * scale), (float)(pic.size.y * scale));
        var dx = (float)(0.5 - pic.anchor.x) * size.x * (float)facing;
        sprites.add(new SpriteInstance(center: new Float2(feet.x, feet.y + 2), size: new Float2(size.x * 0.6f, 8), mode: SpriteInstance.Mode.shadow,
                                       color: new Float4(0, 0, 0, 0.35f)));
        var sprite = new SpriteInstance(center: new Float2(feet.x + dx, feet.y + size.y / 2 + bob), size: size, mode: SpriteInstance.Mode.texture);
        if (facing < 0) sprite.flipX();
        sprites.add(sprite, texture);
    }

    // MARK: Away

    void stepAway(double now)
    {
        if (!(now - lastIdleCheck >= 1)) return;
        var elapsed = Math.Min(now - lastIdleCheck, 5);
        lastIdleCheck = now;
        if (!(iciclesEnabled || now < iciclePreviewUntil))
        {
            icicleGrowth = 0;
            settled.rateBoost = 1;
            return;
        }
        idleSeconds = secondsIdle();
        if (now < iciclePreviewUntil)
        {
            icicleGrowth = 1;
            idleSeconds = Icicles.startAfter;
        }
        else
        {
            icicleGrowth = Icicles.step(icicleGrowth, idleSeconds, elapsed);
        }
        // While nobody is here, the snow settles faster too.
        settled.rateBoost = idleSeconds >= Icicles.startAfter ? 2.5f : 1;
    }

    /// Seconds since the last keyboard or mouse input (`GetLastInputInfo`). No permission needed.
    public static double secondsIdle() => Pointer.secondsIdle;

    // MARK: Santa on a rope

    static string ropeFile(RopeVisit.Phase phase) => phase switch
    {
        RopeVisit.Phase.waving => "santa_rope_wave",
        RopeVisit.Phase.giving => "santa_rope_give",
        RopeVisit.Phase.climbingUp => "santa_rope_up",
        _ => "santa_rope_down",
    };

    void stepRope(double dt, double now)
    {
        if (ropeVisit is null && now >= nextRopeVisit)
        {
            nextRopeVisit = now + SwiftRandom.random(R.closed(420.0, 900.0), ref rng);
            callSanta();
        }
        if (ropeVisit is not RopeVisit visit) return;
        if (visit.step(dt) == RopeVisit.Event.releasePresent && visit.santaTop is double top)
        {
            // Let go of the present where it is in his hand.
            var h = RopeVisit.santaHeight;
            var w = h * 146 / 420;
            var hand = presentInHand;
            var rope = ropeX.GetValueOrDefault("santa_rope_give", 0.5);
            toys.dropPresent(at: new Double2(visit.x + (hand.x - rope) * w, top - hand.y * h - ToySystem.presentHeight / 2));
        }
        if (visit.phase == RopeVisit.Phase.done)
        {
            ropeVisit = null;
            onRunningChange?.Invoke();
        }
        else
        {
            ropeVisit = visit;
        }
    }

    // MARK: The ice rink

    /// The process name of a window's owner, lower case (the Mac reads the bundle id). Reading a
    /// process's name needs no permission.
    string? bundleID(uint pid)
    {
        if (bundleIDs.TryGetValue(pid, out var cached)) return cached;
        var id = "";
        try
        {
            using var process = Process.GetProcessById((int)pid);
            id = process.ProcessName.ToLowerInvariant();
        }
        catch (Exception) { }
        bundleIDs[pid] = id;
        return id;
    }

    void stepRink(double dt)
    {
        (TrackedWindow window, Rect rect)? found = null;
        if (iceRinkEnabled && !behindWindows)
        {
            var windows = snapshot.windows;
            for (int index = 0; index < windows.Count; index++)
            {
                var window = windows[index];
                if (window.layer != 0) continue;
                if (bundleID(window.pid) is not string id || !musicApps.Contains(id) ||
                    !(window.frame.width >= 320 && window.frame.height >= 220)) continue;
                var frame = window.frame;
                var height = Math.Min(120, frame.height * 0.3);
                var rect = new Rect(frame.minX + 6, frame.minY + 6, frame.width - 12, height);
                var hidden = false;
                for (int i = 0; i < index; i++) if (windows[i].frame.intersects(rect)) { hidden = true; break; }
                if (hidden) continue;
                found = (window, rect);
                break;
            }
        }
        if (found is not { } f)
        {
            rinkAlpha = Math.Max(0, rinkAlpha - dt * 1.5);
            if (rinkAlpha == 0) { rink = null; rinkWindow = null; rinkRect = null; }
            return;
        }
        if (rinkWindow != f.window.id || rink is null)
        {
            rinkWindow = f.window.id;
            rink = new Rink(width: f.rect.width, kinds: skaterFiles.Length, seed: unchecked((ulong)f.window.id * 0x5EA7));
            rinkAlpha = 0;
        }
        rinkRect = f.rect;
        // Freezing over takes a couple of seconds.
        rinkAlpha = Math.Min(1, rinkAlpha + dt * 0.5);
        var r = f.rect;
        var skaterHeight = r.height * 0.75;
        double? pointerX = null;
        if (pointer.y >= r.minY && pointer.y <= r.minY + skaterHeight + 20 && pointer.x >= r.minX && pointer.x <= r.maxX)
        {
            pointerX = pointer.x - r.minX;
        }
        rink?.step(dt, width: r.width, pointerX: pointerX, pointerVelocityX: pointerVelocity.x, skaterWidth: skaterHeight * 0.6);
    }

    // MARK: Helpers

    /// The ground under `x`: the bottom of its screen on the Mac; on Windows the top of that screen's
    /// taskbar (`SettledSnow.groundY`), where the drift lies. Off every screen, the main screen's.
    double groundBaseline(double atX)
    {
        if (screens.Count == 0) return 0;
        var index = screens.FindIndex(s => s.frame.minX <= atX && atX < s.frame.maxX);
        return settled.groundY(index < 0 ? 0 : index);
    }

    /// The top of the drift at a global x (where things on the ground stand).
    double groundTop(double at) => groundBaseline(at) + (settled.groundHeight(atGlobalX: at) ?? 0) * 0.6;

    /// True when a window fills the screen (full screen). The Mac's helper; Windows keeps it in `ScreenTakeover`.
    public static bool coversScreen(Rect frame, Rect screen) => ScreenTakeover.coversScreen(frame, screen);

    // MARK: Drawing

    /// Adds this screen's sprites. `screen` is the screen's frame in global coordinates.
    public void appendSprites(SpriteBatch into, Rect screen, double now, TextureLibrary textures)
    {
        var sprites = into;
        var origin = new Double2(screen.minX, screen.minY);
        Float2 local(Double2 p) => new((float)(p.x - origin.x), (float)(p.y - origin.y));
        static Float2 size(Texture texture, double height) =>
            new((float)height * texture.width / texture.height, (float)height);

        appendRink(screen, now, textures, local, sprites);
        appendRope(now, textures, local, sprites);
        appendIcicles(screen, now, textures, local, sprites);
        appendClothes(now, textures, local, sprites);

        if (gingerbread is GingerbreadRun man &&
            textures.texture(man.leap is not null ? "gingerbread_leap" : "gingerbread_run") is Texture gingerbreadArt)
        {
            var s = size(gingerbreadArt, gingerbreadSize.y);
            var @base = local(new Double2(man.x, gingerbreadBaseY + man.lift));
            var gait = man.leap is null ? (float)Math.Sin(now * 16) : 0;
            sprites.add(new SpriteInstance(center: new Float2(@base.x, local(new Double2(man.x, gingerbreadBaseY)).y + 2),
                                           size: new Float2(s.x * 0.8f, 6), mode: SpriteInstance.Mode.shadow, color: new Float4(0, 0, 0, 0.35f)));
            var sprite = new SpriteInstance(center: new Float2(@base.x, @base.y + s.y / 2 + Math.Abs(gait) * 3), size: s, mode: SpriteInstance.Mode.texture,
                                            rotation: gait * 0.1f * (float)man.direction);
            if (man.direction < 0) sprite.flipX();
            sprites.add(sprite, gingerbreadArt);
        }

        if (fox is FoxRun run)
        {
            var look = foxLook(run);
            if (textures.texture(look.file) is Texture foxArt)
            {
                var s = size(foxArt, look.height);
                var groundY = groundTop(run.x);
                var moving = run.phase is FoxRun.Phase.Sneaking or FoxRun.Phase.Fleeing;
                var bob = moving ? (float)Math.Abs(Math.Sin(now * (run.phase == FoxRun.Phase.sneaking ? 14 : 18))) * 2.5f : 0;
                var @base = local(new Double2(run.x, groundY));
                sprites.add(new SpriteInstance(center: new Float2(@base.x, @base.y + 2), size: new Float2(s.x * 0.85f, 7), mode: SpriteInstance.Mode.shadow,
                                               color: new Float4(0, 0, 0, 0.35f)));
                var sprite = new SpriteInstance(center: new Float2(@base.x, @base.y + s.y / 2 + bob), size: s, mode: SpriteInstance.Mode.texture,
                                                rotation: (float)look.spin * (float)(-run.direction));
                if (run.direction < 0) sprite.flipX();
                sprites.add(sprite, foxArt);
            }
        }

        if (yeti is YetiRaid yetiRaid)
        {
            var running = yetiRaid.phase == YetiRaid.Phase.running;
            var moving = yetiRaid.phase == YetiRaid.Phase.walking || yetiRaid.phase == YetiRaid.Phase.looting || running;
            var bob = moving ? (float)Math.Abs(Math.Sin(yetiBody.stride / (running ? 34 : 24) * Math.PI)) * (running ? 6 : 3) : 0;
            // The loot goes in his sack (it is in the pictures).
            appendVisitor(yetiPicture(yetiRaid, now), local(new Double2(yetiBody.x, yetiBody.y)), yetiRaid.facing,
                          yetiScale, bob, textures, sprites);
        }
        if (thief is ThiefRaid thiefRaid)
        {
            appendVisitor(thiefPicture(thiefRaid, now), local(new Double2(thiefBody.x, thiefBody.y)), thiefRaid.facing,
                          thiefScale, 0, textures, sprites);
        }

        if (drive is Drive d && ToyLayer.ploughArt(textures) is Texture plough)
        {
            var s = new Float2((float)(ToySystem.ploughSize.x * d.scale), (float)(ToySystem.ploughSize.y * d.scale));
            var @base = local(new Double2(d.x, d.y));
            var bounce = (float)(Math.Sin(now * 19) * 0.6);
            sprites.add(new SpriteInstance(center: new Float2(@base.x, @base.y + 3), size: new Float2(s.x * 0.95f, 10 * (float)d.scale),
                                           mode: SpriteInstance.Mode.shadow, color: new Float4(0, 0, 0, 0.45f)));
            var sprite = new SpriteInstance(center: new Float2(@base.x, @base.y + s.y / 2 + bounce), size: s, mode: SpriteInstance.Mode.texture);
            if (d.direction < 0) sprite.flipX();
            sprites.add(sprite, plough);
            var flash = (float)Math.Max(0, Math.Sin(now * 6));
            sprites.add(new SpriteInstance(center: new Float2(@base.x - s.x * 0.31f * (float)d.direction, @base.y + s.y * 0.96f + bounce),
                                           size: Float2.repeating(46 * (float)d.scale), mode: SpriteInstance.Mode.glow,
                                           color: new Float4(1, 0.62f, 0.1f, 0.9f * flash)));
        }

        if (blower is Blower b && textures.texture("snowblower") is Texture blowerArt)
        {
            var s = size(blowerArt, 70 * b.scale);
            var @base = local(b.position);
            var shake = (float)Math.Sin(now * 40) * 0.8f;
            // The picture's machine sits in its left part; its spray goes off to the right.
            var sprite = new SpriteInstance(center: new Float2(@base.x + s.x * 0.18f * (float)b.direction, @base.y + s.y / 2 + shake),
                                            size: s, mode: SpriteInstance.Mode.texture, color: new Float4(1, 1, 1, (float)b.alpha));
            if (b.direction < 0) sprite.flipX();
            sprites.add(sprite, blowerArt);
        }

        foreach (var p in projectiles)
        {
            sprites.add(new SpriteInstance(center: local(p.position), size: Float2.repeating((float)(p.radius * 2)), mode: SpriteInstance.Mode.snowBall,
                                           p2: (float)(p.age * 9), p3: 0.37f));
        }
        foreach (var bit in bits)
        {
            var fade = (float)Math.Max(0, 1 - bit.age / bit.life);
            var c = bit.colour;
            if (bit.glow)
            {
                sprites.add(new SpriteInstance(center: local(bit.position), size: Float2.repeating(bit.size * 4), mode: SpriteInstance.Mode.glow,
                                               color: new Float4(c.x, c.y, c.z, c.w * fade * 0.7f)));
            }
            sprites.add(new SpriteInstance(center: local(bit.position), size: Float2.repeating(bit.size), mode: SpriteInstance.Mode.disc,
                                           color: new Float4(c.x, c.y, c.z, c.w * fade)));
        }
    }

    /// What each snowman wears and holds (Settings' choice, or what was put on him from the toolbar),
    /// drawn after every ball; and the piece being carried to a snowman.
    void appendClothes(double now, TextureLibrary textures, Func<Double2, Float2> local, SpriteBatch into)
    {
        var sprites = into;
        toys.scarflessSnowmen = new HashSet<int>(scarfGone.Keys);
        var pieces = toys.wornPieces(now).Select(p => p.frame).ToList();
        if (toys.heldWearFrame is WearFrame held) pieces.Add(held);
        foreach (var piece in pieces)
        {
            if (textures.texture(piece.wear.file) is not Texture texture) continue;
            sprites.add(new SpriteInstance(center: local(piece.centre), size: new Float2((float)piece.size.x, (float)piece.size.y),
                                           mode: SpriteInstance.Mode.texture, rotation: (float)piece.rotation), texture);
        }
    }

    void appendIcicles(Rect screen, double now, TextureLibrary textures, Func<Double2, Float2> local, SpriteBatch into)
    {
        var sprites = into;
        if (!(iciclesEnabled || Clock.now < iciclePreviewUntil) || !(icicleGrowth > 0.002)) return;
        var index = screens.FindIndex(s => s.frame == screen);
        if (index < 0) return;
        var ns = screens[index];
        var kinds = new[] { textures.texture("icicles_1"), textures.texture("icicles_2"), textures.texture("icicles_3") };
        var melting = idleSeconds < Icicles.startAfter;

        void hang(double edgeMinX, double edgeY, double width, string key, double maxHeight, Func<double, bool> skip)
        {
            if (!icicleLayouts.TryGetValue(key, out var spots))
            {
                // The Mac seeds with Swift's Hasher, which is seeded per launch too.
                spots = Icicles.layout(width, maxHeight, unchecked((ulong)(long)key.GetHashCode()));
                icicleLayouts[key] = spots;
            }
            foreach (var spot in spots)
            {
                var grown = Icicles.size(spot, icicleGrowth);
                if (!(grown > 0.04) || kinds[spot.kind] is not Texture texture) continue;
                var x = edgeMinX + spot.x;
                if (skip(x)) continue;
                var h = (float)(spot.height * (0.2 + 0.8 * grown));
                var w = h * texture.width / texture.height;
                var top = local(new Double2(x, edgeY));
                sprites.add(new SpriteInstance(center: new Float2(top.x, top.y - h / 2 + h * 0.1f), size: new Float2(w, h), mode: SpriteInstance.Mode.texture,
                                               color: new Float4(1, 1, 1, (float)Math.Min(1, grown * 3))), texture);
                if (melting && spot.seed < 0.6)
                {
                    // Drips from the tip while they melt.
                    var phase = (now * 0.8 + spot.seed * 7) % 1;
                    var tip = top.y - h * 0.92f;
                    var fall = (float)(phase * phase * 110);
                    sprites.add(new SpriteInstance(center: new Float2(top.x + w * 0.04f, tip - fall), size: new Float2(2.4f, 3.4f), mode: SpriteInstance.Mode.disc,
                                                   color: new Float4(0.85f, 0.93f, 1, (float)(0.85 * (1 - phase)))));
                }
            }
        }

        // Along the top of the screen (the Mac: under the menu bar), leaving the stretch the stockings hang
        // from clear (the Mac's notch). When an app has this screen full screen, they hang from the very top
        // of the screen, which is that window's top edge, as on the Mac. Windows has no menu bar: the edge
        // is the top of the work area, which is the top of the screen unless a taskbar is docked there.
        var windows = snapshot.windows;
        TrackedWindow? frontHere = null;
        foreach (var w in windows) if (w.layer == 0 && w.frame.midX >= screen.minX && w.frame.midX < screen.maxX) { frontHere = w; break; }
        var fullScreen = (frontHere is TrackedWindow front && coversScreen(front.frame, screen))
            || ScreenTakeover.TakenOver(screen, windows);
        var notch = ExtrasSystem.notchEdge(ns.frame, ns.visibleFrame);
        var menuY = fullScreen ? screen.maxY : ns.visibleFrame.maxY;
        hang(screen.minX, menuY, screen.width, $"menu{index}-{(int)screen.width}", 64,
             x => x > notch.minX - 30 && x < notch.maxX + 30);

        // Along the top of the front windows on this screen. A window whose top is at the top of the screen
        // (maximised, or full screen) already has the row above.
        var hung = 0;
        for (int i = 0; i < windows.Count; i++)
        {
            var window = windows[i];
            if (window.layer != 0) continue;
            if (hung >= 3) break;
            var frame = window.frame;
            if (!(frame.width >= 240 && frame.height >= 140 && frame.midX >= screen.minX && frame.midX < screen.maxX &&
                  frame.maxY < menuY - 30)) continue;
            hung += 1;
            var frontFrames = windows.Take(i).Select(w => w.frame).ToList();
            hang(frame.minX, frame.maxY, frame.width, $"w{window.id}-{(int)frame.width}", 44, x =>
            {
                var point = new Double2(x, frame.maxY - 8);
                return frontFrames.Any(r => r.contains(point));
            });
        }
    }

    void appendRope(double now, TextureLibrary textures, Func<Double2, Float2> local, SpriteBatch into)
    {
        var sprites = into;
        if (ropeVisit is not RopeVisit visit) return;
        var rope = new Float4(0.62f, 0.47f, 0.3f, 1);
        var shade = new Float4(0.42f, 0.3f, 0.18f, 1);
        // A gentle sway while he hangs there.
        var hanging = visit.phase == RopeVisit.Phase.waving || visit.phase == RopeVisit.Phase.giving;
        var sway = hanging ? Math.Sin(now * 1.7) * 5 : 0;
        void drawRope(double bottom, double endX)
        {
            Float2 a = local(new Double2(visit.x, visit.top + 4)), b = local(new Double2(endX, bottom));
            if (!(a.y - b.y > 0.5)) return;
            sprites.add(SpriteInstance.line(a, b, 4.2f, shade));
            sprites.add(SpriteInstance.line(a + new Float2(-0.7f, 0), b + new Float2(-0.7f, 0), 1.6f, rope));
        }
        if (visit.santaTop is not double santaTop)
        {
            drawRope(visit.ropeEnd, visit.x);
            return;
        }
        var file = ropeFile(visit.phase);
        if (textures.texture(file) is not Texture texture)
        {
            drawRope(visit.ropeEnd, visit.x);
            return;
        }
        var h = RopeVisit.santaHeight;
        var w = h * texture.width / texture.height;
        var climbing = visit.phase == RopeVisit.Phase.climbingDown || visit.phase == RopeVisit.Phase.climbingUp;
        var jiggle = climbing ? Math.Abs(Math.Sin(now * 7)) * 3 : 0;
        var topY = santaTop + jiggle;
        var ropeAt = visit.x + sway;
        drawRope(topY - 1, ropeAt);
        var centre = local(new Double2(ropeAt + (0.5 - ropeX.GetValueOrDefault(file, 0.5)) * w, topY - h / 2));
        // The picture turns a little about the rope's top as it sways.
        sprites.add(new SpriteInstance(center: centre, size: new Float2((float)w, (float)h), mode: SpriteInstance.Mode.texture,
                                       rotation: (float)(-sway * 0.004)), texture);
    }

    void appendRink(Rect screen, double now, TextureLibrary textures, Func<Double2, Float2> local, SpriteBatch into)
    {
        var sprites = into;
        if (!(rinkAlpha > 0) || rink is not Rink current || rinkRect is not Rect rect || !rect.intersects(screen) ||
            textures.texture("ice_rink") is not Texture ice) return;
        var alpha = (float)rinkAlpha;
        var corner = local(new Double2(rect.minX, rect.minY));
        float width = (float)rect.width, height = (float)rect.height;
        // Tiles of the ice picture, square, the last one cropped.
        float x = 0;
        while (x < width)
        {
            var w = Math.Min(height, width - x);
            sprites.add(new SpriteInstance(center: new Float2(corner.x + x + w / 2, corner.y + height / 2), size: new Float2(w, height),
                                           mode: SpriteInstance.Mode.texture, color: new Float4(1, 1, 1, 0.62f * alpha), uv: new Float4(0, 0, w / height, 1)),
                        ice);
            x += w;
        }
        // A bright frozen edge along the top.
        sprites.add(SpriteInstance.line(new Float2(corner.x + 2, corner.y + height), new Float2(corner.x + width - 2, corner.y + height),
                                        2, new Float4(0.92f, 0.97f, 1, 0.75f * alpha)));
        foreach (var skater in current.skaters)
        {
            var file = skaterFiles[skater.kind % skaterFiles.Length];
            if (textures.texture(file) is not Texture texture) continue;
            var h = height * (file == "skater_penguin" ? 0.42f : 0.75f);
            var w = h * texture.width / texture.height;
            var feet = corner.y + height * 0.18f;
            var cx = corner.x + (float)skater.x;
            sprites.add(new SpriteInstance(center: new Float2(cx, feet + 1), size: new Float2(w * 0.8f, 5), mode: SpriteInstance.Mode.shadow,
                                           color: new Float4(0, 0.05f, 0.15f, 0.3f * alpha)));
            var sprite = new SpriteInstance(center: new Float2(cx, feet + h / 2), size: new Float2(w, h), mode: SpriteInstance.Mode.texture,
                                            color: new Float4(1, 1, 1, alpha), rotation: (float)Math.Sin(skater.phase) * 0.06f);
            if (skater.velocity < 0) sprite.flipX();
            sprites.add(sprite, texture);
        }
    }
}
