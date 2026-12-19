// Twin of Sources/CozyKit/Companion.swift
namespace CozyKit;

/// A place the fox can stand: a window top, the Dock or the bottom of a screen. Global points, y up.
public struct CompanionSurface : IEquatable<CompanionSurface>
{
    public int id;
    public double y;
    /// The stretches of the edge that are not covered by windows in front (x ranges).
    public List<ClosedRange<double>> spans;
    /// The edge's left end, so the fox can ride along when it moves.
    public double minX;
    public bool isWindow;
    /// How fast the window is moving (points per second).
    public Double2 velocity;

    public CompanionSurface(int id, double y, List<ClosedRange<double>> spans, double minX, bool isWindow,
                            Double2 velocity = default)
    {
        this.id = id;
        this.y = y;
        this.spans = spans;
        this.minX = minX;
        this.isWindow = isWindow;
        this.velocity = velocity;
    }

    /// The same edge as the snow lands on.
    public CompanionSurface(LandingSurface s, bool isWindow, Double2 velocity = default)
        : this(s.id, s.y,
               s.visible.Where(r => !r.isEmpty)
                   .Select(r => R.closed(s.minX + (double)r.lowerBound * s.cellWidth, s.minX + (double)r.upperBound * s.cellWidth))
                   .ToList(),
               s.minX, isWindow, velocity)
    { }

    public readonly ClosedRange<double>? span(double containing)
    {
        foreach (var r in spans) if (r.contains(containing)) return r;
        return null;
    }

    public readonly bool Equals(CompanionSurface o) =>
        id == o.id && y == o.y && minX == o.minX && isWindow == o.isWindow && velocity == o.velocity
        && (ReferenceEquals(spans, o.spans) || (spans != null && o.spans != null && spans.SequenceEqual(o.spans)));
    public override readonly bool Equals(object? o) => o is CompanionSurface s && Equals(s);
    public override readonly int GetHashCode() => HashCode.Combine(id, y, minX, isWindow);
    public static bool operator ==(CompanionSurface a, CompanionSurface b) => a.Equals(b);
    public static bool operator !=(CompanionSurface a, CompanionSurface b) => !a.Equals(b);
}

/// The fox companion's mind and body on the desktop: where he is, what he is doing and what he does next.
/// He lives on the same edges the snow settles on, rides a window that moves slowly, jumps down when it
/// closes or is flung, keeps off the front window, naps while you work and wanders when you step away.
/// You can pick him up and throw him, and stroke him with the pointer. Each season gives him things to
/// do with what is on the desktop: he dives into the snow or the fallen leaves, chases butterflies and
/// falling petals, carries a leaf up to a window top, snaps at snowflakes and naps by the campfire.
/// Positions are global points, y up; `position` is the ground under his middle.
/// (A Swift struct; a class here, as a system with state. Nothing copies one.)
public sealed class Companion
{
    /// Something he does in one place for a moment.
    public enum Gesture
    {
        /// Nose to the ground.
        sniff,
        /// Chest down, rump up: a long stretch.
        stretch,
        yawn,
        /// Shakes himself off (snow, leaves or rain).
        shake,
        wag,
        lookAround,
        /// Snaps at falling snowflakes.
        snap,
        /// Still, head cocked to the ground, listening for something under the snow or the leaves.
        listen,
        /// Turns round and round before lying down.
        circle,
        /// Being stroked: eyes closed, leaning in, wagging.
        petted,
        /// Picks up a leaf or a petal.
        pickUp,
        /// Lets go of what he carries.
        putDown,
    }

    public enum Pace { amble, walk, trot }

    /// What he dives into.
    public enum Cover { snow, leaves }

    public abstract record LeapKind
    {
        public sealed record Hop : LeapKind;
        public sealed record Pounce : LeapKind;
        /// Nose first into the snow or the leaves.
        public sealed record Dive(Companion.Cover cover) : LeapKind;

        public static readonly LeapKind hop = new Hop();
        public static readonly LeapKind pounce = new Pounce();
        public static LeapKind dive(Companion.Cover cover) => new Dive(cover);
    }

    public abstract record Activity
    {
        public sealed record Stand(double until) : Activity;
        public sealed record Sit(double until) : Activity;
        public sealed record Sleep(double since) : Activity;
        public sealed record Walk(double toX, Companion.Pace pace) : Activity;
        public sealed record Gesture(Companion.Gesture kind, double start, double until) : Activity;
        /// After a butterfly, a falling leaf or a petal (by its id).
        public sealed record Chase(int thing, double until) : Activity;
        /// Gathering himself before a leap.
        public sealed record Crouch(double until, Companion.Leap l) : Activity;
        public sealed record Leap(Companion.Leap l) : Activity;
        public sealed record Fall(Double2 velocity) : Activity;
        public sealed record Land(double until) : Activity;
        /// Head first in the snow or the leaves after a dive.
        public sealed record Buried(double until, Companion.Cover cover) : Activity;
        /// Picked up by the pointer.
        public sealed record Held : Activity;
        /// Rolling over in the snow: curled up, a roll forward, a wriggle, then up and a shake.
        public sealed record Roll(double start, double from) : Activity;
        /// Nose down, pushing a snowball he started through the drift so it grows (`ball` is nil until
        /// the app has made it).
        public sealed record Push(int? ball, double toX, double start) : Activity;
        /// Playing with a snowball the way a cat plays with a ball.
        public sealed record Play(int ball, Companion.PlayMode mode, double since) : Activity;
        /// After a snowman's scarf: sneaking up on it, sitting by it looking pleased with himself, then
        /// off with the scarf in his mouth.
        public sealed record Heist(int snowman, Companion.Heist phase) : Activity;

        public static Activity stand(double until) => new Stand(until);
        public static Activity sit(double until) => new Sit(until);
        public static Activity sleep(double since) => new Sleep(since);
        public static Activity walk(double toX, Companion.Pace pace) => new Walk(toX, pace);
        public static Activity gesture(Companion.Gesture g, double start, double until) => new Gesture(g, start, until);
        public static Activity chase(int thing, double until) => new Chase(thing, until);
        public static Activity crouch(double until, Companion.Leap leap) => new Crouch(until, leap);
        public static Activity leap(Companion.Leap l) => new Leap(l);
        public static Activity fall(Double2 velocity) => new Fall(velocity);
        public static Activity land(double until) => new Land(until);
        public static Activity buried(double until, Companion.Cover cover) => new Buried(until, cover);
        public static readonly Activity held = new Held();
        public static Activity roll(double start, double from) => new Roll(start, from);
        public static Activity push(int? ball, double toX, double start) => new Push(ball, toX, start);
        public static Activity play(int ball, Companion.PlayMode mode, double since) => new Play(ball, mode, since);
        public static Activity heist(int snowman, Companion.Heist phase) => new Heist(snowman, phase);
    }

    public abstract record Heist
    {
        public sealed record Sneak : Heist;
        public sealed record Gloat(double until) : Heist;
        public sealed record Flee(double toX) : Heist;

        public static readonly Heist sneak = new Sneak();
        public static Heist gloat(double until) => new Gloat(until);
        public static Heist flee(double toX) => new Flee(toX);
    }

    /// The parts of a game with a ball: crouched, watching it and wiggling; batting it with a paw;
    /// running after it; a paw holding it still.
    public abstract record PlayMode
    {
        public sealed record Stalk(double until) : PlayMode;
        public sealed record Swipe(double start, bool hit) : PlayMode;
        public sealed record Chase : PlayMode;
        public sealed record Trap(double until) : PlayMode;
        /// Over on his back with it hugged to his chest, bunny-kicking it, until `until`; then a kick that
        /// sends it flying (or he lets it roll off) and he gets up after it.
        public sealed record OnBack(double start, double until) : PlayMode;

        public static PlayMode stalk(double until) => new Stalk(until);
        public static PlayMode swipe(double start, bool hit) => new Swipe(start, hit);
        public static readonly PlayMode chase = new Chase();
        public static PlayMode trap(double until) => new Trap(until);
        public static PlayMode onBack(double start, double until) => new OnBack(start, until);
    }

    public record struct Leap
    {
        public Double2 from;
        public int surface;
        /// Where he lands, from the target edge's left end (so a moving window carries the spot).
        public double offset;
        public double start;
        public double duration;
        public double height;
        public LeapKind kind;

        public Leap(Double2 from, int surface, double offset, double start, double duration, double height, LeapKind? kind = null)
        {
            this.from = from;
            this.surface = surface;
            this.offset = offset;
            this.start = start;
            this.duration = duration;
            this.height = height;
            this.kind = kind ?? LeapKind.hop;
        }
    }

    /// Something on the desktop he can chase or watch.
    public record struct Thing
    {
        public enum Kind { butterfly, leaf, petal, firefly }
        public int id;
        public Kind kind;
        public Double2 position;
        public Thing(int id, Kind kind, Double2 position)
        {
            this.id = id;
            this.kind = kind;
            this.position = position;
        }
    }

    /// A snowman on the ground: the ground under its middle, the size of its bottom ball, and whether
    /// it is wearing its scarf.
    public record struct Snowman
    {
        public int id;
        public Double2 ground;
        public double radius;
        public bool hasScarf;
        /// The edge it stands on, if known (it may stand on deep snow, above the edge itself).
        public int? surface;
        public Snowman(int id, Double2 ground, double radius, bool hasScarf = true, int? surface = null)
        {
            this.id = id;
            this.ground = ground;
            this.radius = radius;
            this.hasScarf = hasScarf;
            this.surface = surface;
        }

        /// Whether it stands on this edge.
        internal readonly bool stands(CompanionSurface on)
        {
            if (surface is int surf) return surf == on.id && on.span(containing: ground.x) != null;
            return Math.Abs(on.y - ground.y) < 8 && on.span(containing: ground.x) != null;
        }
    }

    /// A snowball on the desktop: its middle, size and speed, and the edge it rests on (nil in the air).
    public record struct Ball
    {
        public int id;
        public Double2 position;
        public double radius;
        public Double2 velocity;
        public int? surface;
        public Ball(int id, Double2 position, double radius, int? surface, Double2 velocity = default)
        {
            this.id = id;
            this.position = position;
            this.radius = radius;
            this.velocity = velocity;
            this.surface = surface;
        }
    }

    /// The season and the weather, and what lies about.
    public sealed class World
    {
        public Season? season;
        public bool snowing = false;
        public bool raining = false;
        /// Counts lightning strikes; each new one startles him.
        public int thunder = 0;
        /// Where the campfire stands (global, the ground under it).
        public Double2? campfire;
        public List<Thing> things = new();
        /// How deep the snow is (points) and how many fallen leaves lie within a fox's length, at a point
        /// on an edge.
        public Func<int, double, (double snow, int leaves)>? cover;
        /// Local hour, 0...23.
        public int hour = 12;
        /// Snowballs he can play with (not ones being carried or part of a snowman).
        public List<Ball> balls = new();
        /// Snowmen on the ground.
        public List<Snowman> snowmen = new();

        public World(Season? season = null, bool snowing = false, bool raining = false, int thunder = 0,
                     Double2? campfire = null, List<Thing>? things = null,
                     Func<int, double, (double snow, int leaves)>? cover = null, int hour = 12,
                     List<Ball>? balls = null, List<Snowman>? snowmen = null)
        {
            this.season = season;
            this.snowing = snowing;
            this.raining = raining;
            this.thunder = thunder;
            this.campfire = campfire;
            this.things = things ?? new();
            this.cover = cover;
            this.hour = hour;
            this.balls = balls ?? new();
            this.snowmen = snowmen ?? new();
        }
    }

    public sealed class Input
    {
        public List<CompanionSurface> surfaces;
        public int? frontWindow;
        public Double2? pointer;
        public Double2 pointerVelocity;
        /// Seconds since the last key press or mouse move.
        public double idleSeconds;
        /// Seconds since the last key press: typing is what counts as working (moving the mouse about
        /// is being around, and he stays playful). Nil: the same as `idleSeconds`.
        public double? typingIdle;
        /// Where the pointer holds him, while it does.
        public Double2? heldAt;
        /// The pointer is stroking him.
        public bool petting;
        public World world;

        public Input(List<CompanionSurface> surfaces, int? frontWindow = null, Double2? pointer = null,
                     Double2 pointerVelocity = default, double idleSeconds = 999, double? typingIdle = null,
                     Double2? heldAt = null, bool petting = false, World? world = null)
        {
            this.surfaces = surfaces;
            this.frontWindow = frontWindow;
            this.pointer = pointer;
            this.pointerVelocity = pointerVelocity;
            this.idleSeconds = idleSeconds;
            this.typingIdle = typingIdle;
            this.heldAt = heldAt;
            this.petting = petting;
            this.world = world ?? new World();
        }

        internal double typing => typingIdle ?? idleSeconds;
    }

    /// What the app should show around him.
    public abstract record Event
    {
        /// Snow, leaves or water thrown up (a dive, a shake).
        public sealed record Burst(Double2 at, Companion.Burst kind, double direction, double strength) : Event;
        /// He picked up (or let go of) a leaf or a petal at his mouth.
        public sealed record PickedUp(Thing.Kind kind) : Event;
        public sealed record PutDown(Thing.Kind kind, Double2 at) : Event;
        /// He starts a snowball with his nose: make one this size here (its middle).
        public sealed record MakeBall(Double2 at, double radius) : Event;
        /// A paw hits a ball: it rolls off at this speed (and hops, if y is above 0).
        public sealed record Bat(int id, Double2 velocity) : Event;
        /// On his back he holds a ball in his paws: keep its middle here this step.
        public sealed record Cradle(int id, Double2 at) : Event;
        /// His nose pushes a ball along: its near side stays at his nose, rolling at his speed.
        public sealed record Shove(int id, double toX, double speed) : Event;
        /// He rolled over here: the snow on this stretch of an edge is pressed down.
        public sealed record Flatten(int surface, double from, double to) : Event;
        /// He took this snowman's scarf, or let go of it (it goes back on the snowman).
        public sealed record TookScarf(int snowman) : Event;
        public sealed record GaveScarfBack(int snowman) : Event;

        public static Event burst(Double2 at, Companion.Burst kind, double direction, double strength) => new Burst(at, kind, direction, strength);
        public static Event pickedUp(Thing.Kind kind) => new PickedUp(kind);
        public static Event putDown(Thing.Kind kind, Double2 at) => new PutDown(kind, at);
        public static Event makeBall(Double2 at, double radius) => new MakeBall(at, radius);
        public static Event bat(int id, Double2 velocity) => new Bat(id, velocity);
        public static Event cradle(int id, Double2 at) => new Cradle(id, at);
        public static Event shove(int id, double toX, double speed) => new Shove(id, toX, speed);
        public static Event flatten(int surface, double from, double to) => new Flatten(surface, from, to);
        public static Event tookScarf(int snowman) => new TookScarf(snowman);
        public static Event gaveScarfBack(int snowman) => new GaveScarfBack(snowman);
    }

    public enum Burst { snow, leaves, water }

    /// How he looks this moment, for the puppet.
    public record struct Expression
    {
        public double bow = 0.0;
        public double shake = 0.0;
        public double wag = 0.0;
        public bool mouthOpen = false;
        public bool eyesClosed = false;
        /// Above 1: trotting.
        public double stride = 1.0;
        /// How far he is sunk into the snow or the leaves (points).
        public double sink = 0.0;
        /// 0...1, the near front paw batting.
        public double swipe = 0.0;
        /// 0...1, on his back kicking a hugged snowball with his hind legs.
        public double kick = 0.0;

        public Expression() { }
    }

    /// Standing height, ears to paws (points).
    public double size;
    /// 0.5 sleepy ... 1 normal ... 1.6 playful: how often he does something.
    public double liveliness = 1;

    public Double2 position { get; private set; } = Double2.zero;
    public Double2 velocity { get; private set; } = Double2.zero;
    public Double2 acceleration { get; private set; } = Double2.zero;
    public int? surfaceID { get; private set; }
    public double facing { get; private set; } = 1;
    public Activity activity { get; private set; } = Activity.fall(Double2.zero);
    /// Ground speed while walking (points per second).
    public double speed { get; private set; } = 0;
    public bool placed { get; private set; } = false;
    /// What he carries in his mouth.
    public Thing.Kind? carrying { get; private set; }
    /// Held up: how far he swings about the scruff (radians, clockwise in fox space: nose down).
    public double swing { get; private set; } = 0.0;
    /// Things to show this step (cleared at the start of each step).
    public List<Event> events { get; private set; } = new();

    private double pointerLook = 0.0;
    /// When he last played with a ball on his back.
    private double lastOnBack = -100.0;
    private double offset = 0.0;
    /// The edge he was thrown or dropped from: it does not catch him again on the way down.
    private int? leftSurface;
    private double time = 0.0;
    private double busyFor = 0.0;
    /// A nap he chose himself (not while you type) ends then.
    private double? napEnds;
    private double? napLength;
    /// When the game with a ball ends, and how big the snowball he pushes should get.
    private double playUntil = 0.0;
    private double pushUntilRadius = 24.0;
    private double behindFor = 0.0;
    private double frontFor = 0.0;
    private Pace pace = Pace.walk;
    /// What he means to do next, in order, before choosing anything new.
    private List<Step> plan = new();
    private double pettedUntil = -1.0;
    private double awayLongest = 0.0;
    private int lastThunder = 0;
    private bool wasRaining = false;
    private bool thrown = false;
    /// The snowman whose scarf he has in his mouth, and when he gets bored of it.
    public int? scarf { get; private set; }
    private double scarfUntil = 0.0;
    /// Let go by the pointer and not landed yet.
    private bool fromHand = false;
    /// The window you set him down on: he stays on it even when it is in front (you put him there).
    private int? setDownOn;
    private double swingSpeed = 0.0;
    private Double2? lastHeld;
    private Double2 heldVelocity = Double2.zero;
    private int leapsInChase = 0;
    /// What he is watching (a firefly), if anything.
    private int? watching;
    private SplitMix64 rng;

    private abstract record Step
    {
        public sealed record Gesture(Companion.Gesture kind, double duration) : Step;
        public sealed record Sit(double duration) : Step;
        public sealed record Sleep : Step;
        public sealed record Walk(double toX, Companion.Pace pace) : Step;
        /// Walks towards the pointer's x on his edge.
        public sealed record Greet : Step;
        /// Leaps onto another edge (a window top, the Dock), if one is in reach.
        public sealed record LeapUp(bool preferDock) : Step;
        public sealed record Dive(Companion.Cover cover) : Step;
        public sealed record Roll : Step;
        /// Starts a snowball at his nose and pushes it.
        public sealed record Push : Step;
        public sealed record Play(int id, Companion.PlayMode mode) : Step;
        /// After this snowman's scarf; and the hop up that takes it.
        public sealed record Heist(int id) : Step;
        public sealed record Snatch(int id) : Step;

        public static Step gesture(Companion.Gesture g, double d) => new Gesture(g, d);
        public static Step sit(double d) => new Sit(d);
        public static readonly Step sleep = new Sleep();
        public static Step walk(double toX, Companion.Pace p) => new Walk(toX, p);
        public static readonly Step greet = new Greet();
        public static Step leapUp(bool preferDock) => new LeapUp(preferDock);
        public static Step dive(Companion.Cover c) => new Dive(c);
        public static readonly Step roll = new Roll();
        public static readonly Step push = new Push();
        public static Step play(int id, Companion.PlayMode mode) => new Play(id, mode);
        public static Step heist(int id) => new Heist(id);
        public static Step snatch(int id) => new Snatch(id);
    }

    /// Seconds of steady typing or mousing before he settles down for a nap.
    public static readonly double napAfterBusy = 120.0;
    /// Seconds away from the Mac before he wakes.
    public static readonly double wakeAfterIdle = 20.0;
    /// The longest nap (seconds).
    public static readonly double longestNap = 600.0;
    /// Away this long, he greets you when you come back.
    public static readonly double greetAfterAway = 120.0;
    /// A window flung faster than this throws him off (points per second).
    public static readonly double throwSpeed = 1100.0;
    public static readonly double gravity = 2000.0;
    /// The point he is held by, from the ground under his middle, facing right (fox pixels of the
    /// drawing turned into a fraction of his height).
    internal static readonly Double2 scruff = new Double2(80, 150) / 286;
    /// How he hangs when held: nose up.
    internal static readonly double hangRest = -0.95;

    /// The snowballs' rolling resistance (SnowballSystem.friction), per second: a ball batted at v rolls
    /// about v / friction points.
    internal static readonly double SnowballSystemFriction = SnowballSystem.friction;

    public Companion(double size = 90, ulong? seed = null)
    {
        this.size = size;
        rng = new SplitMix64(seed ?? SwiftRandom.random(R.closed(0UL, ulong.MaxValue)));
    }

    // Swift's `Double.random(in: a...b, using: &rng)` and `Double.random(in: a..<b, using: &rng)`.
    private static double closed(ref SplitMix64 g, double lo, double hi) => SwiftRandom.random(R.closed(lo, hi), ref g);
    private static double halfOpen(ref SplitMix64 g, double lo, double hi) => SwiftRandom.random(R.halfOpen(lo, hi), ref g);

    // Swift's `min(by:)` / `max(by:)` on a key: the first of equals wins, nil when empty.
    private static T? minBy<T>(IEnumerable<T> items, Func<T, double> key) where T : struct
    {
        T? best = null;
        double bestKey = 0;
        foreach (var e in items)
        {
            var k = key(e);
            if (best == null || k < bestKey) { best = e; bestKey = k; }
        }
        return best;
    }

    private static T? maxBy<T>(IEnumerable<T> items, Func<T, double> key) where T : struct
    {
        T? best = null;
        double bestKey = 0;
        foreach (var e in items)
        {
            var k = key(e);
            if (best == null || bestKey < k) { best = e; bestKey = k; }
        }
        return best;
    }

    private static CompanionSurface? first(List<CompanionSurface> surfaces, Func<CompanionSurface, bool> where)
    {
        foreach (var s in surfaces) if (where(s)) return s;
        return null;
    }

    // MARK: Outputs for the puppet

    public FoxWholePose? wantsWhole => activity switch
    {
        Activity.Sit or Activity.Heist { phase: Heist.Gloat } => FoxWholePose.sit,
        Activity.Sleep => FoxWholePose.sleep,
        _ => null,
    };

    /// The roll in the snow, in seconds from its start: down low, flops onto his side, over onto his
    /// back, plays there with his legs paddling, back onto his side, up, and a shake. (Swift's `rollOver`
    /// range is `rollOverSpan` here: C# can't share the name with the `rollOver()` method.)
    internal static readonly ClosedRange<double> rollDown = R.closed(0.0, 0.45), rollOverSpan = R.closed(0.45, 1.6),
        rollBack = R.closed(3.4, 4.1), rollUp = R.closed(4.1, 4.4);

    /// How far over he is through the roll, by time: (seconds, belly). Straight lines between; the rig
    /// changes drawing inside a squash at each of `FoxRig.rollSwaps`, so the pace through those is quick.
    internal static readonly (double, double)[] rollKeys =
    [
        (0, 0), (0.45, 0.5), (0.6, 0.72), (0.9, 1), (1.1, 1.05), (1.25, 1.4), (1.42, 1.65), (1.6, 2),
        (3.4, 2), (3.55, 1.6), (3.75, 1.1), (3.95, 1), (4.1, 0.65), (4.25, 0.3), (4.4, 0),
    ];

    /// 0 on his feet, 1 on his side, 2 on his back (`FoxPose.belly`).
    public double belly => activity switch
    {
        Activity.Roll r => along(rollKeys, time - r.start),
        Activity.Play { mode: PlayMode.OnBack ob } =>
            time < ob.until ? along(onBackDown, time - ob.start) : along(onBackUp, time - ob.until),
        _ => 0,
    };

    /// Over onto his back with a snowball, and up again after it, by time (as `rollKeys`): quicker than
    /// a roll in the snow, a pounce that ends belly up.
    internal static readonly (double, double)[] onBackDown = [(0, 0), (0.12, 0.5), (0.25, 0.85), (0.38, 1.3), (0.5, 1.75), (0.62, 2), (1e9, 2)];
    internal static readonly (double, double)[] onBackUp = [(0, 2), (0.1, 1.7), (0.25, 1.2), (0.38, 0.7), (0.55, 0)];
    /// When, on his way over, he takes hold of the ball, and when he is over.
    internal static readonly double onBackScoop = 0.3, onBackOver = 0.62;

    /// The value at `u` along straight lines between `keys` (seconds, value); 0 outside them.
    internal static double along((double, double)[] keys, double u)
    {
        if (!(u > 0)) return 0;
        var next = Array.FindIndex(keys, k => k.Item1 > u);
        if (next < 0) return 0;
        var (t0, b0) = keys[next - 1];
        var (t1, b1) = keys[next];
        return b0 + (b1 - b0) * (u - t0) / (t1 - t0);
    }

    /// The wriggle on his back: a rock from side to side (radians).
    private double wriggle
    {
        get
        {
            if (activity is not Activity.Roll r) return 0;
            var start = r.start;
            var u = time - start - rollOverSpan.upperBound;
            if (!(u > 0 && time - start < rollBack.lowerBound)) return 0;
            var fade = Math.Min(Math.Min(1, u / 0.3), (rollBack.lowerBound - (time - start)) / 0.3);
            return 0.16 * Math.Sin(u * 2 * Math.PI * 1.1) * fade;
        }
    }

    private double smooth(double u)
    {
        var x = Math.Min(Math.Max(u, 0), 1);
        return x * x * (3 - 2 * x);
    }

    public bool isAsleep => activity is Activity.Sleep;
    public bool isHeld => activity == Activity.held;

    /// 0...1, crouched before a jump, on landing, listening or head first in the snow.
    public double crouch
    {
        get
        {
            switch (activity)
            {
                case Activity.Crouch c: return Math.Min(1, Math.Max(0, 1 - (c.until - time) / 0.34) * 1.4);
                case Activity.Land l: return 0.8 * Math.Max(0, (l.until - time) / 0.18);
                case Activity.Gesture { kind: Gesture.listen }: return 0.3;
                case Activity.Gesture { kind: Gesture.pickUp or Gesture.putDown } g:
                    return 0.35 * Math.Sin(Math.PI * Math.Min(1, Math.Max(0, (time - g.start) / (g.until - g.start))));
                case Activity.Buried: return 1;
                case Activity.Play { mode: PlayMode.Stalk }: return 0.55;
                case Activity.Play { mode: PlayMode.Trap }: return 0.25;
                case Activity.Play { mode: PlayMode.OnBack }: return 1;
                case Activity.Push: return 0.12;
                case Activity.Heist { phase: Heist.Sneak }: return 0.5;
                case Activity.Roll r:
                {
                    var u = time - r.start;
                    if (u < rollDown.upperBound) return smooth(u / rollDown.upperBound);
                    if (u < rollUp.lowerBound) return 1;
                    return 1 - smooth((u - rollUp.lowerBound) / 0.3);
                }
                case Activity.Gesture { kind: Gesture.circle } g:
                    // Lies down at the end of turning round.
                    return smooth((time - (g.until - 0.45)) / 0.45) * 0.9 * (time > g.start ? 1 : 0);
                default: return 0;
            }
        }
    }

    /// 0...1, legs reaching out in the air.
    public double air
    {
        get
        {
            switch (activity)
            {
                case Activity.Leap { l: var l }:
                {
                    var u = (time - l.start) / l.duration;
                    if (l.kind is LeapKind.Dive) return Math.Min(1, u * 2.5);
                    return Math.Sin(Math.PI * Math.Min(1, Math.Max(0, u * 1.25)));
                }
                case Activity.Fall: return 0.7;
                default: return 0;
            }
        }
    }

    /// The body's turn (radians, clockwise on screen when facing right: nose down). Nose up as he
    /// leaves, nose down as he comes in to land; steeply nose down into a dive.
    public double tilt
    {
        get
        {
            switch (activity)
            {
                case Activity.Leap { l: var l }:
                {
                    var u = Math.Min(Math.Max((time - l.start) / l.duration, 0), 1);
                    if (l.kind is LeapKind.Dive) return -0.35 + 1.15 * u * u;
                    var steep = Math.Min(1, Math.Abs(l.height) / size);
                    return -0.2 * steep * Math.Cos(Math.PI * u);
                }
                case Activity.Fall f: return Math.Min(0.25, Math.Max(0, -f.velocity.y / 2400 * 0.25));
                case Activity.Buried: return 0.55;
                case Activity.Gesture { kind: Gesture.sniff }: return 0.06;
                case Activity.Gesture { kind: Gesture.pickUp or Gesture.putDown }: return 0.12;
                case Activity.Roll: return wriggle;
                case Activity.Play { mode: PlayMode.OnBack ob } when time < ob.until:
                {
                    // Rocking with the kicks.
                    var u = time - ob.start - onBackOver;
                    return u > 0 ? 0.07 * Math.Sin(u * 2 * Math.PI * 1.6) * Math.Min(1, u / 0.3) : 0;
                }
                default: return 0;
            }
        }
    }

    public bool isAirborne => activity is Activity.Leap or Activity.Fall;

    /// Where the head turns (radians, clockwise on screen when facing right: looking down).
    public double look
    {
        get
        {
            switch (activity)
            {
                case Activity.Gesture g:
                {
                    var u = Math.Min(1, Math.Max(0, (time - g.start) / Math.Max(0.01, g.until - g.start)));
                    switch (g.kind)
                    {
                        case Gesture.sniff: return 0.42 + 0.05 * Math.Sin(time * 9);
                        case Gesture.stretch: return -0.3 * bump(u, 0.25, 0.75);
                        case Gesture.yawn: return -0.3 * bump(u, 0.2, 0.8);
                        case Gesture.lookAround: return 0.22 * Math.Sin(u * 2 * Math.PI * 1.5) - 0.08;
                        case Gesture.snap: return -0.45 + 0.08 * Math.Sin(time * 20);
                        case Gesture.listen: return 0.32;
                        case Gesture.petted: return -0.12;
                        case Gesture.pickUp or Gesture.putDown: return 0.5 * Math.Sin(Math.PI * u);
                        default: break;
                    }
                    break;
                }
                case Activity.Push:
                    return 0.46;
                default: break;
            }
            return pointerLook;
        }
    }

    public Expression expression
    {
        get
        {
            var e = new Expression();
            switch (activity)
            {
                case Activity.Walk w: e.stride = w.pace == Pace.trot ? 1.45 : (w.pace == Pace.amble ? 0.8 : 1); break;
                case Activity.Chase or Activity.Play or Activity.Heist { phase: Heist.Flee }: e.stride = 1.45; break;
                case Activity.Push or Activity.Heist { phase: Heist.Sneak }: e.stride = 0.8; break;
                default: break;
            }
            switch (activity)
            {
                case Activity.Gesture g:
                {
                    var u = Math.Min(1, Math.Max(0, (time - g.start) / Math.Max(0.01, g.until - g.start)));
                    switch (g.kind)
                    {
                        case Gesture.stretch:
                        {
                            var b = bump(u, 0.25, 0.75);
                            e.bow = b;
                            e.wag = 0.4 * b;
                            e.eyesClosed = b > 0.6;
                            break;
                        }
                        case Gesture.yawn:
                        {
                            var m = bump(u, 0.2, 0.8);
                            e.mouthOpen = m > 0.3;
                            e.eyesClosed = m > 0.05;
                            break;
                        }
                        case Gesture.shake: e.shake = bump(u, 0.08, 0.85); break;
                        case Gesture.wag: e.wag = 1; break;
                        case Gesture.snap: e.mouthOpen = Math.Sin(u * Math.PI * 7) > 0.55; break;
                        case Gesture.petted:
                            e.eyesClosed = true;
                            e.wag = 0.8;
                            break;
                        default: break;
                    }
                    break;
                }
                case Activity.Buried b:
                    e.sink = size * 0.42 * Math.Min(1, Math.Max(0, (b.until - time) / 0.25));
                    break;
                case Activity.Play p:
                    switch (p.mode)
                    {
                        case PlayMode.Stalk:
                            // Chest down, rump up, the tail lashing.
                            e.bow = 0.45;
                            e.wag = 0.55;
                            break;
                        case PlayMode.Swipe sw:
                            e.swipe = Math.Sin(Math.PI * Math.Min(1, Math.Max(0, (time - sw.start) / 0.34)));
                            break;
                        case PlayMode.Trap:
                            e.swipe = 0.45;
                            e.wag = 0.3;
                            break;
                        case PlayMode.Chase:
                            break;
                        case PlayMode.OnBack ob:
                        {
                            // Laughing, eyes screwed up now and then, legs going, tail too.
                            var u = time - ob.start;
                            e.mouthOpen = Math.Sin(u * 4) > -0.3;
                            e.eyesClosed = Math.Sin(u * 1.7) > 0.2;
                            e.wag = 0.6;
                            e.kick = time < ob.until ? Math.Min(1, Math.Max(0, (u - 0.45) / 0.3)) : Math.Max(0, 1 - (time - ob.until) / 0.15);
                            break;
                        }
                    }
                    break;
                case Activity.Push:
                    e.wag = 0.25;
                    break;
                case Activity.Heist { phase: Heist.Sneak }:
                    e.wag = 0.15;
                    break;
                case Activity.Heist { phase: Heist.Gloat }:
                    // Pleased with himself: a grin and a slow wag.
                    e.mouthOpen = true;
                    e.wag = 0.6;
                    break;
                case Activity.Heist { phase: Heist.Flee }:
                    e.wag = 0.8;
                    break;
                case Activity.Roll r:
                {
                    // Happy on his back: mouth open, eyes screwed up, tail going.
                    var u = time - r.start;
                    if (u > rollOverSpan.lowerBound + 0.3 && u < rollBack.upperBound)
                    {
                        e.mouthOpen = Math.Sin(u * 5) > -0.4;
                        e.eyesClosed = true;
                        e.wag = 0.5;
                    }
                    break;
                }
                case Activity.Sleep:
                    if (time < pettedUntil) e.wag = 0.3;
                    break;
                default: break;
            }
            if (time < pettedUntil)
            {
                e.eyesClosed = true;
                e.wag = Math.Max(e.wag, 0.8);
            }
            if (carrying != null || scarf != null) e.mouthOpen = false;
            return e;
        }
    }

    private double bump(double u, double a, double b)
    {
        if (u < a) return Math.Sin(Math.PI / 2 * u / a);
        if (u > b) return Math.Sin(Math.PI / 2 * (1 - u) / (1 - b));
        return 1;
    }

    /// Half the fox's length along the ground, and how far his paws stay from the end of an edge.
    internal double halfLength => size * 0.58;
    internal double margin => size * 0.45;

    /// Whether a point (global) is on him: for picking him up, stroking him and clicking him.
    public bool contains(Double2 p)
    {
        if (!placed) return false;
        var half = isAsleep ? size * 0.62 : size * 0.55;
        var top = isAsleep ? size * 0.62 : size * 0.95;
        if (isHeld)
        {
            var scruffAt = position + new Double2(facing * scruff.x, scruff.y) * size;
            return Math.Abs(p.x - scruffAt.x) < size * 0.6 && p.y < scruffAt.y + size * 0.3 && p.y > scruffAt.y - size * 1.1;
        }
        return Math.Abs(p.x - position.x) < half && p.y >= position.y - 4 && p.y <= position.y + top;
    }

    // MARK: Step

    /// `puppetUp`: the puppet is on its feet (not sitting, lying or switching), so he may walk or leap.
    public void step(double dt, Input input, bool puppetUp = true)
    {
        dt = Math.Min(Math.Max(dt, 0), 0.1);
        if (!(dt > 0)) return;
        time += dt;
        events.Clear();
        var before = position;
        var lastVelocity = velocity;

        if (!placed)
        {
            place(input);
            if (!placed) return;
        }
        if (holdOrLetGo(input, dt))
        {
            velocity = (position - before) / dt;
            acceleration = (velocity - lastVelocity) / dt;
            return;
        }
        followSurface(input);
        trackBusy(input, dt);
        react(input);
        act(input, dt, puppetUp);
        if (scarf != null)
        {
            switch (activity)
            {
                case Activity.Roll or Activity.Play or Activity.Push or Activity.Buried or Activity.Chase or Activity.Sleep:
                    giveScarfBack();
                    break;
                default: break;
            }
        }
        keepOffFrontWindow(input, dt);
        watchPointer(input, dt);
        if (!isHeld) swing += (0 - swing) * Math.Min(1, dt * 6);

        velocity = (position - before) / dt;
        acceleration = (velocity - lastVelocity) / dt;
    }

    // MARK: Asked from the Pet page

    private bool canBeAsked => activity switch
    {
        Activity.Held or Activity.Leap or Activity.Fall or Activity.Crouch or Activity.Buried or Activity.Roll
            or Activity.Play { mode: PlayMode.OnBack } => false,
        _ => placed && surfaceID != null,
    };

    /// Plays with this snowball (one just thrown to him, say).
    public void playWith(int ball)
    {
        plan = [Step.play(ball, PlayMode.stalk(0))];
        if (canBeAsked) activity = Activity.stand(time);
    }

    /// Rolls over where he is.
    public void rollOver()
    {
        plan = [Step.roll];
        if (canBeAsked) activity = Activity.stand(time);
    }

    /// Goes after a snowman's scarf (`World.snowmen`). False if he can't now (asleep, held, already
    /// has one).
    public bool stealScarf(int from)
    {
        if (!(canBeAsked && scarf == null && !isAsleep)) return false;
        plan = [Step.heist(from)];
        activity = Activity.stand(time);
        return true;
    }

    /// A snowball thrown at him: true if it hit him. He lets go of a scarf, gives himself a shake and
    /// looks round for who threw it.
    public bool hit(Double2 at)
    {
        if (!(placed && !isHeld && contains(at))) return false;
        giveScarfBack();
        if (!(surfaceID != null && !isAirborne)) return true;
        plan = [Step.gesture(Gesture.shake, 0.9), Step.gesture(Gesture.lookAround, 1.6)];
        activity = Activity.land(time + 0.3);
        return true;
    }

    private void giveScarfBack()
    {
        if (scarf is not int id) return;
        scarf = null;
        events.Add(Event.gaveScarfBack(id));
    }

    /// Lies down for a nap of a minute or two.
    public void napNow()
    {
        napLength = closed(ref rng, 60, 180);
        plan = [Step.gesture(Gesture.circle, 1.9), Step.sleep];
        if (canBeAsked) activity = Activity.stand(time);
    }

    /// Wakes him if he is asleep.
    public void wake() { poke(); }

    /// Puts him back on the bottom of the main screen (lost between screens, say).
    public void findAgain()
    {
        placed = false;
        plan.Clear();
        carrying = null;
    }

    /// What he is doing, in a few words, for the Pet page.
    public string doing
    {
        get
        {
            switch (activity)
            {
                case Activity.Stand: return "Standing about";
                case Activity.Sit: return watching != null ? "Watching the fireflies" : (scarf != null ? "Sitting with a snowman's scarf" : "Sitting");
                case Activity.Sleep: return "Asleep";
                case Activity.Walk w: return w.pace == Pace.trot ? "Trotting" : (w.pace == Pace.amble ? "Sniffing about" : "Walking");
                case Activity.Gesture g:
                    return g.kind switch
                    {
                        Gesture.sniff => "Sniffing about",
                        Gesture.stretch => "Stretching",
                        Gesture.yawn => "Yawning",
                        Gesture.shake => "Shaking himself off",
                        Gesture.wag => "Wagging",
                        Gesture.lookAround => "Looking around",
                        Gesture.snap => "Snapping at snowflakes",
                        Gesture.listen => "Listening",
                        Gesture.circle => "Getting ready for a nap",
                        Gesture.petted => "Being stroked",
                        Gesture.pickUp => "Picking something up",
                        _ => "Putting it down",
                    };
                case Activity.Chase: return "Chasing something";
                case Activity.Crouch or Activity.Leap: return "Jumping";
                case Activity.Fall: return "Falling";
                case Activity.Land: return "Landing";
                case Activity.Buried b: return b.cover == Cover.snow ? "Head first in the snow" : "Head first in the leaves";
                case Activity.Held: return "Being held";
                case Activity.Roll: return "Rolling in the snow";
                case Activity.Push: return "Making a snowball";
                case Activity.Play { mode: PlayMode.OnBack }: return "Kicking a snowball on his back";
                case Activity.Play: return "Playing with a snowball";
                case Activity.Heist h:
                    return h.phase switch
                    {
                        Heist.Sneak => "Sneaking up on a snowman",
                        Heist.Gloat => "Eyeing a snowman's scarf",
                        _ => "Running off with a scarf",
                    };
                default: return "";
            }
        }
    }

    /// Clicked: a sleeping fox wakes up and sits.
    public void poke()
    {
        if (isAsleep)
        {
            activity = Activity.sit(time + 4);
            plan = [Step.gesture(Gesture.yawn, 1.3)];
        }
    }

    // MARK: Picked up

    /// Held by the pointer: he hangs from the scruff and swings. Let go, he is thrown with the
    /// pointer's speed and falls. Returns true while held (nothing else happens then).
    private bool holdOrLetGo(Input input, double dt)
    {
        if (input.heldAt is not Double2 p)
        {
            if (isHeld)
            {
                // Let go: thrown with the pointer's speed, at most a hard throw.
                var v = heldVelocity;
                var m = Math.Sqrt(v.x * v.x + v.y * v.y);
                if (m > 2600) v *= 2600 / m;
                leftSurface = null;
                thrown = m > 500;
                fromHand = true;
                activity = Activity.fall(v);
                lastHeld = null;
            }
            return false;
        }
        if (!isHeld)
        {
            surfaceID = null;
            plan.Clear();
            speed = 0;
            swingSpeed = 0;
            swing = 0;
            lastHeld = p;
            heldVelocity = Double2.zero;
            activity = Activity.held;
            // Dropping what he carried.
            giveScarfBack();
            if (carrying is Thing.Kind kind)
            {
                carrying = null;
                events.Add(Event.putDown(kind, mouth));
            }
        }
        var previous = lastHeld ?? p;
        var vel = (p - previous) / dt;
        var a = (vel - heldVelocity) / dt;
        heldVelocity = heldVelocity * 0.4 + vel * 0.6;
        lastHeld = p;
        // A pendulum from the scruff: pulled forward, his body swings back (nose up).
        var forward = a.x * facing;
        swingSpeed += (-26 * (swing - hangRest) - 3.2 * swingSpeed - forward * 0.0016 + a.y * 0.0004) * dt;
        swing += swingSpeed * dt;
        swing = Math.Min(Math.Max(swing, -1.5), 0.3);
        position = p - new Double2(facing * scruff.x, scruff.y) * size;
        return true;
    }

    /// Where his mouth is, roughly (global): a carried leaf is let go here.
    internal Double2 mouth => position + new Double2(facing * size * 0.5, size * 0.58);

    // MARK: Where he is

    /// He arrives on the widest stretch of the bottom of a screen, towards its right, sitting.
    private void place(Input input)
    {
        var floors = input.surfaces.Where(s => !s.isWindow).ToList();
        (CompanionSurface, ClosedRange<double>)? best = null;
        var widest = 3 * size;
        foreach (var s in floors)
        {
            foreach (var span in s.spans)
            {
                double w = span.upperBound - span.lowerBound;
                if (w > widest) { widest = w; best = (s, span); }
            }
        }
        if (best is not { } chosen) return;
        var (surface, sp) = chosen;
        var x = sp.upperBound - margin - size * 2;
        stand(surface, Math.Max(sp.lowerBound + margin, x));
        activity = Activity.sit(time + 6);
        facing = -1;
        placed = true;
    }

    /// Puts him on an edge, sitting for a while (tests, and a fox dropped somewhere on purpose).
    internal void put(CompanionSurface on, double x, double sitting = 1000)
    {
        stand(on, x);
        activity = Activity.sit(time + sitting);
        placed = true;
    }

    private void stand(CompanionSurface on, double x)
    {
        surfaceID = on.id;
        leftSurface = null;
        offset = x - on.minX;
        position = new Double2(x, on.y);
    }

    /// On an edge: ride along with it; when it goes, is flung, or his spot is covered, he drops.
    private void followSurface(Input input)
    {
        if (activity is Activity.Leap or Activity.Fall or Activity.Held) return;
        if (surfaceID is not int id) return;
        if (first(input.surfaces, s => s.id == id) is not CompanionSurface s)
        {
            drop(new Double2(0, 60));
            return;
        }
        var flung = Math.Sqrt(s.velocity.x * s.velocity.x + s.velocity.y * s.velocity.y);
        if (flung > throwSpeed)
        {
            drop(s.velocity * 0.5);
            return;
        }
        var x = s.minX + offset;
        if (s.span(containing: x) == null)
        {
            position = new Double2(x, s.y);
            drop(new Double2(0, 40));
            return;
        }
        position = new Double2(x, s.y);
    }

    private void drop(Double2 velocity)
    {
        leftSurface = surfaceID;
        surfaceID = null;
        activity = Activity.fall(velocity);
        speed = 0;
        plan.Clear();
    }

    // MARK: Reactions

    private void trackBusy(Input input, double dt)
    {
        if (input.typing < 5) busyFor += dt; else if (input.typing > 30) busyFor = 0;
    }

    private bool busy => busyFor > 10;

    /// Things that interrupt whatever he is doing: thunder, the rain stopping, you coming back,
    /// being stroked.
    private void react(Input input)
    {
        var world = input.world;
        bool grounded = activity switch
        {
            Activity.Leap or Activity.Fall or Activity.Held or Activity.Buried or Activity.Crouch => false,
            _ => surfaceID != null,
        };

        // Thunder: he jumps.
        if (world.thunder != lastThunder)
        {
            lastThunder = world.thunder;
            if (grounded && surfaceID is int id && first(input.surfaces, s => s.id == id) is CompanionSurface s)
            {
                plan = [Step.gesture(Gesture.lookAround, 2.2)];
                activity = Activity.crouch(time + 0.08, new Leap(from: position, surface: id, offset: position.x - s.minX,
                                                                 start: 0, duration: 0.42, height: size * 0.45));
                return;
            }
        }

        // The rain stops: he shakes himself dry.
        if (wasRaining && !world.raining && grounded && !isAsleep)
        {
            startShake(Burst.water);
        }
        wasRaining = world.raining;

        // You come back after a while away: he greets you.
        if (input.idleSeconds > greetAfterAway) awayLongest = Math.Max(awayLongest, input.idleSeconds);
        if (awayLongest > 0 && input.idleSeconds < 1.5)
        {
            awayLongest = 0;
            if (grounded)
            {
                if (isAsleep)
                {
                    activity = Activity.stand(time + 0.3);
                    plan = [Step.gesture(Gesture.yawn, 1.3), Step.gesture(Gesture.stretch, 1.6), Step.greet, Step.gesture(Gesture.wag, 1.6)];
                }
                else
                {
                    activity = Activity.gesture(Gesture.lookAround, time, time + 0.6);
                    plan = [Step.greet, Step.gesture(Gesture.stretch, 1.4), Step.gesture(Gesture.wag, 1.4)];
                }
                return;
            }
        }

        // Stroked: he stops and leans into it (asleep, he just wags a little).
        if (input.petting && grounded)
        {
            pettedUntil = time + 0.9;
            switch (activity)
            {
                case Activity.Stand or Activity.Walk or Activity.Chase
                    or Activity.Gesture { kind: Gesture.lookAround } or Activity.Gesture { kind: Gesture.sniff }:
                    speed = 0;
                    activity = Activity.gesture(Gesture.petted, time, time + 1.2);
                    break;
                case Activity.Gesture { kind: Gesture.petted } g:
                    activity = Activity.gesture(Gesture.petted, g.start, time + 1.2);
                    break;
                default: break;
            }
        }
    }

    private void startShake(Burst kind)
    {
        plan.Clear();
        speed = 0;
        activity = Activity.gesture(Gesture.shake, time, time + 0.95);
        events.Add(Event.burst(position + new Double2(0, size * 0.45), kind, 0, 0.6));
    }

    // MARK: What he is doing

    private void act(Input input, double dt, bool puppetUp)
    {
        switch (activity)
        {
            case Activity.Stand or Activity.Sit:
            {
                var until = activity is Activity.Stand st ? st.until : ((Activity.Sit)activity).until;
                speed = 0;
                if (time >= until) next(input);
                break;
            }
            case Activity.Sleep sl:
            {
                speed = 0;
                // A nap he chose ends in its own time; one while you type ends when you stop.
                var rested = napEnds is double ends ? time > ends : (input.typing > wakeAfterIdle);
                if (rested || time - sl.since > longestNap)
                {
                    busyFor = 0;
                    napEnds = null;
                    // Wakes slowly: a yawn, a stretch, sometimes a shake.
                    activity = Activity.stand(time + 0.4);
                    plan = [Step.gesture(Gesture.yawn, 1.4), Step.gesture(Gesture.stretch, 1.8)];
                    if (halfOpen(ref rng, 0, 1) < 0.5) plan.Add(Step.gesture(Gesture.shake, 0.9));
                }
                break;
            }
            case Activity.Gesture ge:
            {
                var g = ge.kind; var start = ge.start; var until = ge.until;
                speed = 0;
                if (g == Gesture.circle)
                {
                    // Round once, in two turns (each drawn as a turn in depth), then down.
                    foreach (var at in new[] { 0.25, 0.9 })
                        if (time - start >= at && time - dt - start < at) facing = -facing;
                }
                if (g == Gesture.pickUp && time >= until && carrying == null)
                {
                    carrying = input.world.season == Season.spring ? Thing.Kind.petal : Thing.Kind.leaf;
                    events.Add(Event.pickedUp(carrying!.Value));
                }
                if (g == Gesture.putDown && time >= until && carrying is Thing.Kind kind)
                {
                    carrying = null;
                    events.Add(Event.putDown(kind, mouth));
                }
                if (g == Gesture.putDown && time >= until) giveScarfBack();
                if (time >= until) next(input);
                break;
            }
            case Activity.Walk w:
            {
                var p = w.pace;
                pace = p;
                if (!puppetUp) { speed = 0; return; }
                walk(w.toX, input, dt, size * (p == Pace.trot ? 1.05 : (p == Pace.amble ? 0.3 : 0.55)) * (busy ? 0.8 : 1),
                     f => f.next(input));
                break;
            }
            case Activity.Chase c:
            {
                var id = c.thing;
                pace = Pace.trot;
                if (!puppetUp) { speed = 0; return; }
                Thing? found = null;
                foreach (var t in input.world.things) if (t.id == id) { found = t; break; }
                if (!(time < c.until) || found is not Thing thing || surfaceID is not int sid
                    || first(input.surfaces, x => x.id == sid) is not CompanionSurface s
                    || s.span(containing: position.x) is not ClosedRange<double> span)
                {
                    speed = 0;
                    activity = Activity.gesture(Gesture.lookAround, time, time + 1.6);
                    return;
                }
                double lo = span.lowerBound + margin, hi = span.upperBound - margin;
                var target = Math.Min(Math.Max(thing.position.x, lo), hi);
                double dx = thing.position.x - position.x, dy = thing.position.y - position.y;
                // Looking up at it.
                pointerLook = Math.Min(Math.Max(Math.Atan2(-dy, Math.Max(Math.Abs(dx), size * 0.3)) * 0.7, -0.5), 0.3);
                // Close under it and in reach: a leap at it. Twice at most, then he gives up.
                if (Math.Abs(dx) < size * 0.9 && dy > size * 0.15 && dy < size * 3 && leapsInChase < 2)
                {
                    leapsInChase += 1;
                    facing = dx < 0 ? -1 : 1;
                    var x = Math.Min(Math.Max(thing.position.x + facing * size * 0.3, lo), hi);
                    activity = Activity.crouch(time + 0.22, new Leap(from: position, surface: sid, offset: x - s.minX, start: 0,
                                                                     duration: 0.6, height: Math.Min(Math.Max(dy * 0.85, size * 0.5), size * 1.5),
                                                                     kind: LeapKind.pounce));
                    if (leapsInChase >= 2) plan = [Step.gesture(Gesture.lookAround, 1.6), Step.sit(closed(ref rng, 4, 8))];
                    else plan = [];
                    return;
                }
                if (Math.Abs(target - position.x) < 3)
                {
                    speed = 0;
                    facing = dx < 0 ? -1 : 1;
                }
                else
                {
                    walk(target, input, dt, size * 1.05, _ => { });
                }
                break;
            }
            case Activity.Heist h:
                heist(input, h.snowman, h.phase, dt, puppetUp);
                break;
            case Activity.Crouch cr:
            {
                speed = 0;
                if (time >= cr.until)
                {
                    var l = cr.l;
                    l.from = position;
                    l.start = time;
                    surfaceID = null;
                    activity = Activity.leap(l);
                }
                break;
            }
            case Activity.Leap { l: var l }:
            {
                var u = (time - l.start) / l.duration;
                if (first(input.surfaces, x => x.id == l.surface) is not CompanionSurface s)
                {
                    activity = Activity.fall(new Double2(facing * 150, 0));
                    return;
                }
                var to = new Double2(s.minX + l.offset, s.y);
                if (u >= 1)
                {
                    stand(s, to.x);
                    if (l.kind is LeapKind.Dive dive)
                    {
                        var cover = dive.cover;
                        activity = Activity.buried(time + 1.15, cover);
                        events.Add(Event.burst(position + new Double2(facing * size * 0.3, 0), cover == Cover.snow ? Burst.snow : Burst.leaves,
                                               facing, 1));
                    }
                    else
                    {
                        activity = Activity.land(time + 0.18);
                    }
                    return;
                }
                var e = u * 0.7 + (u * u * (3 - 2 * u)) * 0.3;
                var pos = l.from + (to - l.from) * e;
                pos.y += l.height * Math.Sin(Math.PI * u);
                position = pos;
                break;
            }
            case Activity.Fall fa:
            {
                var v = fa.velocity;
                v.y -= gravity * dt;
                v.x *= Math.Exp(-0.6 * dt);
                var next = position + v * dt;
                // Thrown sideways, he bounces off the outer edges of the screens.
                var floors = input.surfaces.Where(x => !x.isWindow).ToList();
                var los = floors.SelectMany(x => x.spans.Select(r => r.lowerBound)).ToList();
                var his = floors.SelectMany(x => x.spans.Select(r => r.upperBound)).ToList();
                if (los.Count > 0 && his.Count > 0)
                {
                    var lo = los.Min();
                    var hi = his.Max();
                    if (next.x < lo + margin) { next.x = lo + margin; v.x = Math.Abs(v.x) * 0.4; }
                    if (next.x > hi - margin) { next.x = hi - margin; v.x = -Math.Abs(v.x) * 0.4; }
                }
                // Thrown sideways he faces the way he flies; dropped, he keeps facing as he was.
                if (Math.Abs(v.x) > 120) facing = v.x < 0 ? -1 : 1;
                // The highest edge he passes through on the way down catches him.
                var catcher = maxBy(input.surfaces
                    .Where(x => x.y <= position.y + 0.5 && x.y >= next.y && x.span(containing: next.x) != null
                        && x.id != leftSurface), x => x.y);
                if (catcher is CompanionSurface s)
                {
                    stand(s, next.x);
                    setDownOn = fromHand ? s.id : null;
                    fromHand = false;
                    if (s.span(containing: next.x) is ClosedRange<double> span)
                    {
                        position = new Double2(Math.Min(Math.Max(next.x, span.lowerBound + margin), span.upperBound - margin), position.y);
                        offset = position.x - s.minX;
                    }
                    var hard = -v.y > 900;
                    activity = Activity.land(time + (hard ? 0.3 : 0.18));
                    // After a throw or a long fall he shakes himself off.
                    if (thrown || hard)
                    {
                        plan = [Step.gesture(Gesture.shake, 0.9)];
                        if (input.world.cover?.Invoke(s.id, position.x) is { } c && c.snow > 4)
                        {
                            events.Add(Event.burst(position, Burst.snow, facing, 0.6));
                        }
                    }
                    thrown = false;
                    return;
                }
                position = next;
                activity = Activity.fall(v);
                // Fell past everything (between screens, say): back onto the nearest floor.
                if (floors.Count > 0 && position.y < floors.Min(x => x.y) - size * 3)
                {
                    placed = false;
                    place(input);
                }
                break;
            }
            case Activity.Land la:
                speed = 0;
                if (time >= la.until) next(input);
                break;
            case Activity.Buried bu:
                speed = 0;
                if (time >= bu.until)
                {
                    // Out he pops, and shakes it off.
                    plan = [Step.sit(closed(ref rng, 3, 6))];
                    activity = Activity.gesture(Gesture.shake, time, time + 0.95);
                    events.Add(Event.burst(position + new Double2(0, size * 0.4), bu.cover == Cover.snow ? Burst.snow : Burst.leaves,
                                           0, 0.7));
                }
                break;
            case Activity.Held:
                break;
            case Activity.Roll ro:
                speed = 0;
                actRoll(input, ro.start, ro.from, dt);
                break;
            case Activity.Push pu:
                pace = Pace.amble;
                if (!puppetUp) { speed = 0; return; }
                actPush(input, pu.ball, pu.toX, pu.start, dt);
                break;
            case Activity.Play pl:
                pace = Pace.trot;
                actPlay(input, pl.ball, pl.mode, pl.since, dt, puppetUp);
                break;
        }
    }

    // MARK: Snow play

    /// The edge he stands on and the stretch of it he can use.
    private (CompanionSurface, ClosedRange<double>)? ground(Input input)
    {
        if (surfaceID is not int id || first(input.surfaces, x => x.id == id) is not CompanionSurface s
            || s.span(containing: position.x) is not ClosedRange<double> span) return null;
        return (s, R.closed(span.lowerBound + margin, span.upperBound - margin));
    }

    private void startRoll(ClosedRange<double> room)
    {
        // Rolls towards the side with room for a body length.
        var reach = size * 0.9;
        if (facing > 0 ? position.x + reach > room.upperBound : position.x - reach < room.lowerBound) facing = -facing;
        speed = 0;
        activity = Activity.roll(time, position.x);
    }

    private void actRoll(Input input, double start, double from, double dt)
    {
        if (ground(input) is not { } gr) return;
        var (s, room) = gr;
        double u = time - start, before = u - dt;
        var snow = input.world.cover?.Invoke(s.id, position.x).snow ?? 0;
        void burst(double strength, double direction)
        {
            if (!(snow > 2)) return;
            events.Add(Event.burst(position + new Double2(0, size * 0.15), Burst.snow, direction, strength));
        }
        // Going over carries him half a length along.
        if (rollOverSpan.contains(u) || rollBack.contains(u))
        {
            var back = u >= rollBack.lowerBound;
            var k = back ? (u - rollBack.lowerBound) / 0.7 : (u - rollOverSpan.lowerBound) / 1.15;
            var x = from + facing * size * (back ? 0.35 + 0.2 * smooth(k) : 0.35 * smooth(k));
            position = new Double2(Math.Min(Math.Max(x, room.lowerBound), room.upperBound), position.y);
            offset = position.x - s.minX;
        }
        // Snow flies as he goes over and back, and in puffs while he wriggles.
        foreach (var at in new[] { 0.6, 1.6, 3.55 })
            if (u >= at && before < at) burst(0.5, facing);
        if (u > rollOverSpan.upperBound && u < rollBack.lowerBound
            && (int)((u - 1) / 0.38) != (int)((before - 1) / 0.38))
        {
            burst(0.22, Math.Sin(u * 2 * Math.PI * 1.3) > 0 ? 1 : -1);
        }
        if (u >= rollUp.upperBound)
        {
            if (snow > 1)
            {
                events.Add(Event.flatten(s.id, Math.Min(from, position.x) - size * 0.4,
                                         Math.Max(from, position.x) + size * 0.4));
            }
            activity = Activity.stand(time + 0.1);
            plan = [Step.gesture(Gesture.shake, 0.9)];
            if (snow > 1) events.Add(Event.burst(position + new Double2(0, size * 0.45), Burst.snow, 0, 0.6));
        }
    }

    /// After a snowman's scarf: down to its edge if he is up on a window, sneaking up low, a moment
    /// sitting beside it grinning, a hop up that takes the scarf, then off with it at a trot.
    private void heist(Input input, int snowman, Heist phase, double dt, bool puppetUp)
    {
        var id = snowman;
        if (surfaceID is not int sid || first(input.surfaces, x => x.id == sid) is not CompanionSurface s) return;
        switch (phase)
        {
            case Heist.Sneak:
            {
                Snowman? found = null;
                foreach (var m in input.world.snowmen) if (m.id == id && m.hasScarf) { found = m; break; }
                if (found is not Snowman man)
                {
                    activity = Activity.gesture(Gesture.lookAround, time, time + 1.4);
                    return;
                }
                var span = s.span(containing: position.x);
                var onIt = man.stands(s) && span is ClosedRange<double> sp && sp.contains(man.ground.x);
                if (!onIt)
                {
                    // Down to the snowman's edge first, in front of the window.
                    if (first(input.surfaces, x => man.stands(x)) is not CompanionSurface floor
                        || !(floor.y < s.y) || floor.span(containing: man.ground.x) is not ClosedRange<double> landing)
                    {
                        activity = Activity.stand(time + 1);
                        return;
                    }
                    facing = man.ground.x < position.x ? -1 : 1;
                    var x = Math.Min(Math.Max(position.x + facing * size * 0.8, landing.lowerBound + margin), landing.upperBound - margin);
                    activity = Activity.crouch(time + 0.3, new Leap(from: position, surface: floor.id, offset: x - floor.minX,
                                                                    start: 0, duration: 0.55, height: 0.3 * size));
                    plan = [Step.heist(id)];
                    return;
                }
                pace = Pace.amble;
                if (!puppetUp) { speed = 0; return; }
                double side = position.x < man.ground.x ? -1 : 1;
                var stop = man.ground.x + side * (man.radius + size * 0.45);
                walk(stop, input, dt, size * 1.2, f =>
                {
                    f.facing = -side;
                    f.activity = Activity.heist(id, Heist.gloat(f.time + 1.6));
                });
                break;
            }
            case Heist.Gloat gl:
            {
                speed = 0;
                foreach (var m in input.world.snowmen)
                    if (m.id == id) { facing = m.ground.x < position.x ? -1 : 1; break; }
                if (!(time >= gl.until)) return;
                if (!input.world.snowmen.Any(m => m.id == id && m.hasScarf))
                {
                    activity = Activity.gesture(Gesture.lookAround, time, time + 1.4);
                    return;
                }
                // Up on his hind legs and a snap at the scarf.
                activity = Activity.crouch(time + 0.25, new Leap(from: position, surface: sid, offset: position.x - s.minX,
                                                                 start: 0, duration: 0.42, height: 0.5 * size, kind: LeapKind.pounce));
                plan = [Step.snatch(id)];
                break;
            }
            case Heist.Flee fl:
                pace = Pace.trot;
                if (!puppetUp) { speed = 0; return; }
                walk(fl.toX, input, dt, size * 2.4, f =>
                {
                    f.activity = Activity.gesture(Gesture.wag, f.time, f.time + 1.2);
                    f.plan = [Step.sit(closed(ref f.rng, 6, 12))];
                });
                break;
        }
    }

    /// Starts a snowball at his nose and pushes it through the drift towards the side with more room.
    private void startPush(Input input, CompanionSurface surface, ClosedRange<double> room)
    {
        var s = surface;
        var ahead = facing > 0 ? room.upperBound - position.x : position.x - room.lowerBound;
        var behind = facing > 0 ? position.x - room.lowerBound : room.upperBound - position.x;
        if (behind > ahead) facing = -facing;
        var reach = Math.Min(Math.Max(ahead, behind) - size * 0.8, size * closed(ref rng, 3, 5.5));
        if (!(reach > size))
        {
            activity = Activity.stand(time + 1);
            return;
        }
        var nose = position.x + facing * size * 0.62;
        var snow = input.world.cover?.Invoke(s.id, nose).snow ?? 0;
        events.Add(Event.makeBall(new Double2(nose + facing * 8, s.y + snow * 0.6 + 8), 8));
        pushUntilRadius = closed(ref rng, 18, 28);
        activity = Activity.push(null, position.x + facing * reach, time);
    }

    private void actPush(Input input, int? ball, double toX, double start, double dt)
    {
        var id = ball;
        var nose = position.x + facing * size * 0.62;
        if (id == null)
        {
            // The ball the app made at his nose.
            id = minBy(input.world.balls.Where(b => b.surface == surfaceID && Math.Abs(b.position.x - nose) < size * 0.5),
                       b => Math.Abs(b.position.x - nose))?.id;
            if (id is int found) activity = Activity.push(found, toX, start);
        }
        Ball? current = null;
        if (id is int want)
            foreach (var b in input.world.balls) if (b.id == want) { current = b; break; }
        if (id != null && current == null || time - start > 14 || (current?.radius ?? 0) >= pushUntilRadius)
        {
            finishPush(current);
            return;
        }
        if (id == null && time - start > 1)
        {
            // No ball came (too many on the desktop already): he gives up.
            finishPush(null);
            return;
        }
        walk(toX, input, dt, size * 0.32, f => f.finishPush(current));
        if (activity is Activity.Push && current is Ball cb)
        {
            events.Add(Event.shove(cb.id, position.x + facing * (size * 0.62 + cb.radius), facing * speed));
        }
    }

    private void finishPush(Ball? ball)
    {
        speed = 0;
        activity = Activity.gesture(Gesture.wag, time, time + 1.2);
        // A ball still small enough becomes a toy.
        if (ball is Ball b && b.radius <= 30 && halfOpen(ref rng, 0, 1) < 0.6)
        {
            plan = [Step.play(b.id, PlayMode.stalk(0))];
        }
        else
        {
            plan = [Step.sit(closed(ref rng, 3, 6))];
        }
    }

    private void startPlay(int id)
    {
        playUntil = time + closed(ref rng, 20, 40);
        activity = Activity.play(id, PlayMode.stalk(time + closed(ref rng, 0.7, 1.6)), time);
    }

    private void endPlay()
    {
        speed = 0;
        activity = Activity.gesture(Gesture.lookAround, time, time + 1.6);
        plan = [Step.sit(closed(ref rng, 4, 8))];
    }

    private static Ball? findBall(Input input, int id)
    {
        foreach (var b in input.world.balls) if (b.id == id) return b;
        return null;
    }

    /// A cat with a ball: crouched and watching (rump wiggling, tail lashing), a pounce, a quick bat
    /// with one paw that sends it rolling, a dash after it, and either another bat, a paw to stop it,
    /// or back to watching. The ball rolls on its own (the snowballs' own friction, gravity and drift).
    private void actPlay(Input input, int ball, PlayMode mode, double since, double dt, bool puppetUp)
    {
        var id = ball;
        if (mode is PlayMode.OnBack ob)
        {
            actOnBack(input, findBall(input, id), ob.start, ob.until, since, dt);
            return;
        }
        if (ground(input) is not { } gr || findBall(input, id) is not Ball theBall
            || !(time < playUntil) || !(theBall.radius <= 34))
        {
            endPlay();
            return;
        }
        var (s, room) = gr;
        var b = theBall;
        // Up in the air (a hop, or knocked off an edge): he watches where it comes down.
        if (b.surface is not int on)
        {
            speed = 0;
            pointerLook = -0.3;
            return;
        }
        if (!(on == s.id && b.position.x > room.lowerBound - size * 2 && b.position.x < room.upperBound + size * 2))
        {
            endPlay();
            return;
        }
        var dx = b.position.x - position.x;
        var ahead = dx * facing;
        var reach = b.radius + size * 0.62;
        // Eyes on the ball.
        var dy = b.position.y - (position.y + size * 0.6);
        pointerLook = Math.Min(Math.Max(Math.Atan2(-dy, Math.Max(Math.Abs(dx), size * 0.3)) * 0.8, -0.4), 0.5);

        switch (mode)
        {
            case PlayMode.Stalk st:
            {
                speed = 0;
                if (ahead < 0) facing = -facing;
                if (!(time >= st.until && puppetUp)) return;
                // Pounce: land just behind it, front paws on it.
                var x = Math.Min(Math.Max(b.position.x - facing * (b.radius + size * 0.42), room.lowerBound), room.upperBound);
                if (Math.Abs(x - position.x) < size * 0.3)
                {
                    activity = Activity.play(id, PlayMode.swipe(time, false), since);
                }
                else
                {
                    activity = Activity.crouch(time + 0.14, new Leap(from: position, surface: s.id, offset: x - s.minX, start: 0,
                                                                     duration: 0.46, height: size * 0.5, kind: LeapKind.pounce));
                    plan = [Step.play(id, PlayMode.swipe(0, false))];
                }
                break;
            }
            case PlayMode.Swipe sw:
            {
                speed = 0;
                var u = (time - sw.start) / 0.34;
                if (!sw.hit && u >= 0.45)
                {
                    if (ahead > -b.radius && Math.Abs(dx) < reach + size * 0.1)
                    {
                        // How hard: a light tap or a proper swat, never so hard it leaves his edge.
                        var open = facing > 0 ? room.upperBound + size * 0.4 - b.position.x : b.position.x - room.lowerBound + size * 0.4;
                        var strongest = Math.Max(0, open) * SnowballSystemFriction * 0.85;
                        var behind = facing > 0 ? b.position.x - room.lowerBound : room.upperBound + size * 0.4 - b.position.x;
                        if (halfOpen(ref rng, 0, 1) < 0.15 && behind > size * 2.5)
                        {
                            // A scoop: back under himself, and he whirls round after it.
                            events.Add(Event.bat(id, new Double2(-facing * closed(ref rng, 150, 250), 0)));
                        }
                        else
                        {
                            var v = Math.Min(closed(ref rng, 180, 460), strongest);
                            var hop = halfOpen(ref rng, 0, 1) < 0.25 ? closed(ref rng, 110, 210) : 0;
                            events.Add(Event.bat(id, new Double2(facing * v, hop)));
                        }
                    }
                    activity = Activity.play(id, PlayMode.swipe(sw.start, true), since);
                }
                if (u >= 1) activity = Activity.play(id, PlayMode.chase, since);
                break;
            }
            case PlayMode.Chase:
            {
                var rolling = Math.Abs(b.velocity.x);
                // Which way to send it next: on, away from him, unless that is into the end of his edge,
                // when he goes round it and sends it back.
                double send = dx >= 0 ? 1 : -1;
                var open = send > 0 ? room.upperBound + size * 0.4 - b.position.x : b.position.x - room.lowerBound + size * 0.4;
                if (open < size * 1.6) send = -send;
                var onSide = (b.position.x - position.x) * send > 0;
                if (Math.Abs(dx) < reach && rolling < 150 && puppetUp && onSide)
                {
                    speed = 0;
                    if (flopsOnto(b, dx, since, 0.3)) return;
                    facing = send;
                    var r = halfOpen(ref rng, 0, 1);
                    if (r < 0.55)
                    {
                        activity = Activity.play(id, PlayMode.swipe(time, false), since);
                    }
                    else if (r < 0.8)
                    {
                        // A paw on it: it stops.
                        events.Add(Event.bat(id, Double2.zero));
                        activity = Activity.play(id, PlayMode.trap(time + closed(ref rng, 0.8, 1.6)), since);
                    }
                    else
                    {
                        activity = Activity.play(id, PlayMode.stalk(time + closed(ref rng, 0.6, 1.4)), since);
                    }
                    return;
                }
                if (!puppetUp) { speed = 0; return; }
                // Run to just behind it (on the side to send it from), where it will be in a moment.
                var lead = b.velocity.x * 0.35;
                var x = Math.Min(Math.Max(b.position.x + lead - send * (b.radius + size * 0.5), room.lowerBound), room.upperBound);
                if (Math.Abs(x - position.x) < 3)
                {
                    speed = 0;
                    facing = send;
                }
                else
                {
                    walk(x, input, dt, size * (rolling > 90 ? 1.7 : 1.15), _ => { });
                }
                break;
            }
            case PlayMode.OnBack:
                break;   // Handled above.
            case PlayMode.Trap tr:
                speed = 0;
                if (time >= tr.until)
                {
                    // A paw on it, then over he goes and grabs it.
                    if (flopsOnto(b, dx, since, 0.4)) return;
                    activity = Activity.play(id, PlayMode.stalk(time + closed(ref rng, 0.5, 1.2)), since);
                }
                break;
        }
    }

    /// Sometimes, close to a small ball, he flops onto his back beside it and grabs it. True if he did.
    private bool flopsOnto(Ball ball, double dx, double since, double chance)
    {
        if (!(ball.radius <= 26 && time - lastOnBack > 12 && halfOpen(ref rng, 0, 1) < chance)) return false;
        facing = dx >= 0 ? 1 : -1;
        lastOnBack = time;
        activity = Activity.play(ball.id, PlayMode.onBack(time, time + closed(ref rng, 3.2, 5)), since);
        return true;
    }

    /// Where a hugged ball's middle is, on his chest, as his hind legs kick it up and down.
    internal Double2 hugPoint(double radius, double u)
    {
        var scale = size / (double)FoxRig.standingHeight;
        var chest = FoxRig.backChest;
        var bob = u > onBackOver ? radius * 0.16 * Math.Max(0, Math.Sin(u * 2 * Math.PI * 3)) : 0;
        return new Double2(position.x + facing * (double)chest.x * scale, position.y - (double)chest.y * scale + radius * 0.8 + bob);
    }

    /// Belly up with a snowball: on the way over he takes hold of it and pulls it onto his chest, then
    /// hugs it and kicks it with his hind legs; at the end a big kick sends it flying over his head (or
    /// he lets it roll off down his tummy), and he gets up and goes after it.
    private void actOnBack(Input input, Ball? ball, double start, double until, double since, double dt)
    {
        if (activity is not Activity.Play pl) return;
        var id = pl.ball;
        speed = 0;
        pointerLook = 0;
        var u = time - start;
        if (time < until)
        {
            if (ball is not Ball held)
            {
                activity = Activity.play(id, PlayMode.onBack(start, time), since);
                return;
            }
            if (!(u >= onBackScoop)) return;
            var target = hugPoint(held.radius, u);
            var d = held.position - target;
            // Taken from him (picked up with the pointer, say): he lets go and gets up.
            if (u > onBackOver + 0.3 && Math.Sqrt(d.x * d.x + d.y * d.y) > size * 0.5)
            {
                activity = Activity.play(id, PlayMode.onBack(start, time), since);
                return;
            }
            events.Add(Event.cradle(id, held.position - d * Math.Min(1, dt * 12)));
            return;
        }
        var w = time - until;
        if (w - dt < 0 && ball is Ball b)
        {
            var d = b.position - hugPoint(b.radius, u);
            if (Math.Sqrt(d.x * d.x + d.y * d.y) < size * 0.5)
            {
                if (halfOpen(ref rng, 0, 1) < 0.65)
                {
                    // The big kick: up and away over his head.
                    events.Add(Event.bat(id, new Double2(facing * closed(ref rng, 140, 300),
                                                         closed(ref rng, 320, 480))));
                }
                else
                {
                    // Lets it go: it rolls off down his tummy.
                    events.Add(Event.bat(id, new Double2(-facing * closed(ref rng, 90, 160), 60)));
                }
            }
        }
        if (!(w >= onBackUp[^1].Item1)) return;
        if (!(ball != null && time < playUntil))
        {
            endPlay();
            return;
        }
        activity = Activity.play(id, PlayMode.stalk(time + 0.3), since);
    }

    private void walk(double toward, Input input, double dt, double top, Action<Companion> arrived)
    {
        var target = toward;
        if (surfaceID is not int id || first(input.surfaces, x => x.id == id) is not CompanionSurface s) return;
        var d = target - position.x;
        if (Math.Abs(d) < 2)
        {
            speed = 0;
            arrived(this);
            return;
        }
        facing = d < 0 ? -1 : 1;
        var wanted = Math.Min(top, Math.Sqrt(2 * size * 1.6 * Math.Abs(d)));
        speed += (wanted - speed) * (1 - Math.Exp(-(wanted > speed ? 3 : 6) * dt));
        var x = position.x + facing * speed * dt;
        if (s.span(containing: position.x) is ClosedRange<double> span)
        {
            x = Math.Min(Math.Max(x, span.lowerBound + margin), span.upperBound - margin);
            if (x == position.x)
            {
                speed = 0;
                arrived(this);
                return;
            }
        }
        position = new Double2(x, position.y);
        offset = x - s.minX;
    }

    /// Chooses what to do next.
    private void next(Input input)
    {
        pace = Pace.walk;
        watching = null;
        if (surfaceID is not int id || first(input.surfaces, x => x.id == id) is not CompanionSurface s
            || s.span(containing: position.x) is not ClosedRange<double> span)
        {
            activity = Activity.stand(time + 1);
            return;
        }
        var room = R.closed(span.lowerBound + margin, span.upperBound - margin);
        if (plan.Count > 0)
        {
            var nextStep = plan[0];
            plan.RemoveAt(0);
            begin(nextStep, input, s, room);
            return;
        }
        var world = input.world;
        // He has carried it far enough: he puts it down.
        if (carrying != null)
        {
            activity = Activity.gesture(Gesture.putDown, time, time + 0.5);
            plan = [Step.sit(closed(ref rng, 4, 8))];
            return;
        }
        // With a snowman's scarf: proud of it for a minute or two, then he leaves it and it goes back.
        if (scarf is int scarfID)
        {
            if (time >= scarfUntil || !world.snowmen.Any(m => m.id == scarfID) || busyFor > napAfterBusy)
            {
                activity = Activity.gesture(Gesture.putDown, time, time + 0.5);
                plan = [Step.sit(closed(ref rng, 3, 6))];
                return;
            }
            pick([
                (0.55, f => f.activity = Activity.sit(f.time + closed(ref f.rng, 5, 10))),
                (0.25, f => f.wander(room, Pace.walk)),
                (0.2, f => f.gesture(Gesture.lookAround, 1.8)),
            ]);
            return;
        }
        // Busy for a while: a nap (not on the front window; he leaves that first).
        var lazy = (world.season == Season.summer && world.hour >= 12 && world.hour <= 16) || world.raining;
        if (busyFor > napAfterBusy * (lazy ? 0.6 : 1) && id != input.frontWindow)
        {
            napLength = null;
            beginNap(input, s);
            return;
        }
        var calm = busy ? 0.35 : 1.0;
        var slow = 1 / Math.Max(0.3, liveliness * calm);
        var moods = seasonal(input, s, room);
        if (busy)
        {
            // While you type: mostly sitting; now and then a look round, a yawn, a short walk, or one of
            // the season's things, less often than when you are not typing.
            List<(double, Action<Companion>)> whileBusy = [
                (0.6, f => f.activity = Activity.sit(f.time + closed(ref f.rng, 25, 50) * slow / 2)),
                (0.1, f => f.gesture(Gesture.lookAround, 2.2)),
                (0.08, f => f.gesture(Gesture.yawn, 1.4)),
                (room.upperBound - room.lowerBound > size ? 0.12 : 0, f =>
                {
                    var x = Math.Min(Math.Max(f.position.x + closed(ref f.rng, -1.5, 1.5) * f.size, room.lowerBound), room.upperBound);
                    f.activity = Activity.walk(x, Pace.walk);
                }),
            ];
            pick([.. whileBusy, .. moods.Select(m => (m.Item1 * 0.5, m.Item2))]);
            return;
        }

        List<(double, Action<Companion>)> options = [
            (0.16, f => f.leapSomewhere(input, s)),
            (0.22, f => f.wander(room, Pace.walk)),
            (0.07, f => f.wander(room, Pace.trot)),
            (0.1, f => f.wander(room, Pace.amble)),
            (0.18, f => f.activity = Activity.sit(f.time + closed(ref f.rng, 5, 12) * slow)),
            (0.06, f => f.activity = Activity.stand(f.time + closed(ref f.rng, 2, 4) * slow)),
            (0.06, f => f.gesture(Gesture.lookAround, 2.2)),
            (0.04, f => f.gesture(Gesture.stretch, 1.8)),
            (0.03, f => f.gesture(Gesture.yawn, 1.4)),
            (0.02, f => f.gesture(Gesture.shake, 0.9)),
        ];
        // Now and then a nap of his own, longer on a summer afternoon or in the rain.
        if (id != input.frontWindow)
        {
            options.Add((lazy ? 0.045 : 0.02, f =>
            {
                f.napLength = closed(ref f.rng, 30, 120) * (lazy ? 1.3 : 1);
                f.beginNap(input, s);
            }));
        }
        pick([.. options, .. moods]);
    }

    /// What the season, the weather and what lies about give him to do here, with how likely each is.
    private List<(double, Action<Companion>)> seasonal(Input input, CompanionSurface surface, ClosedRange<double> room)
    {
        var s = surface;
        var world = input.world;
        var id = s.id;
        var options = new List<(double, Action<Companion>)>();
        var nearby = world.things.Where(t => Math.Abs(t.position.x - position.x) < size * 6 && t.position.y > position.y).ToList();
        var chaseable = nearby.Where(t => t.kind != Thing.Kind.firefly).ToList();
        if (minBy(chaseable, t => Math.Abs(t.position.x - position.x)) is Thing thing)
        {
            options.Add((0.3, f => { f.leapsInChase = 0; f.activity = Activity.chase(thing.id, f.time + 10); }));
        }
        Thing? firefly = null;
        foreach (var t in nearby) if (t.kind == Thing.Kind.firefly) { firefly = t; break; }
        if (firefly is Thing fly)
        {
            options.Add((0.25, f => { f.watching = fly.id; f.activity = Activity.sit(f.time + closed(ref f.rng, 8, 14)); }));
        }
        if (!s.isWindow && world.cover is { } cover)
        {
            var ahead = Math.Min(Math.Max(position.x + facing * size * 1.1, room.lowerBound), room.upperBound);
            var c = cover(id, ahead);
            if (c.snow >= 8) options.Add((0.18, f => { f.plan = [Step.dive(Cover.snow)]; f.gesture(Gesture.listen, closed(ref f.rng, 1.2, 2.2)); }));
            if (c.leaves >= 3) options.Add((0.16, f => { f.plan = [Step.dive(Cover.leaves)]; f.gesture(Gesture.listen, closed(ref f.rng, 1, 1.8)); }));
            var here = cover(id, position.x);
            if (here.leaves >= 1 && carrying == null && (world.season == Season.autumn || world.season == Season.spring))
            {
                options.Add((0.08, f =>
                {
                    f.gesture(Gesture.sniff, 1.2);
                    f.plan = [Step.gesture(Gesture.pickUp, 0.5), Step.leapUp(false), Step.walk(SwiftRandom.random(room, ref f.rng), Pace.walk)];
                }));
            }
        }
        if (world.snowing) options.Add((0.07, f => f.gesture(Gesture.snap, 1.8)));
        if (world.raining) options.Add((0.05, f => f.startShake(Burst.water)));
        if (world.season == Season.spring || world.season == Season.autumn) options.Add((0.06, f => f.wander(room, Pace.amble)));
        // Snow to play in: rolling over in it, or starting a snowball and pushing it along.
        if (world.cover is { } cover2)
        {
            if (cover2(id, position.x).snow >= 3) options.Add((0.07, f => f.startRoll(room)));
            if (!s.isWindow && world.balls.Count < 8 && room.upperBound - room.lowerBound > size * 3
                && cover2(id, Math.Min(Math.Max(position.x + facing * size, room.lowerBound), room.upperBound)).snow >= 5)
            {
                options.Add((0.08, f => { f.plan = [Step.push]; f.gesture(Gesture.sniff, 0.8); }));
            }
        }
        // A snowball lying on his edge: a toy.
        if (minBy(world.balls.Where(b => b.surface == id && b.radius <= 30 && Math.Abs(b.position.x - position.x) < size * 8
                                         && b.position.x > room.lowerBound - size && b.position.x < room.upperBound + size),
                  b => Math.Abs(b.position.x - position.x)) is Ball ball)
        {
            options.Add((0.4, f => f.startPlay(ball.id)));
        }
        return options;
    }

    private void pick(List<(double, Action<Companion>)> options)
    {
        var total = options.Aggregate(0.0, (a, o) => a + o.Item1);
        var r = halfOpen(ref rng, 0, Math.Max(total, 0.0001));
        foreach (var (weight, action) in options)
        {
            if (!(weight > 0)) continue;
            if (r < weight) { action(this); return; }
            r -= weight;
        }
        activity = Activity.stand(time + 2);
    }

    private void gesture(Gesture g, double duration)
    {
        activity = Activity.gesture(g, time, time + duration);
    }

    private void wander(ClosedRange<double> room, Pace pace)
    {
        if (!(room.upperBound - room.lowerBound > size))
        {
            activity = Activity.sit(time + closed(ref rng, 4, 8));
            return;
        }
        var reach = pace == Pace.trot ? 5.0 : (pace == Pace.amble ? 1.6 : 3.0);
        var x = position.x + closed(ref rng, -reach, reach) * size;
        if (Math.Abs(x - position.x) < size * 0.8) x = position.x + (x < position.x ? -1 : 1) * size;
        x = Math.Min(Math.Max(x, room.lowerBound), room.upperBound);
        // Ambling, his nose is down: a sniff first.
        if (pace == Pace.amble) { plan.Insert(0, Step.walk(x, Pace.amble)); gesture(Gesture.sniff, 1.0); return; }
        activity = Activity.walk(x, pace);
    }

    private Leap? randomLeap(List<Leap> options)
    {
        if (options.Count == 0) return null;
        return SwiftRandom.randomElement(options, ref rng);
    }

    private void leapSomewhere(Input input, CompanionSurface from, bool preferDock = false)
    {
        var s = from;
        var options = leapTargets(input, s);
        Leap? dock = null;
        foreach (var leap in options)
        {
            if (first(input.surfaces, x => x.id == leap.surface) is CompanionSurface t && !t.isWindow && t.y > s.y) { dock = leap; break; }
        }
        var chosen = preferDock ? (dock ?? randomLeap(options)) : randomLeap(options);
        if (chosen is not Leap l)
        {
            activity = Activity.stand(time + 1.5);
            return;
        }
        facing = l.offset + (first(input.surfaces, x => x.id == l.surface)?.minX ?? 0) < position.x ? -1 : 1;
        activity = Activity.crouch(time + 0.34, l);
    }

    /// A nap: by the campfire in winter, sometimes up on the Dock, always after turning round twice.
    private void beginNap(Input input, CompanionSurface surface)
    {
        var s = surface;
        if (input.world.campfire is Double2 fire && !s.isWindow && Math.Abs(fire.y - s.y) < 4
            && s.span(containing: position.x) is ClosedRange<double> span && span.contains(fire.x))
        {
            double side = position.x < fire.x ? -1 : 1;
            var spot = Math.Min(Math.Max(fire.x + side * size * 1.25, span.lowerBound + margin), span.upperBound - margin);
            if (Math.Abs(spot - position.x) > size * 0.3)
            {
                activity = Activity.walk(spot, Pace.walk);
                plan = [Step.gesture(Gesture.circle, 1.9), Step.sleep];
                return;
            }
            facing = -side;
        }
        else if (!s.isWindow && halfOpen(ref rng, 0, 1) < 0.4 && leapTargets(input, s).Count > 0)
        {
            plan = [Step.gesture(Gesture.circle, 1.9), Step.sleep];
            leapSomewhere(input, s, preferDock: true);
            return;
        }
        gesture(Gesture.circle, 1.9);
        plan = [Step.sleep];
    }

    private void begin(Step step, Input input, CompanionSurface surface, ClosedRange<double> room)
    {
        var s = surface;
        switch (step)
        {
            case Step.Gesture g:
                gesture(g.kind, g.duration);
                break;
            case Step.Sit si:
                activity = Activity.sit(time + si.duration);
                break;
            case Step.Sleep:
                activity = Activity.sleep(time);
                napEnds = napLength is double n ? time + n : null;
                napLength = null;
                if (input.world.campfire is Double2 fire && Math.Abs(fire.x - position.x) < size * 2) facing = fire.x < position.x ? -1 : 1;
                break;
            case Step.Walk w:
                activity = Activity.walk(Math.Min(Math.Max(w.toX, room.lowerBound), room.upperBound), w.pace);
                break;
            case Step.Heist h:
                activity = Activity.heist(h.id, Heist.sneak);
                break;
            case Step.Snatch sn:
            {
                var id = sn.id;
                if (!input.world.snowmen.Any(m => m.id == id && m.hasScarf))
                {
                    activity = Activity.stand(time + 0.5);
                    return;
                }
                scarf = id;
                scarfUntil = time + closed(ref rng, 60, 120);
                events.Add(Event.tookScarf(id));
                // Off with it, back the way he came (the longer way if that end is close).
                var away = -facing;
                var ahead = away > 0 ? room.upperBound - position.x : position.x - room.lowerBound;
                var back = away > 0 ? position.x - room.lowerBound : room.upperBound - position.x;
                var dir = ahead >= Math.Min(back, size * 4) ? away : -away;
                var reach = Math.Min(dir > 0 ? room.upperBound - position.x : position.x - room.lowerBound,
                                     size * closed(ref rng, 6, 10));
                activity = Activity.heist(id, Heist.flee(position.x + dir * reach));
                break;
            }
            case Step.Greet:
            {
                var x = input.pointer is Double2 p ? Math.Min(Math.Max(p.x - facing * size * 0.2, room.lowerBound), room.upperBound) : position.x;
                activity = Math.Abs(x - position.x) > size * 0.4 ? Activity.walk(x, Pace.trot) : Activity.stand(time + 0.2);
                break;
            }
            case Step.LeapUp lu:
            {
                var ups = leapTargets(input, s).Where(leap => (first(input.surfaces, x => x.id == leap.surface)?.y ?? 0) > s.y).ToList();
                if (randomLeap(ups) is Leap leap)
                {
                    facing = leap.offset + (first(input.surfaces, x => x.id == leap.surface)?.minX ?? 0) < position.x ? -1 : 1;
                    activity = Activity.crouch(time + 0.34, leap);
                }
                else if (lu.preferDock)
                {
                    activity = Activity.stand(time + 0.5);
                }
                else
                {
                    wander(room, Pace.walk);
                }
                break;
            }
            case Step.Dive dv:
            {
                var x = Math.Min(Math.Max(position.x + facing * size * 1.1, room.lowerBound), room.upperBound);
                if (!(Math.Abs(x - position.x) > size * 0.4))
                {
                    activity = Activity.stand(time + 1);
                    return;
                }
                activity = Activity.crouch(time + 0.3, new Leap(from: position, surface: s.id, offset: x - s.minX, start: 0,
                                                                duration: 0.72, height: size * 1.25, kind: LeapKind.dive(dv.cover)));
                break;
            }
            case Step.Roll:
                startRoll(room);
                break;
            case Step.Push:
                startPush(input, s, room);
                break;
            case Step.Play pl:
            {
                if (playUntil < time) playUntil = time + closed(ref rng, 20, 40);
                switch (pl.mode)
                {
                    case PlayMode.Stalk: activity = Activity.play(pl.id, PlayMode.stalk(time + closed(ref rng, 0.6, 1.4)), time); break;
                    case PlayMode.Swipe: activity = Activity.play(pl.id, PlayMode.swipe(time, false), time); break;
                    default: activity = Activity.play(pl.id, pl.mode, time); break;
                }
                break;
            }
        }
    }

    /// Other edges within a leap: up onto a window top, or down to one below.
    internal List<Leap> leapTargets(Input input, CompanionSurface from, bool avoidFront = true)
    {
        var current = from;
        var options = new List<Leap>();
        foreach (var s in input.surfaces)
        {
            if (!(s.id != current.id && !(avoidFront && s.id == input.frontWindow))) continue;
            foreach (var span in s.spans)
            {
                if (!(span.upperBound - span.lowerBound > 2.2 * size)) continue;
                var x = Math.Min(Math.Max(position.x + facing * size, span.lowerBound + margin), span.upperBound - margin);
                double dx = Math.Abs(x - position.x), dy = s.y - position.y;
                if (!(dx <= 4 * size && dy <= 2.5 * size && dy >= -7 * size && dx + Math.Abs(dy) > 0.5 * size)) continue;
                var height = dy > 0 ? dy + 0.5 * size : 0.4 * size;
                options.Add(new Leap(from: position, surface: s.id, offset: x - s.minX, start: 0,
                                     duration: 0.45 + 0.0016 * (dx + Math.Abs(dy)) * 90 / size, height: height));
            }
        }
        return options;
    }

    internal Leap? leapTarget(Input input, CompanionSurface from, bool avoidFront = true)
    {
        var rng = this.rng;
        var options = leapTargets(input, from, avoidFront);
        if (options.Count == 0) return null;
        return SwiftRandom.randomElement(options, ref rng);
    }

    /// He never stays on the front window, so he never sits over what you are working on.
    private void keepOffFrontWindow(Input input, double dt)
    {
        if (setDownOn is int kept && surfaceID != null && surfaceID != kept) setDownOn = null;
        if (surfaceID is not int id || id != input.frontWindow || id == setDownOn) { frontFor = 0; return; }
        if (activity is Activity.Leap or Activity.Fall or Activity.Crouch or Activity.Land or Activity.Held or Activity.Buried) return;
        frontFor += dt;
        if (!(frontFor > 1.5) || first(input.surfaces, x => x.id == id) is not CompanionSurface s) return;
        frontFor = 0;
        plan.Clear();
        if (leapTarget(input, s) is Leap leap)
        {
            facing = leap.offset + (first(input.surfaces, x => x.id == leap.surface)?.minX ?? 0) < position.x ? -1 : 1;
            activity = Activity.crouch(time + 0.3, leap);
        }
        else if (maxBy(input.surfaces.Where(x => !x.isWindow && x.y < s.y && x.span(containing: position.x) != null), x => x.y)
                 is CompanionSurface floor)
        {
            // Nowhere near to leap to: hop down in front of the window to the floor below.
            activity = Activity.crouch(time + 0.3, new Leap(from: position, surface: floor.id, offset: position.x + facing * size * 0.6 - floor.minX,
                                                            start: 0, duration: 0.55, height: 0.3 * size));
        }
    }

    // MARK: The pointer

    private void watchPointer(Input input, double dt)
    {
        if (activity is Activity.Chase or Activity.Play or Activity.Push or Activity.Roll) return;
        // Watching a firefly when the pointer is not near.
        if (watching is int wid)
        {
            Thing? watched = null;
            foreach (var t in input.world.things) if (t.id == wid) { watched = t; break; }
            if (watched is Thing fly)
            {
                var dd = fly.position - (position + new Double2(0, size * 0.8));
                if (dd.x * facing < -size && speed < 2) facing = -facing;
                var want = Math.Min(Math.Max(Math.Atan2(-dd.y, Math.Max(Math.Abs(dd.x), size)) * 0.6, -0.3), 0.2);
                pointerLook += (want - pointerLook) * Math.Min(1, 3 * dt);
                if (input.pointer is Double2 pp && length(pp - position) > size * 3) return;
            }
        }
        if (input.pointer is not Double2 p || isAsleep || isAirborne || isHeld)
        {
            pointerLook += (0 - pointerLook) * Math.Min(1, 4 * dt);
            behindFor = 0;
            return;
        }
        var head = position + new Double2(facing * size * 0.45, size * 0.8);
        var d = p - head;
        var distance = Math.Sqrt(d.x * d.x + d.y * d.y);
        var wanted = 0.0;
        if (distance < 4.5 * size)
        {
            if (d.x * facing > -10)
            {
                wanted = Math.Min(Math.Max(Math.Atan2(-d.y, Math.Abs(d.x)) * 0.6, -0.28), 0.22);
                behindFor = 0;
            }
            else if (speed < 2 && !contains(p))
            {
                behindFor += dt;
                if (behindFor > 0.7) { facing = -facing; behindFor = 0; }
            }
            // A quick flick just in front of him, near his level: he pounces at it.
            var flick = Math.Sqrt(input.pointerVelocity.x * input.pointerVelocity.x + input.pointerVelocity.y * input.pointerVelocity.y);
            var ahead = (p.x - position.x) * facing;
            if (flick > 1500 && ahead > 0.9 * size && ahead < 3.6 * size && Math.Abs(p.y - position.y) < 1.3 * size
                && surfaceID is int id && first(input.surfaces, x => x.id == id) is CompanionSurface s
                && s.span(containing: position.x) is ClosedRange<double> span)
            {
                switch (activity)
                {
                    case Activity.Stand or Activity.Sit or Activity.Walk
                        or Activity.Gesture { kind: Gesture.lookAround } or Activity.Gesture { kind: Gesture.sniff }:
                    {
                        var x = Math.Min(Math.Max(p.x, span.lowerBound + margin), span.upperBound - margin);
                        if (Math.Abs(x - position.x) > 0.5 * size)
                        {
                            plan.Clear();
                            activity = Activity.crouch(time + 0.34, new Leap(from: position, surface: id, offset: x - s.minX, start: 0,
                                                                             duration: 0.58, height: 0.6 * size, kind: LeapKind.pounce));
                        }
                        break;
                    }
                    default: break;
                }
            }
        }
        else
        {
            behindFor = 0;
        }
        if (activity is Activity.Sit) wanted = Math.Min(Math.Max(wanted, -0.14), 0.12);
        pointerLook += (wanted - pointerLook) * Math.Min(1, 6 * dt);
    }

    private static double length(Double2 v) => Math.Sqrt(v.x * v.x + v.y * v.y);
}
