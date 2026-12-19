// Twin of Sources/CozyKit/Extras.swift
using System.Runtime.InteropServices;

namespace CozyKit;

/// The advent surprise: one small picture for each day from 1 to 24 December. Picture files are
/// `advent_<name>.png` (docs/assets.md, third batch).
public static class Advent
{
    public static readonly List<(string file, string title)> items = [
        ("candycane", "a candy cane"), ("robin", "a robin"), ("mittens", "a pair of mittens"),
        ("gingerbreadman", "a gingerbread man"), ("owl", "a snowy owl"), ("lantern", "a lantern"),
        ("cocoa", "a mug of cocoa"), ("penguin", "a penguin"), ("snowglobe", "a snow globe"),
        ("cookies", "star cookies"), ("fox", "a sleeping fox"), ("wreath", "a wreath"),
        ("teddy", "a teddy bear"), ("gingerbreadhouse", "a gingerbread house"), ("rabbit", "a snow rabbit"),
        ("skates", "ice skates"), ("nutcracker", "a nutcracker"), ("pudding", "a Christmas pudding"),
        ("polarbear", "a polar bear cub"), ("train", "a toy train"), ("bauble", "a bauble"),
        ("rockinghorse", "a rocking horse"), ("presents", "a pile of presents"), ("reindeer", "a reindeer"),
    ];

    /// The item for an advent day (1...24).
    public static (string file, string title)? item(int day)
    {
        if (!(day >= 1 && day <= items.Count)) return null;
        return items[day - 1];
    }
}

/// Moving the pointer quickly through falling snow parts the flakes around it. Mirrors the
/// `cursor` push in `snow_vertex`: a flake within `radius` of the pointer is moved straight away
/// from it, most at the centre, scaled by `strength` (0...1, from pointer speed).
public static class CursorPush
{
    public static Float2 offset(Float2 flake, Float4 cursor)
    {
        var d = flake - new Float2(cursor.x, cursor.y);
        var distance = MathF.Sqrt(d.x * d.x + d.y * d.y);
        float radius = cursor.z, strength = cursor.w;
        if (!(strength > 0 && radius > 0 && distance < radius && distance > 0.001f)) return Float2.zero;
        var t = 1 - distance / radius;
        return d / distance * (radius * 0.55f * t * t * strength);
    }

    /// Strength from pointer speed in points per second: nothing below a gentle move, full at a flick.
    public static float strength(double speed) => (float)Math.Min(1, Math.Max(0, (speed - 250) / 1500));
}

/// Something light that falls and flutters: an autumn leaf or a blossom petal. The app draws each
/// one with the picture `kind` of the season.
public record struct FlutterParticle
{
    public Double2 position;
    public Double2 velocity;
    public double angle;
    public double spin;
    public double phase;
    public double size;
    public int kind;
    /// Seconds since it came to rest on the floor or a ledge, or nil while falling.
    public double? restingFor;
    /// Extra velocity from a leaf blower or the pointer, dying away over a second or two.
    public Double2 gust = Double2.zero;
    /// Blown by the leaf blower: it leaves the screen instead of coming back on the other side.
    public bool blown = false;
    /// The ledge (a window top or the Dock) it rests on, by surface id; nil on the floor or in the air.
    public int? perch;
    /// Where along its ledge it rests, in points from the ledge's left end.
    public double perchX = 0;
    /// How fast its ledge can be dragged, in points per second, before it falls off.
    public double grip = 0;
    /// Resting on a ledge that a window in front now hides: kept, but not drawn.
    public bool covered = false;
    /// The ledge it was knocked off. It falls past that one instead of landing on it again.
    public int? fromLedge;
    /// Stays the same for as long as the particle lives (the fox follows one by it).
    public int id = 0;

    /// Swift's memberwise init: the first seven are required, the rest keep their defaults.
    public FlutterParticle(Double2 position, Double2 velocity, double angle, double spin, double phase, double size, int kind,
                           double? restingFor = null)
    {
        this.position = position;
        this.velocity = velocity;
        this.angle = angle;
        this.spin = spin;
        this.phase = phase;
        this.size = size;
        this.kind = kind;
        this.restingFor = restingFor;
    }
}

/// Leaves in autumn, petals in spring: a few dozen pictures falling with a side-to-side flutter,
/// resting on the floor of the screen, a window top or the Dock for a while and fading. Positions
/// are in screen points with the origin at the bottom left.
///
/// The pointer plays with them (`brush`): passing over the ones on a window top or the Dock knocks
/// them off, and a quick sweep along the floor kicks the fallen ones up.
public sealed class FlutterFall
{
    /// Something a leaf can come to rest on: a window's top edge or the Dock's, in the same
    /// coordinates as the leaves. Only its visible cells hold a leaf.
    public struct Ledge
    {
        public LandingSurface surface;
        /// The chance (0...1) that a leaf falling onto it stays there instead of falling past.
        public double catches;
        /// How fast the ledge is being dragged, in points per second.
        public Double2 velocity;

        public Ledge(LandingSurface surface, double catches, Double2 velocity = default)
        {
            this.surface = surface;
            this.catches = catches;
            this.velocity = velocity;
        }

        internal readonly double maxX => surface.minX + (double)surface.cellCount * surface.cellWidth;
    }

    /// The chance a leaf stays on a window top it falls onto; the rest fall on past it.
    public static readonly double windowCatch = 0.5;
    /// The Dock catches more: a leaf that falls past it lies over the Dock's icons.
    public static readonly double dockCatch = 0.85;
    /// Grip range: a leaf stays on a window dragged slower than its grip and falls off a faster one.
    public static readonly ClosedRange<double> grips = R.closed(450.0, 1100.0);
    /// How far (points) past a leaf's edge the pointer knocks it off a ledge.
    public static readonly double brushReach = 6.0;
    /// How far below a ledge the pointer can pass and still knock its leaves off.
    public static readonly double brushBelow = PointerBrush.below;
    /// How far past a fallen leaf's edge a quick sweep kicks it up.
    public static readonly double kickReach = 14.0;

    public List<FlutterParticle> particles { get; private set; } = new();
    public int maxCount;
    public int kinds;
    /// Size range in points (largest side).
    public ClosedRange<double> sizes;
    public double fallSpeed;
    public static readonly double restDuration = 25;
    public static readonly double fadeDuration = 3;

    private SplitMix64 rng;
    private double spawnDebt = 0.0;
    private int nextID = 1;

    public FlutterFall(int maxCount, int kinds, ClosedRange<double> sizes, double fallSpeed, ulong seed)
    {
        this.maxCount = maxCount;
        this.kinds = Math.Max(1, kinds);
        this.sizes = sizes;
        this.fallSpeed = fallSpeed;
        rng = new SplitMix64(seed);
    }

    /// Opacity: 1 while falling, fading out at the end of its rest.
    public static double alpha(FlutterParticle p)
    {
        if (p.restingFor is not { } rest) return 1;
        var left = restDuration - rest;
        return Math.Min(1, Math.Max(0, left / fadeDuration));
    }

    /// Advances by `dt` in a `width` x `height` area whose floor is y = 0. `wind` is points per
    /// second sideways. New particles start just above the top while there is room.
    ///
    /// `ledges` are the window tops and the Dock a falling leaf can land on. `floor`, when given,
    /// says where the floor holds a leaf (the ground surface with the Dock hidden from it): a leaf
    /// over any other part falls on off the bottom of the screen.
    public void step(double dt, double width, double height, double wind, double density,
                     IReadOnlyList<Ledge>? ledges = null, LandingSurface? floor = null)
    {
        ledges ??= [];
        var target = (int)(maxCount * Math.Min(1, Math.Max(0, density))).rounded();
        var falling = particles.Count(p => p.restingFor == null);
        if (falling < target)
        {
            // About one new particle per second per ten wanted, so they arrive spread out.
            spawnDebt += dt * (double)target / 10;
            while (spawnDebt >= 1)
            {
                spawnDebt -= 1;
                particles.Add(spawn(width, height));
            }
        }
        for (int i = 0; i < particles.Count; i++)
        {
            var p = particles[i];
            if (p.perch is { } id)
            {
                // Riding a ledge. It falls when the ledge goes (the window closed or minimised), shrinks
                // out from under it, or is dragged faster than the leaf can hold on.
                var found = firstLedge(ledges, id);
                if (found is { } ledge
                    && p.perchX >= 0 && ledge.surface.minX + p.perchX < ledge.maxX
                    && Math.Sqrt(ledge.velocity.x * ledge.velocity.x + ledge.velocity.y * ledge.velocity.y) < p.grip)
                {
                    p.position = new Double2(ledge.surface.minX + p.perchX, ledge.surface.y + p.size * 0.2);
                    p.covered = ledge.surface.cell(at: p.position.x) == null;
                    p.restingFor = (p.restingFor ?? 0) + dt;
                }
                else
                {
                    var shake = found?.velocity ?? Double2.zero;
                    var push = new Double2(clamp(shake.x * 0.3, 220), clamp(shake.y * 0.3, 160) + 20);
                    letGo(ref p, push: push);
                }
            }
            else if (p.restingFor is { } rest)
            {
                p.restingFor = rest + dt;
            }
            else
            {
                var previousY = p.position.y;
                p.phase += dt * (1.4 + (double)(p.kind % 3) * 0.3);
                // Flutter: the sideways swing and the fall speed trade off, like a real leaf.
                var swing = Math.Sin(p.phase);
                p.velocity.x = wind * 0.6 + swing * fallSpeed * 0.9 + p.gust.x;
                p.velocity.y = -fallSpeed * (0.65 + 0.35 * Math.Abs(Math.Cos(p.phase))) + p.gust.y;
                p.gust *= Math.Exp(-1.3 * dt);
                p.position += p.velocity * dt;
                p.angle += p.spin * dt + swing * dt * 0.8;
                var settling = p.gust.y < fallSpeed * 0.5;
                if (settling && ledgeCaught(p, previousY, ledges) is { } ledge)
                {
                    p.perch = ledge.surface.id;
                    p.perchX = p.position.x - ledge.surface.minX;
                    p.position.y = ledge.surface.y + p.size * 0.2;
                    p.grip = SwiftRandom.random(FlutterFall.grips, ref rng);
                    p.restingFor = 0;
                    p.velocity = Double2.zero;
                    p.gust = Double2.zero;
                    p.fromLedge = null;
                    p.blown = false;
                }
                else if (p.position.y <= p.size * 0.2 && settling
                         && (floor is { } f ? f.cell(at: p.position.x) != null : true))
                {
                    p.position.y = p.size * 0.2;
                    p.restingFor = 0;
                    p.velocity = Double2.zero;
                    p.gust = Double2.zero;
                    p.fromLedge = null;
                }
                if (!p.blown)
                {
                    if (p.position.x < -width * 0.2) p.position.x += width * 1.4;
                    if (p.position.x > width * 1.2) p.position.x -= width * 1.4;
                }
            }
            particles[i] = p;
        }
        particles.RemoveAll(q =>
            (q.restingFor ?? 0) > FlutterFall.restDuration
            || (q.blown && (q.position.x < -width * 0.15 || q.position.x > width * 1.15))
            || q.position.y < -q.size * 2);
    }

    private static Ledge? firstLedge(IReadOnlyList<Ledge> ledges, int id)
    {
        foreach (var l in ledges) if (l.surface.id == id) return l;
        return null;
    }

    /// The ledge a falling leaf has just come down onto and stays on, if any: the highest visible
    /// ledge whose top it crossed this step, not the one it was knocked off, with room along it, and
    /// only as often as the ledge's catch chance.
    private Ledge? ledgeCaught(FlutterParticle p, double previousY, IReadOnlyList<Ledge> ledges)
    {
        Ledge? best = null;
        foreach (var ledge in ledges)
        {
            if (ledge.surface.id == p.fromLedge) continue;
            var restY = ledge.surface.y + p.size * 0.2;
            if (!(previousY >= restY - 0.5 && p.position.y <= restY
                  && ledge.surface.cell(at: p.position.x) != null
                  && ledge.surface.y > (best?.surface.y ?? double.NegativeInfinity))) continue;
            best = ledge;
        }
        if (best is not { } chosen || !(SwiftRandom.random(R.halfOpen(0.0, 1.0), ref rng) < chosen.catches)) return null;
        // One layer of leaves along an edge, not a heap: no landing on two others already there.
        var crowd = particles.Count(q => q.perch == chosen.surface.id && Math.Abs(q.position.x - p.position.x) < p.size * 0.4);
        return crowd < 2 ? chosen : null;
    }

    /// Lets a resting leaf go: it falls from where it is with a little `push`.
    private void letGo(ref FlutterParticle p, Double2 push)
    {
        if (p.perch is { } id) p.fromLedge = id;
        p.perch = null;
        p.covered = false;
        p.restingFor = null;
        p.position.y += 1.5;
        p.gust = push;
        p.spin += (push.x >= 0 ? 1 : -1) * SwiftRandom.random(R.closed(1.5, 3.0), ref rng);
    }

    /// The pointer moved from `from` to `to` (same coordinates as the leaves) at `velocity` points
    /// per second. Leaves on a window top or the Dock that it passes over are knocked off and fall.
    /// With `fast` (a quick sweep), fallen leaves on the floor that it passes are kicked up, and
    /// falling ones near it are pushed along. Returns how many leaves it moved.
    public int brush(Double2 from, Double2 to, Double2 velocity, bool fast)
    {
        var moved = 0;
        for (int i = 0; i < particles.Count; i++)
        {
            var p = particles[i];
            var closest = FlutterFall.closest(to: p.position, onSegment: from, to);
            var offset = p.position - closest;
            var distance = Math.Sqrt(offset.x * offset.x + offset.y * offset.y);
            if (p.perch != null)
            {
                // Through the leaf, not under its ledge: moving along a title bar to click it leaves them be.
                var ledgeY = p.position.y - p.size * 0.2;
                if (!(!p.covered && distance < p.size * 0.5 + FlutterFall.brushReach
                      && closest.y >= ledgeY - FlutterFall.brushBelow)) continue;
                var hop = SwiftRandom.random(R.closed(30.0, 80.0), ref rng);
                letGo(ref p, push: new Double2(clamp(velocity.x * 0.3, 160), hop));
            }
            else if (p.restingFor != null)
            {
                if (!(fast && distance < p.size * 0.5 + FlutterFall.kickReach)) continue;
                var scatter = SwiftRandom.random(R.closed(-40.0, 40.0), ref rng);
                var hop = SwiftRandom.random(R.closed(150.0, 260.0), ref rng);
                letGo(ref p, push: new Double2(clamp(velocity.x * 0.5, 420) + scatter, hop));
            }
            else
            {
                if (!(fast && distance < p.size * 0.5 + 24)) continue;
                var push = new Double2(clamp(velocity.x * 0.4, 320), clamp(velocity.y * 0.4, 320));
                if (!(push.x * push.x + push.y * push.y > p.gust.x * p.gust.x + p.gust.y * p.gust.y)) continue;
                p.gust = push;
            }
            particles[i] = p;
            moved += 1;
        }
        return moved;
    }

    /// The point on the segment from `a` to `b` nearest to `point`.
    internal static Double2 closest(Double2 to, Double2 onSegment, Double2 b)
    {
        Double2 point = to, a = onSegment;
        Double2 ab = b - a, ap = point - a;
        var lengthSquared = ab.x * ab.x + ab.y * ab.y;
        var t = lengthSquared > 0 ? Math.Min(1, Math.Max(0, (ap.x * ab.x + ap.y * ab.y) / lengthSquared)) : 0;
        return a + ab * t;
    }

    private static double clamp(double value, double limit) => Math.Min(limit, Math.Max(-limit, value));

    /// A leaf blower's nozzle at `nozzle`, pointing along `direction` (1 = right): every leaf within
    /// `reach` ahead of it, on the floor or in the air low down, is lifted and sent tumbling away.
    /// Returns how many leaves it caught.
    public int blow(Double2 nozzle, double direction, double reach, double strength)
    {
        var caught = 0;
        for (int i = 0; i < particles.Count; i++)
        {
            var p = particles[i];
            var ahead = (p.position.x - nozzle.x) * direction;
            if (!(ahead > -10 && ahead < reach && Math.Abs(p.position.y - nozzle.y) < reach * 0.6)) continue;
            var t = 1 - Math.Max(0, ahead) / reach;
            var push = strength * (0.45 + 0.55 * t);
            if (p.gust.x * direction < push)
                p.gust.x = push * direction;
            var lift = strength * (0.3 + 0.4 * t) * (0.7 + 0.6 * SwiftRandom.random(R.closed(0.0, 1.0), ref rng));
            p.gust.y = Math.Max(p.gust.y, lift);
            p.spin = (Math.Abs(p.spin) + 2.5) * direction;
            if (p.restingFor != null)
            {
                p.restingFor = null;
                p.position.y += 2;
            }
            if (p.perch is { } id)
            {
                p.fromLedge = id;
                p.perch = null;
                p.covered = false;
            }
            p.blown = true;
            particles[i] = p;
            caught += 1;
        }
        return caught;
    }

    public void removeAll()
    {
        particles.Clear();
    }

    private FlutterParticle spawn(double width, double height)
    {
        // Arguments in the Swift's order: the draws must come in the same sequence.
        var x = SwiftRandom.random(R.closed(-0.1, 1.1), ref rng) * width;
        var y = height + SwiftRandom.random(R.closed(10.0, 80.0), ref rng);
        var angle = SwiftRandom.random(R.halfOpen(0.0, 2 * Math.PI), ref rng);
        var spin = SwiftRandom.random(R.closed(-1.6, 1.6), ref rng);
        var phase = SwiftRandom.random(R.halfOpen(0.0, 2 * Math.PI), ref rng);
        var size = SwiftRandom.random(sizes, ref rng);
        var kind = SwiftRandom.random(R.halfOpen(0, kinds), ref rng);
        var p = new FlutterParticle(position: new Double2(x, y), velocity: Double2.zero, angle: angle, spin: spin,
                                    phase: phase, size: size, kind: kind);
        p.id = nextID;
        nextID += 1;
        return p;
    }

    /// Takes the resting one nearest `position` within `reach` (the fox picking up a leaf) and returns
    /// its kind, or nil if none rests there.
    public int? take(Double2 near, double reach)
    {
        var position = near;
        int? best = null;
        var bestDistance = reach;
        for (int i = 0; i < particles.Count; i++)
        {
            var p = particles[i];
            if (!(p.restingFor != null && !p.covered)) continue;
            var d = Math.Abs(p.position.x - position.x) + Math.Abs(p.position.y - position.y) * 0.5;
            if (d < bestDistance) { bestDistance = d; best = i; }
        }
        if (best is not { } index) return null;
        var kind = particles[index].kind;
        particles.RemoveAt(index);
        return kind;
    }

    /// Lets go of one at `position` (the fox dropping a leaf he carried): it flutters down from there.
    public void drop(Double2 at, int kind)
    {
        var angle = SwiftRandom.random(R.closed(-0.6, 0.6), ref rng);
        var spin = SwiftRandom.random(R.closed(-1.2, 1.2), ref rng);
        var size = SwiftRandom.random(sizes, ref rng);
        var p = new FlutterParticle(position: at, velocity: new Double2(0, -20), angle: angle, spin: spin, phase: 0,
                                    size: size, kind: kind % Math.Max(1, kinds));
        p.id = nextID;
        nextID += 1;
        particles.Add(p);
    }
}

/// New Year fireworks: bursts of sparks that rise, open and fall away, drawn as small glows.
public sealed class Fireworks
{
    public record struct Spark
    {
        public Double2 position;
        public Double2 velocity;
        public double age;
        public double life;
        public int hue;

        public Spark(Double2 position, Double2 velocity, double age, double life, int hue)
        {
            this.position = position;
            this.velocity = velocity;
            this.age = age;
            this.life = life;
            this.hue = hue;
        }
    }

    public List<Spark> sparks { get; private set; } = new();
    public static readonly List<Float3> palette = [
        new(1, 0.82f, 0.35f), new(1, 0.4f, 0.35f), new(0.55f, 0.85f, 1), new(0.75f, 1, 0.55f), new(1, 0.55f, 0.9f),
    ];
    private SplitMix64 rng;
    private double untilNext = 0.0;

    public Fireworks(ulong seed)
    {
        rng = new SplitMix64(seed);
    }

    /// 1 when a spark is new, falling to 0 at the end of its life.
    public static float brightness(Spark spark) => (float)Math.Max(0, 1 - spark.age / spark.life);

    /// Advances by `dt`; while `launching`, a new burst opens every second or two somewhere in the
    /// upper half of a `width` x `height` screen.
    public void step(double dt, double width, double height, bool launching)
    {
        if (launching)
        {
            untilNext -= dt;
            if (untilNext <= 0)
            {
                untilNext = SwiftRandom.random(R.closed(0.8, 2.0), ref rng);
                var x = SwiftRandom.random(R.closed(0.15, 0.85), ref rng) * width;
                var y = SwiftRandom.random(R.closed(0.55, 0.85), ref rng) * height;
                burst(at: new Double2(x, y));
            }
        }
        var span = CollectionsMarshal.AsSpan(sparks);
        for (int i = 0; i < span.Length; i++)
        {
            span[i].age += dt;
            span[i].velocity.y -= 90 * dt;
            span[i].velocity *= Math.Max(0, 1 - 1.2 * dt);
            span[i].position += span[i].velocity * dt;
        }
        sparks.RemoveAll(s => s.age >= s.life);
    }

    private void burst(Double2 at)
    {
        var centre = at;
        var hue = SwiftRandom.random(R.halfOpen(0, Fireworks.palette.Count), ref rng);
        var count = 36;
        var speed = SwiftRandom.random(R.closed(140.0, 220.0), ref rng);
        for (int i = 0; i < count; i++)
        {
            var angle = (double)i / (double)count * 2 * Math.PI + SwiftRandom.random(R.closed(-0.05, 0.05), ref rng);
            var v = speed * SwiftRandom.random(R.closed(0.75, 1.05), ref rng);
            var life = SwiftRandom.random(R.closed(1.3, 2.0), ref rng);
            sparks.Add(new Spark(position: centre, velocity: new Double2(Math.Cos(angle), Math.Sin(angle)) * v, age: 0,
                                 life: life, hue: hue));
        }
    }
}

/// Summer evenings: a handful of fireflies drifting low over the screen and pulsing.
public static class Fireflies
{
    /// Position (0...1 of the area, y up) and glow (0...1) of firefly `index` at `time` seconds.
    public static (Double2 position, double glow) state(int index, double time)
    {
        var s = (double)index * 1.618;
        var x = 0.5 + 0.42 * Math.Sin(time * (0.05 + 0.013 * (double)(index % 5)) + s * 3.1)
            + 0.05 * Math.Sin(time * 0.31 + s);
        var y = 0.22 + 0.16 * Math.Sin(time * (0.07 + 0.011 * (double)(index % 4)) + s * 1.7)
            + 0.04 * Math.Sin(time * 0.43 + s * 2);
        var cycle = (time * (0.21 + 0.03 * (double)(index % 3)) + s) % 1;
        var glow = cycle < 0.35 ? Math.Sin(cycle / 0.35 * Math.PI) : 0;
        return (new Double2(x, y), glow);
    }
}
