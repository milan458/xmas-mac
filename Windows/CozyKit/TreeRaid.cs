// Twin of Sources/CozyKit/TreeRaid.swift
namespace CozyKit;

/// The yeti's visit. He doesn't like snowmen or Christmas trees: he walks up to each snowman and throws
/// snowballs at it, the first one wide and the second one home, which breaks it; then he takes his axe
/// to the tree, which comes down on the third swing. Then he picks up the ornaments and presents lying
/// about (`loot`) and runs off the screen with them; with nothing to take he vanishes in a puff of snow.
/// Positions are global x along whatever he walks on; the app keeps him on his surface and draws him.
public sealed class YetiRaid
{
    public abstract record Event
    {
        /// A snowball thrown at a snowman (its bottom ball's id); `hits` false for the one that misses.
        public sealed record ThrowAt(int snowman, bool hits) : Event;
        /// A swing of the axe into the tree; `fells` on the last one.
        public sealed record Chop(int strike, bool fells) : Event;
        /// He picked this up (one of `loot`'s ids): it goes in his arms.
        public sealed record PickUp(int id) : Event;
        /// He is gone: the app shows the puff.
        public sealed record Vanish : Event;
        /// He ran off the screen with what he picked up.
        public sealed record Escaped : Event;

        public static readonly Event vanish = new Vanish();
        public static readonly Event escaped = new Escaped();
    }

    public abstract record Phase
    {
        public sealed record Walking : Phase;
        public sealed record Throwing(int snowman) : Phase;
        public sealed record Chopping : Phase;
        public sealed record Lingering(double until) : Phase;
        /// After the tree: going from one thing to the next, stooping for each, then running off.
        public sealed record Looting : Phase;
        public sealed record PickingUp(double until) : Phase;
        /// A last smug look back before he runs off with the sack.
        public sealed record Gloating(double until) : Phase;
        public sealed record Running : Phase;
        public sealed record Gone : Phase;

        public static readonly Phase walking = new Walking();
        public static readonly Phase chopping = new Chopping();
        public static readonly Phase looting = new Looting();
        public static readonly Phase running = new Running();
        public static readonly Phase gone = new Gone();
    }

    public const double walkSpeed = 95.0;
    public const double runSpeed = 230.0;
    /// How near he gets to a thing to pick it up, and how long he stoops for it.
    public const double pickReach = 14.0;
    public const double pickSeconds = 0.7;
    public const double gloatSeconds = 0.6;
    /// After the ball that breaks a snowman, he stands and watches (and laughs) this long.
    public const double watchSeconds = 1.6;
    /// He throws from about this far off, and swings at the tree from beside it.
    public const double throwRange = 240.0;
    public const double chopReach = 58.0;
    public const double throwEvery = 1.2;
    public const double chopEvery = 0.75;
    public const int strikesToFell = 3;
    /// After the tree comes down he stays this long (1 to 2 seconds), then vanishes.
    public const double linger = 1.5;

    public double x { get; private set; }
    public double facing { get; private set; } = 1;
    public Phase phase { get; private set; } = Phase.walking;
    public int strikes { get; private set; } = 0;
    /// Snowmen he has thrown at once already (and missed).
    private HashSet<int> missed = new();
    private double nextAction = 0.0;
    private double restUntil = 0.0;
    /// How many things he has picked up.
    public int carried { get; private set; } = 0;
    /// How fast he walks and runs against the usual (the speed slider).
    public double speed = 1.0;
    private readonly double minX;
    private readonly double maxX;

    /// `screenMinX` and `screenMaxX` are the edges of the screen he runs off.
    public YetiRaid(double x, double screenMinX = double.NegativeInfinity, double screenMaxX = double.PositiveInfinity)
    {
        this.x = x;
        minX = screenMinX;
        maxX = screenMaxX;
    }

    /// Swift's value copy (`var copy = raid`).
    public YetiRaid copy()
    {
        var c = (YetiRaid)MemberwiseClone();
        c.missed = new HashSet<int>(missed);
        return c;
    }

    public bool isGone => phase == Phase.gone;

    // Swift's `min(by:)`: the first of the nearest.
    private static (int id, double x)? nearest(IReadOnlyList<(int id, double x)> list, double to)
    {
        (int id, double x)? best = null;
        foreach (var e in list)
            if (best is not { } b || Math.Abs(e.x - to) < Math.Abs(b.x - to)) best = e;
        return best;
    }

    /// `snowmen` are the ones still standing (bottom ball id and x); `treeX` is where the tree stands,
    /// nil once it is down or if there is none. `loot` is what he may take once the tree is down (an id
    /// and x each, on his floor).
    public List<Event> step(double dt, double now, IReadOnlyList<(int id, double x)> snowmen, double? treeX,
                            IReadOnlyList<(int id, double x)>? loot = null)
    {
        loot ??= [];
        switch (phase)
        {
            case Phase.Gone:
                return [];
            case Phase.Looting:
            {
                if (!(now >= nextAction)) return [];
                if (nearest(loot, x) is not { } next)
                {
                    if (!(carried > 0))
                    {
                        // Nothing to take: he has already stood a moment, so vanishes sooner.
                        phase = new Phase.Lingering(now + YetiRaid.linger - 0.7);
                        return [];
                    }
                    // Off the nearer side of the screen.
                    facing = x - minX < maxX - x ? -1 : 1;
                    phase = new Phase.Gloating(now + YetiRaid.gloatSeconds);
                    return [];
                }
                if (Math.Abs(next.x - x) <= YetiRaid.pickReach || walk(next.x, dt))
                {
                    carried += 1;
                    phase = new Phase.PickingUp(now + YetiRaid.pickSeconds);
                    return [new Event.PickUp(next.id)];
                }
                return [];
            }
            case Phase.PickingUp p:
                if (now >= p.until) phase = Phase.looting;
                return [];
            case Phase.Gloating g:
                if (now >= g.until) phase = Phase.running;
                return [];
            case Phase.Running:
                x += facing * YetiRaid.runSpeed * speed * dt;
                if (x < minX - 90 || x > maxX + 90)
                {
                    phase = Phase.gone;
                    return [Event.escaped];
                }
                return [];
            case Phase.Lingering l:
                if (!(now >= l.until)) return [];
                phase = Phase.gone;
                return [Event.vanish];
            case Phase.Chopping:
            {
                if (!(treeX != null && strikes < YetiRaid.strikesToFell)) return lingerFrom(now);
                if (!(now >= nextAction)) return [];
                strikes += 1;
                nextAction = now + YetiRaid.chopEvery;
                var fells = strikes == YetiRaid.strikesToFell;
                if (fells)
                {
                    // A moment to look pleased, then the spoils.
                    phase = Phase.looting;
                    nextAction = now + 0.7;
                }
                return [new Event.Chop(strikes, fells)];
            }
            case Phase.Throwing throwing:
            {
                var target = throwing.snowman;
                (int id, double x)? found = null;
                foreach (var s in snowmen) if (s.id == target) { found = s; break; }
                if (found is not { } man)
                {
                    phase = Phase.walking;
                    return step(dt, now, snowmen, treeX);
                }
                facing = man.x >= x ? 1 : -1;
                if (!(now >= nextAction)) return [];
                nextAction = now + YetiRaid.throwEvery;
                var hits = missed.Contains(target);
                missed.Add(target);
                if (hits)
                {
                    // He stays to watch it break, and laughs.
                    phase = Phase.walking;
                    restUntil = now + YetiRaid.watchSeconds;
                }
                return [new Event.ThrowAt(target, hits)];
            }
            case Phase.Walking:
            {
                if (!(now >= restUntil)) return [];
                if (nearest(snowmen, x) is { } man)
                {
                    // Up to throwing range of the nearest snowman, from the side he is on.
                    double side = x <= man.x ? -1 : 1;
                    if (walk(man.x + side * YetiRaid.throwRange, dt) || Math.Abs(man.x - x) <= YetiRaid.throwRange)
                    {
                        facing = man.x >= x ? 1 : -1;
                        phase = new Phase.Throwing(man.id);
                        nextAction = Math.Max(nextAction, now + 0.4);
                    }
                    return [];
                }
                if (treeX is double tx)
                {
                    double side = x <= tx ? -1 : 1;
                    if (walk(tx + side * YetiRaid.chopReach, dt))
                    {
                        facing = tx >= x ? 1 : -1;
                        phase = Phase.chopping;
                        nextAction = now + 0.4;
                    }
                    return [];
                }
                return lingerFrom(now);
            }
        }
        return [];
    }

    // Swift's private `linger(now:)`; renamed because C# can't have a method and the `linger` constant
    // under one name.
    private List<Event> lingerFrom(double now)
    {
        phase = new Phase.Lingering(now + YetiRaid.linger);
        return [];
    }

    /// Walks towards `target`; true once there.
    private bool walk(double to, double dt)
    {
        var target = to;
        var gap = target - x;
        if (Math.Abs(gap) < 2) return true;
        facing = gap > 0 ? 1 : -1;
        x += facing * Math.Min(Math.Abs(gap), YetiRaid.walkSpeed * speed * dt);
        return Math.Abs(target - x) < 2;
    }
}

/// The tree thief's visit. He tiptoes up to the tree and makes off with it over his shoulder; as soon
/// as he has it, two snowmen pop up and pelt him with snowballs. Hit by both, he drops the tree (it
/// stands back up where it was) and runs off the screen.
public record struct ThiefRaid
{
    public enum Event
    {
        /// He has the tree: two snowmen should appear, one each side, and start throwing at him.
        grabbed,
        /// Hit enough: the tree goes back, and the snowmen can go.
        droppedTree,
        /// Off the screen.
        gone,
    }

    public abstract record Phase
    {
        public sealed record Sneaking : Phase;
        public sealed record Grabbing(double until) : Phase;
        public sealed record Carrying : Phase;
        public sealed record Fleeing : Phase;
        public sealed record Gone : Phase;

        public static readonly Phase sneaking = new Sneaking();
        public static readonly Phase carrying = new Carrying();
        public static readonly Phase fleeing = new Fleeing();
        public static readonly Phase gone = new Gone();
    }

    public const double sneakSpeed = 60.0;
    public const double carrySpeed = 45.0;
    public const double fleeSpeed = 260.0;
    public const double reach = 30.0;
    public const double grabSeconds = 0.8;
    public const int hitsToDrop = 2;

    public double x { get; private set; }
    public double facing { get; private set; }
    public Phase phase { get; private set; } = Phase.sneaking;
    public int hits { get; private set; } = 0;
    /// The screen's span he runs off, global x.
    private readonly double minX, maxX;

    public ThiefRaid(double x, double screenMinX, double screenMaxX)
    {
        this.x = x;
        minX = screenMinX;
        maxX = screenMaxX;
        facing = 1;
    }

    /// He has the tree (it moves with him).
    public bool hasTree => phase == Phase.carrying;
    /// How fast he goes against the usual (the speed slider).
    public double speed = 1.0;
    /// Points a second he is moving now.
    public double currentSpeed => phase switch
    {
        Phase.Sneaking => ThiefRaid.sneakSpeed * speed,
        Phase.Carrying => ThiefRaid.carrySpeed * speed,
        Phase.Fleeing => ThiefRaid.fleeSpeed * speed,
        _ => 0,
    };

    /// A snowball got him.
    public List<Event> hit()
    {
        if (phase is not (Phase.Grabbing or Phase.Carrying)) return [];
        hits += 1;
        if (hits < ThiefRaid.hitsToDrop) return [];
        phase = Phase.fleeing;
        // Away from the tree, the way he came.
        facing = -facing;
        return [Event.droppedTree];
    }

    public List<Event> step(double dt, double now, double treeX)
    {
        switch (phase)
        {
            case Phase.Gone:
                return [];
            case Phase.Sneaking:
            {
                var target = treeX - facing * ThiefRaid.reach;
                var gap = target - x;
                facing = treeX >= x ? 1 : -1;
                if (Math.Abs(gap) <= ThiefRaid.sneakSpeed * speed * dt)
                {
                    x = target;
                    phase = new Phase.Grabbing(now + ThiefRaid.grabSeconds);
                }
                else
                {
                    x += (gap > 0 ? 1 : -1) * ThiefRaid.sneakSpeed * speed * dt;
                }
                return [];
            }
            case Phase.Grabbing g:
                if (!(now >= g.until)) return [];
                phase = Phase.carrying;
                facing = -facing;
                return [Event.grabbed];
            case Phase.Carrying:
                x += facing * ThiefRaid.carrySpeed * speed * dt;
                return [];
            case Phase.Fleeing:
                x += facing * ThiefRaid.fleeSpeed * speed * dt;
                if (x < minX - 120 || x > maxX + 120)
                {
                    phase = Phase.gone;
                    return [Event.gone];
                }
                return [];
        }
        return [];
    }
}
