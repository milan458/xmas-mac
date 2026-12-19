// Twin of Sources/CozyKit/Play.swift

namespace CozyKit;

// The winter toys you play with: thrown snowballs, the fox, the gingerbread man, icicles that grow
// while you are away, skaters on a frozen music app, and the light show. Pure logic, global Cocoa
// coordinates (y up, points) unless noted; the app's PlaySystem draws them.

// MARK: Throwing

/// A thrown snowball, flying until it hits something.
public record struct Projectile
{
    public abstract record Owner
    {
        public sealed record Pointer : Owner;
        /// Thrown by the snowman whose bottom ball has this id.
        public sealed record Snowman(int id) : Owner;
        /// Thrown by a visitor (the yeti).
        public sealed record Visitor : Owner;

        public static readonly Owner pointer = new Pointer();
        public static Owner snowman(int id) => new Snowman(id);
        public static readonly Owner visitor = new Visitor();
    }

    public Double2 position;
    public Double2 velocity;
    public double radius;
    public Owner owner;
    public double age = 0;

    public Projectile(Double2 position, Double2 velocity, double radius, Owner owner)
    {
        this.position = position;
        this.velocity = velocity;
        this.radius = radius;
        this.owner = owner;
    }
}

public static class Throwing
{
    private static double length(Double2 v) => Math.Sqrt(v.x * v.x + v.y * v.y);

    public const double gravity = 1100;
    /// Pointer speed (points per second) at which a move with Control held counts as a flick.
    public const double flickSpeed = 650;
    public const double maxSpeed = 1900;
    /// A ball still flying after this long is dropped.
    public const double maxAge = 6;

    /// Launch velocity for a flick: along the pointer's motion, a little slower, capped. Nil for a
    /// move too slow to be a flick.
    public static Double2? launch(Double2 pointerVelocity)
    {
        var v = pointerVelocity;
        var speed = length(v);
        if (!(speed >= flickSpeed)) return null;
        return v / speed * Math.Min(speed * 0.85, maxSpeed);
    }

    /// The velocity that carries a ball from `a` to `b` in `time` seconds.
    public static Double2 aim(Double2 from, Double2 to, double time)
    {
        var a = from; var b = to;
        var t = Math.Max(time, 0.05);
        return new Double2((b.x - a.x) / t, (b.y - a.y) / t + 0.5 * gravity * t);
    }

    public static void step(ref Projectile p, double dt)
    {
        p.velocity.y -= gravity * dt;
        p.velocity.x *= Math.Exp(-0.15 * dt);
        p.position += p.velocity * dt;
        p.age += dt;
    }

    /// True if the ball touches the rectangle (minX, minY, width, height).
    public static bool hits(Projectile p, double minX, double minY, double width, double height)
    {
        var cx = Math.Min(Math.Max(p.position.x, minX), minX + width);
        var cy = Math.Min(Math.Max(p.position.y, minY), minY + height);
        return length(p.position - new Double2(cx, cy)) <= p.radius;
    }
}

// MARK: The fox

/// The fox that comes for a snowman's scarf. It sneaks in from the far side of the screen, sits
/// and gloats beside the snowman, grabs the scarf and runs back the way it came. A snowball that
/// hits it makes it tumble and drop the scarf; then it runs off empty-mouthed.
public record struct FoxRun
{
    public abstract record Phase
    {
        public sealed record Sneaking : Phase;
        public sealed record Gloating : Phase;
        public sealed record Fleeing(bool withScarf) : Phase;
        public sealed record Tumbling : Phase;

        public static readonly Phase sneaking = new Sneaking();
        public static readonly Phase gloating = new Gloating();
        public static Phase fleeing(bool withScarf) => new Fleeing(withScarf);
        public static readonly Phase tumbling = new Tumbling();
    }

    public abstract record Event
    {
        public sealed record GrabbedScarf : Event;
        public sealed record DroppedScarf : Event;
        public sealed record Escaped(bool withScarf) : Event;

        public static readonly Event grabbedScarf = new GrabbedScarf();
        public static readonly Event droppedScarf = new DroppedScarf();
        public static Event escaped(bool withScarf) => new Escaped(withScarf);
    }

    /// It sneaks in at least this fast, and faster on a wide screen: it reaches the snowman within
    /// `maxSneakTime` seconds (owner, 17 Dec 2026: it was too slow at 75).
    public const double sneakSpeed = 170;
    public const double maxSneakTime = 6;
    public const double fleeSpeed = 340;
    public const double gloatTime = 1.6;
    public const double tumbleTime = 1.2;
    /// How close to the snowman's centre it stops.
    public const double reach = 70;

    public double x { get; private set; }
    public Phase phase { get; private set; } = Phase.sneaking;
    public double phaseTime { get; private set; } = 0;
    /// +1 moving right, -1 left.
    public double direction { get; private set; }
    /// Where it came in, and leaves.
    public double exitX { get; }
    /// Its sneaking speed for this run, points per second.
    public double sneakPace { get; }

    /// Starts just off screen on the side of `screenMinX...screenMaxX` farther from `targetX`.
    public FoxRun(double targetX, double screenMinX, double screenMaxX)
    {
        var fromLeft = targetX - screenMinX > screenMaxX - targetX;
        exitX = fromLeft ? screenMinX - 120 : screenMaxX + 120;
        x = exitX;
        direction = fromLeft ? 1 : -1;
        var distance = Math.Abs(targetX - FoxRun.reach * direction - exitX);
        sneakPace = Math.Max(FoxRun.sneakSpeed, distance / FoxRun.maxSneakTime);
    }

    public bool carryingScarf => phase == Phase.fleeing(true);

    /// Moves the fox on; `targetX` is where the snowman stands now (nil if it has gone).
    public Event? step(double dt, double? targetX)
    {
        phaseTime += dt;
        switch (phase)
        {
            case Phase.Sneaking:
            {
                if (targetX is not double target)
                {
                    setPhase(Phase.fleeing(false));
                    return null;
                }
                var stop = target - FoxRun.reach * direction;
                var remaining = (stop - x) * direction;
                if (remaining <= 0)
                    setPhase(Phase.gloating);
                else
                    x += Math.Min(remaining, sneakPace * dt) * direction;
                break;
            }
            case Phase.Gloating:
                if (phaseTime >= FoxRun.gloatTime)
                {
                    setPhase(Phase.fleeing(targetX != null));
                    return targetX != null ? Event.grabbedScarf : null;
                }
                break;
            case Phase.Tumbling:
                if (phaseTime >= FoxRun.tumbleTime) setPhase(Phase.fleeing(false));
                break;
            case Phase.Fleeing f:
                direction = exitX > x ? 1 : -1;
                x += FoxRun.fleeSpeed * dt * direction;
                if ((exitX - x) * direction <= 0) return Event.escaped(f.withScarf);
                break;
        }
        return null;
    }

    /// A snowball hit it. Returns `.droppedScarf` if it was carrying the scarf.
    public Event? hit()
    {
        switch (phase)
        {
            case Phase.Tumbling:
                return null;
            case Phase.Fleeing f:
                setPhase(Phase.tumbling);
                return f.withScarf ? Event.droppedScarf : null;
            default:
                setPhase(Phase.tumbling);
                return null;
        }
    }

    private void setPhase(Phase next)
    {
        phase = next;
        phaseTime = 0;
        if (next is Phase.Fleeing) direction = exitX > x ? 1 : -1;
    }
}

// MARK: The gingerbread man

/// The gingerbread man running along the drift. He keeps away from the pointer; touch him three
/// times to catch him. After a while he runs off the screen.
public record struct GingerbreadRun
{
    public enum Event { touched, caught, left }

    public const int touchesToCatch = 3;
    public const double life = 80;
    public const double leapTime = 0.55;
    public const double leapHeight = 46;
    public const double baseSpeed = 150;

    public double x { get; private set; }
    public double direction { get; private set; } = 1;
    public double speed { get; private set; } = GingerbreadRun.baseSpeed;
    public int touches { get; private set; } = 0;
    public double age { get; private set; } = 0;
    /// Seconds into the current leap, or nil on the ground.
    public double? leap { get; private set; }
    private double sinceTouch = 10;
    public double minX { get; }
    public double maxX { get; }

    public GingerbreadRun(double minX, double maxX)
    {
        this.minX = minX;
        this.maxX = maxX;
        x = minX - 60;
    }

    public bool leaving => age > GingerbreadRun.life;

    /// Height above the drift during a leap.
    public double lift
    {
        get
        {
            if (leap is not double l) return 0;
            return Math.Sin(Math.PI * Math.Min(1, l / GingerbreadRun.leapTime)) * GingerbreadRun.leapHeight;
        }
    }

    /// `pointer` is the mouse position; `baseY` is the drift's top under him; `size` his picture.
    public Event? step(double dt, Double2? pointer, double baseY, Double2 size)
    {
        age += dt;
        sinceTouch += dt;
        if (leap is double l) leap = l + dt >= GingerbreadRun.leapTime ? null : l + dt;
        Event? @event = null;
        if (pointer is Double2 p && !leaving)
        {
            var dx = x - p.x;
            var near = Math.Abs(dx) < size.x / 2 + 6 && p.y >= baseY + lift - 6 && p.y <= baseY + lift + size.y + 6;
            if (near && sinceTouch > 0.6)
            {
                sinceTouch = 0;
                touches += 1;
                if (touches >= GingerbreadRun.touchesToCatch) return Event.caught;
                speed *= 1.3;
                leap = 0;
                direction = dx >= 0 ? 1 : -1;
                @event = Event.touched;
            }
            else if (Math.Abs(dx) < 150 && Math.Abs(p.y - baseY) < 220 && leap == null && (dx >= 0) != (direction > 0))
            {
                // The pointer is coming: turn and run the other way.
                direction = dx >= 0 ? 1 : -1;
                leap = 0;
            }
        }
        x += speed * direction * dt;
        var half = size.x / 2;
        if (leaving)
        {
            if (x < minX - half - 40 || x > maxX + half + 40) return Event.left;
        }
        else if (x > maxX - half)
        {
            x = maxX - half;
            direction = -1;
        }
        else if (x < minX + half && direction < 0)
        {
            // Turn back at the left edge (he comes in from there, so he is not stopped on the way in).
            direction = 1;
        }
        return @event;
    }
}

// MARK: Icicles

/// Icicles grow along the menu bar and window tops while the Mac is left alone, and melt once
/// someone is back.
public static class Icicles
{
    /// Seconds without input before they start growing.
    public const double startAfter = 60;
    /// Seconds from nothing to full length.
    public const double growTime = 720;
    /// Seconds to melt away completely once someone is back.
    public const double meltTime = 75;

    /// `x`: distance from the edge's left end, points. `kind`: which picture (0...2). `height`: height at
    /// full growth, points. `delay`: growth (0...1) at which this one starts; later ones fill the gaps.
    public record struct Spot(double x, int kind, double height, double delay, double seed);

    public static double step(double growth, double idleSeconds, double dt)
        => idleSeconds >= startAfter ? Math.Min(1, growth + dt / growTime) : Math.Max(0, growth - dt / meltTime);

    /// Icicles along an edge `width` points long, the same every time for a seed.
    public static List<Spot> layout(double width, double maxHeight, ulong seed)
    {
        var rng = new SplitMix64(unchecked(seed + 0x1C1C1E));
        var spots = new List<Spot>();
        var x = SwiftRandom.random(R.closed(14.0, 40.0), ref rng);
        while (x < width - 14)
        {
            var kind = SwiftRandom.random(R.closed(0, 2), ref rng);
            var height = maxHeight * SwiftRandom.random(R.closed(0.55, 1.0), ref rng);
            var delay = SwiftRandom.random(R.closed(0.0, 0.55), ref rng);
            var spotSeed = SwiftRandom.random(R.halfOpen(0.0, 1.0), ref rng);
            spots.Add(new Spot(x, kind, height, delay, spotSeed));
            x += SwiftRandom.random(R.closed(48.0, 110.0), ref rng);
        }
        return spots;
    }

    /// How far grown one icicle is (0...1) at an overall growth.
    public static double size(Spot spot, double growth)
    {
        if (!(growth > spot.delay)) return 0;
        return Math.Min(1, (growth - spot.delay) / Math.Max(0.05, 1 - spot.delay));
    }
}

// MARK: Ice rink

/// Skaters gliding on a frozen strip of a music app's window. The pointer pushes them along.
public sealed class Rink
{
    /// `x`: from the rink's left end, points.
    public record struct Skater(double x, double velocity, int kind, double phase);

    public const double cruise = 34;
    public const double friction = 0.35;

    private List<Skater> skaterList;
    public IReadOnlyList<Skater> skaters => skaterList;
    public double width { get; private set; }

    public Rink(double width, int kinds, ulong seed)
    {
        var rng = new SplitMix64(seed);
        this.width = width;
        skaterList = new List<Skater>();
        for (int kind = 0; kind < kinds; kind++)
        {
            double direction = SwiftRandom.randomBool(ref rng) ? 1 : -1;
            var x = width * ((double)kind + 0.5) / (double)kinds;
            var velocity = direction * SwiftRandom.random(R.closed(30.0, 70.0), ref rng);
            var phase = SwiftRandom.random(R.halfOpen(0.0, 6.0), ref rng);
            skaterList.Add(new Skater(x, velocity, kind, phase));
        }
    }

    private Rink(Rink other)
    {
        skaterList = new List<Skater>(other.skaterList);
        width = other.width;
    }

    /// Swift's value copy.
    public Rink copy() => new(this);

    /// `pointerX` is the pointer's distance from the rink's left end when it is over the rink.
    public void step(double dt, double width, double? pointerX, double pointerVelocityX, double skaterWidth)
    {
        var newWidth = width;
        if (newWidth != this.width && this.width > 0)
        {
            var scale = newWidth / this.width;
            for (int i = 0; i < skaterList.Count; i++)
            {
                var sk = skaterList[i];
                sk.x *= scale;
                skaterList[i] = sk;
            }
            this.width = newWidth;
        }
        var half = skaterWidth / 2;
        for (int i = 0; i < skaterList.Count; i++)
        {
            var s = skaterList[i];
            if (pointerX is double px && Math.Abs(px - s.x) < half + 8 && Math.Abs(pointerVelocityX) > 60)
            {
                var push = Math.Max(-600, Math.Min(600, pointerVelocityX * 0.8));
                if (Math.Abs(push) > Math.Abs(s.velocity) || push * s.velocity < 0) s.velocity = push;
            }
            // Glide: fast skaters slow down to a cruise, slow ones keep going.
            if (Math.Abs(s.velocity) > Rink.cruise)
                s.velocity *= Math.Exp(-Rink.friction * dt);
            else
                s.velocity = s.velocity >= 0 ? Rink.cruise : -Rink.cruise;
            s.x += s.velocity * dt;
            s.phase += dt * (1.4 + Math.Abs(s.velocity) / 120);
            if (s.x < half)
            {
                s.x = half;
                s.velocity = Math.Abs(s.velocity) * 0.8;
            }
            else if (s.x > this.width - half)
            {
                s.x = Math.Max(half, this.width - half);
                s.velocity = -Math.Abs(s.velocity) * 0.8;
            }
            skaterList[i] = s;
        }
    }

    public override bool Equals(object? obj)
        => obj is Rink o && width == o.width && skaterList.SequenceEqual(o.skaterList);

    public override int GetHashCode() => HashCode.Combine(width, skaterList.Count);
}

// MARK: Light show

/// The lights' show: chases, pulses, waves and sparkles on a steady beat, a few bars of each.
public static class LightShow
{
    public const double beatsPerMinute = 116;
    public const double patternBeats = 16;
    public const int patternCount = 5;

    /// Which pattern plays at `time` (0..<patternCount).
    public static int pattern(double at)
    {
        var beat = at * beatsPerMinute / 60;
        return (int)((long)Math.Floor(beat / patternBeats) % patternCount);
    }

    /// Brightness 0...1 for bulb `index` of `count` at `time`.
    public static float level(int index, int count, double time)
    {
        var beat = time * beatsPerMinute / 60;
        var inBeat = beat - Math.Floor(beat);
        var n = Math.Max(1, count);
        double value;
        switch (pattern(time))
        {
            case 0:
            {
                // Chase: every fourth bulb, stepping along each beat.
                var step = (long)Math.Floor(beat);
                value = (index + step) % 4 == 0 ? 1 : 0.08;
                break;
            }
            case 1:
                // Pulse: everything flashes on the beat and fades.
                value = 0.1 + 0.9 * Math.Exp(-inBeat * 4);
                break;
            case 2:
                // Wave rolling along the string.
                value = 0.5 + 0.5 * Math.Sin((double)index * 0.55 - time * 5);
                break;
            case 3:
                // Alternate: odd and even swap each beat.
                value = (index + (long)Math.Floor(beat)) % 2 == 0 ? 1 : 0.1;
                break;
            default:
            {
                // Fill: the string lights up from one end over two bars, then goes out.
                var fill = (beat / 8) % 1;
                value = (double)index / (double)n <= fill ? 1 : 0.06;
                break;
            }
        }
        return (float)Math.Min(1, Math.Max(0.05, value));
    }
}

// MARK: Snowman dress-up

/// A snowman that has just been finished pops into being: its face, arms, hat and scarf grow in
/// with a little overshoot.
public static class SnowmanAppear
{
    public const double duration = 0.45;

    /// 0 when the third ball has just gone on, 1 once it has fully appeared (a little more on the way).
    public static float scale(double age)
    {
        var t = Math.Min(Math.Max(age / duration, 0), 1);
        double c1 = 1.70158, c3 = c1 + 1;
        var u = t - 1;
        return (float)(1 + c3 * u * u * u + c1 * u * u);
    }
}

/// Where on the main screen a new snowman goes, as a fraction of its width: as far as it can be from the
/// snowmen (and balls) already there, so a second or third one never lands on the first.
public static class SnowmanSpot
{
    /// The spot used when the ground is clear.
    public const double preferred = 0.36;
    /// Never closer to a screen edge than this.
    public const double edge = 0.12;

    /// `taken` are the fractions across the screen already occupied. Among spots from `edge` to
    /// `1 - edge`, picks the one with the widest gap to its nearest neighbour, leaning a little toward
    /// `preferred`; then nudges it by up to 1% so repeat builds don't look stamped.
    public static double fraction<G>(IReadOnlyList<double> avoiding, ref G rng) where G : struct, IRandomNumberGenerator
    {
        if (avoiding.Count == 0) return preferred;
        var best = preferred;
        var bestScore = double.NegativeInfinity;
        var candidate = edge;
        while (candidate <= 1 - edge + 1e-9)
        {
            var gap = avoiding.Select(t => Math.Abs(t - candidate)).DefaultIfEmpty(1).Min();
            var score = gap - 0.05 * Math.Abs(candidate - preferred);
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
            }
            candidate += 0.02;
        }
        return Math.Min(1 - edge, Math.Max(edge, best + SwiftRandom.random(R.closed(-0.01, 0.01), ref rng)));
    }
}

public enum SnowmanScarf
{
    red, green, blue, gold, purple, none,
}

public static class SnowmanScarfExtensions
{
    private static readonly SnowmanScarf[] cases =
    [
        SnowmanScarf.red, SnowmanScarf.green, SnowmanScarf.blue, SnowmanScarf.gold, SnowmanScarf.purple, SnowmanScarf.none,
    ];

    /// The scarf with this raw value, or null.
    public static SnowmanScarf? from(string raw)
    {
        foreach (var s in cases) if (s.rawValue == raw) return s;
        return null;
    }

    extension(SnowmanScarf)
    {
        public static IReadOnlyList<SnowmanScarf> allCases => cases;
    }

    extension(SnowmanScarf s)
    {
        public string rawValue => s switch
        {
            SnowmanScarf.red => "red",
            SnowmanScarf.green => "green",
            SnowmanScarf.blue => "blue",
            SnowmanScarf.gold => "gold",
            SnowmanScarf.purple => "purple",
            _ => "none",
        };

        // Swift's `rawValue.capitalized`: the raw values are single lower-case words.
        public string title => s == SnowmanScarf.none ? "None" : char.ToUpperInvariant(s.rawValue[0]) + s.rawValue[1..];

        /// Picture file, or nil for no scarf.
        public string? file => s switch
        {
            SnowmanScarf.red => "scarf",
            SnowmanScarf.none => null,
            _ => $"scarf_{s.rawValue}",
        };
    }
}

public enum SnowmanHolding
{
    nothing, broom, cocoa, robin,
}

public static class SnowmanHoldingExtensions
{
    private static readonly SnowmanHolding[] cases =
    [
        SnowmanHolding.nothing, SnowmanHolding.broom, SnowmanHolding.cocoa, SnowmanHolding.robin,
    ];

    /// The holding with this raw value, or null.
    public static SnowmanHolding? from(string raw)
    {
        foreach (var h in cases) if (h.rawValue == raw) return h;
        return null;
    }

    extension(SnowmanHolding)
    {
        public static IReadOnlyList<SnowmanHolding> allCases => cases;
    }

    extension(SnowmanHolding h)
    {
        public string rawValue => h switch
        {
            SnowmanHolding.nothing => "nothing",
            SnowmanHolding.broom => "broom",
            SnowmanHolding.cocoa => "cocoa",
            _ => "robin",
        };

        public string title => h switch
        {
            SnowmanHolding.nothing => "Nothing",
            SnowmanHolding.broom => "A broom",
            SnowmanHolding.cocoa => "Cocoa",
            _ => "A robin",
        };

        public string? file => h switch
        {
            SnowmanHolding.nothing => null,
            SnowmanHolding.broom => "broom",
            SnowmanHolding.cocoa => "advent_cocoa",
            _ => "advent_robin",
        };
    }
}

// MARK: Santa on a rope

/// Santa comes down a rope from the menu bar, waves, lowers a present and climbs back up.
/// Heights are global y (up); `top` is where the rope hangs from. `santaTop` is the top of his
/// picture (the rope in the picture runs to its top edge, and the drawn rope continues from there);
/// it comes down to `stop`.
public record struct RopeVisit
{
    public enum Phase { ropeDown, climbingDown, waving, giving, climbingUp, ropeUp, done }
    public enum Event { releasePresent }

    public const double ropeSpeed = 700;
    public const double climbDownSpeed = 120;
    public const double climbUpSpeed = 150;
    public const double waveTime = 2.4;
    public const double giveTime = 1.8;

    public double x { get; }
    public double top { get; }
    public double stop { get; }
    public Phase phase { get; private set; } = Phase.ropeDown;
    public double phaseTime { get; private set; } = 0;
    /// The rope's lower end.
    public double ropeEnd { get; private set; }
    /// The top of Santa's picture (nil before he appears and after he has gone).
    public double? santaTop { get; private set; }
    /// His picture's height, points.
    public const double santaHeight = 210;

    public RopeVisit(double x, double top, double stop)
    {
        this.x = x;
        this.top = top;
        this.stop = Math.Min(stop, top - 40);
        ropeEnd = top;
    }

    /// Where the bare rope reaches before he climbs down: the bottom of his picture at the stop.
    public double ropeTarget => stop - RopeVisit.santaHeight + 6;

    public Event? step(double dt)
    {
        phaseTime += dt;
        switch (phase)
        {
            case Phase.ropeDown:
                ropeEnd = Math.Max(ropeTarget, ropeEnd - RopeVisit.ropeSpeed * dt);
                if (ropeEnd <= ropeTarget) { next(Phase.climbingDown); santaTop = top + RopeVisit.santaHeight; }
                break;
            case Phase.climbingDown:
            {
                var h = Math.Max(stop, (santaTop ?? top) - RopeVisit.climbDownSpeed * dt);
                santaTop = h;
                if (h <= stop) next(Phase.waving);
                break;
            }
            case Phase.waving:
                if (phaseTime >= RopeVisit.waveTime) next(Phase.giving);
                break;
            case Phase.giving:
                if (phaseTime >= RopeVisit.giveTime)
                {
                    next(Phase.climbingUp);
                    return Event.releasePresent;
                }
                break;
            case Phase.climbingUp:
            {
                var h = (santaTop ?? stop) + RopeVisit.climbUpSpeed * dt;
                santaTop = h;
                if (h >= top + RopeVisit.santaHeight + 10) { santaTop = null; next(Phase.ropeUp); }
                break;
            }
            case Phase.ropeUp:
                ropeEnd = Math.Min(top, ropeEnd + RopeVisit.ropeSpeed * dt);
                if (ropeEnd >= top) next(Phase.done);
                break;
            case Phase.done:
                break;
        }
        return null;
    }

    private void next(Phase p)
    {
        phase = p;
        phaseTime = 0;
    }
}
