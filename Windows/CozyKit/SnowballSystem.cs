// Twin of Sources/CozyKit/SnowballSystem.swift
using System.Runtime.InteropServices;

namespace CozyKit;

/// A ball of snow that the pointer rolls along window tops and the ground, or picks up and carries.
/// It picks up snow as it rolls, falls off edges, lands on whatever is below (including another
/// ball) and stacks. Global coordinates, y up, points. `position` is the centre.
public record struct Snowball
{
    public abstract record Support
    {
        public sealed record Surface(int id) : Support;
        public sealed record Ball(int id) : Support;
        /// Picked up: it follows the pointer until it is let go.
        public sealed record Held : Support;
        /// Hugged by the fox on his back: it stays where he holds it (`SnowballSystem.cradle`).
        public sealed record Fox : Support;

        public static readonly Support held = new Held();
        public static readonly Support fox = new Fox();
        /// `.surface(id)` and `.ball(id)`, as Swift writes them.
        public static Support surface(int id) => new Surface(id);
        public static Support ball(int id) => new Ball(id);
    }

    public int id;
    public Double2 position;
    public double radius;
    public Double2 velocity;
    /// Rolling angle, radians; turns the surface texture.
    public double roll;
    private Support? _support;
    public Support? support
    {
        readonly get => _support;
        set
        {
            var oldValue = _support;
            _support = value;
            if (value != oldValue) surfaceMinX = null;
        }
    }
    public float seed;
    /// It came off a window top (rolled off, or shaken off) and has not landed yet: it breaks where it
    /// comes down.
    public bool fromWindow = false;
    /// Where the left end of the surface it rests on was last step, so it moves with a dragged window.
    internal double? surfaceMinX;

    public Snowball(int id, Double2 position, double radius, float seed)
    {
        this.id = id;
        this.position = position;
        this.radius = radius;
        this.velocity = Double2.zero;
        this.roll = 0;
        this._support = null;
        this.seed = seed;
        this.surfaceMinX = null;
    }

    public readonly double bottom => position.y - radius;
    public readonly double top => position.y + radius;
}

public sealed class SnowballSystem
{
    private static double length(Double2 v) => Math.Sqrt(v.x * v.x + v.y * v.y);

    public const double gravity = 1500;
    public const double maxFallSpeed = 1400;
    /// Rolling resistance, per second.
    public const double friction = 1.6;
    public const double maxRadius = 60;
    public const int maxBalls = 12;
    /// Fraction of the snow under a rolling ball that sticks to it.
    public const float pickUp = 0.35f;
    /// A ball landing this close to another's centre (as a fraction of the lower ball's radius) stays on top.
    public const double stackTolerance = 0.55;
    /// A ball bigger than this times the one below it does not stay on top: it rolls off.
    public const double maxStackRatio = 1.15;
    /// Three balls make a snowman; nothing more goes on a head.
    public const int maxStack = 3;
    /// How far outside a ball the pointer can still pick it up, points.
    public const double grabSlack = 4;
    /// A carried ball catches up with the pointer at this rate (per second).
    public const double carryFollow = 28;
    /// The fastest a ball let go of flies, points per second.
    public const double maxThrowSpeed = 1100;
    /// Let go faster than this, a ball is thrown rather than put down on the ball under it.
    public const double placeSpeed = 450;

    public List<Snowball> balls { get; private set; } = new();
    /// The ball the pointer is carrying.
    public int? heldID { get; private set; }
    /// Where the pointer took hold of it, from its centre.
    private Double2 grabOffset = Double2.zero;
    private int nextID = 1;
    /// Steps since the fox last held each ball he has: one he stops holding falls.
    private Dictionary<int, int> cradleAge = new();
    /// Balls that broke since the last `takeBroken()`: fallen from a window, or a snowman knocked down.
    private List<Snowball> broken = new();

    public SnowballSystem() { }

    /// Swift's value copy (`var copy = system`).
    public SnowballSystem copy()
    {
        var c = (SnowballSystem)MemberwiseClone();
        c.balls = new List<Snowball>(balls);
        c.cradleAge = new Dictionary<int, int>(cradleAge);
        c.broken = new List<Snowball>(broken);
        return c;
    }

    public bool isEmpty => balls.Count == 0;

    private ref Snowball slot(int index) => ref CollectionsMarshal.AsSpan(balls)[index];
    private Snowball? first(Func<Snowball, bool> where)
    {
        foreach (var b in balls) if (where(b)) return b;
        return null;
    }
    private int firstIndex(int id) => balls.FindIndex(b => b.id == id);

    public int add(Double2 at, double radius, float seed)
    {
        if (balls.Count >= SnowballSystem.maxBalls)
        {
            var oldest = balls.FindIndex(b => b.id != heldID);
            if (oldest >= 0) balls.RemoveAt(oldest);
        }
        var id = nextID;
        nextID += 1;
        balls.Add(new Snowball(id, at, radius, seed));
        return id;
    }

    public void removeAll()
    {
        balls.Clear();
        heldID = null;
    }

    /// Stacks of three (bottom, middle, top ball ids) that make a snowman. One being carried or
    /// falling stays a snowman.
    public List<List<int>> snowmen
    {
        get
        {
            var result = new List<List<int>>();
            foreach (var bottom in balls)
            {
                if (bottom.support is Snowball.Support.Ball) continue;
                if (first(b => b.support == Snowball.Support.ball(bottom.id)) is not { } middle ||
                    first(b => b.support == Snowball.Support.ball(middle.id)) is not { } top) continue;
                result.Add([bottom.id, middle.id, top.id]);
            }
            return result;
        }
    }

    // MARK: Picking up

    /// The ball a click at `point` would pick up: the one the point is most inside of.
    public int? ball(Double2 at)
    {
        var point = at;
        (int id, double closeness)? best = null;
        foreach (var ball in balls)
        {
            var d = point - ball.position;
            var reach = Math.Max(ball.radius, 10) + SnowballSystem.grabSlack;
            var distance = Math.Sqrt(d.x * d.x + d.y * d.y);
            if (!(distance <= reach)) continue;
            var closeness = distance / reach;
            if (best is not { } b || closeness < b.closeness) best = (ball.id, closeness);
        }
        return best?.id;
    }

    /// Picks up the ball at `point`, with any balls stacked on it. Returns false if there is none.
    public bool grab(Double2 at)
    {
        var point = at;
        if (heldID != null || ball(point) is not int id) return false;
        var index = firstIndex(id);
        if (index < 0) return false;
        heldID = id;
        grabOffset = point - balls[index].position;
        slot(index).support = Snowball.Support.held;
        slot(index).velocity = Double2.zero;
        return true;
    }

    /// Lets go of the carried ball. Over another ball it is put down on top of it (the id returned);
    /// otherwise it falls, or flies off if it was moving fast.
    public int? release()
    {
        try
        {
            if (heldID is not int id) return null;
            var index = firstIndex(id);
            if (index < 0) return null;
            var ball = balls[index];
            ball.support = null;
            var speed = length(ball.velocity);
            if (speed > SnowballSystem.maxThrowSpeed) ball.velocity *= SnowballSystem.maxThrowSpeed / speed;
            int? placedOn = null;
            if (speed < SnowballSystem.placeSpeed && dropTarget(id) is int target && first(b => b.id == target) is { } @base)
            {
                ball.position.x = @base.position.x;
                ball.velocity = Double2.zero;
                if (ball.bottom <= @base.top + 2)
                {
                    // Overlapping it: straight on top.
                    ball.support = Snowball.Support.ball(target);
                    ball.position.y = @base.top + ball.radius * 0.86;
                }
                // Otherwise it drops straight down onto it.
                placedOn = target;
            }
            balls[index] = ball;
            return placedOn;
        }
        finally
        {
            heldID = null;
        }
    }

    /// The ball a carried ball would be put down on if let go now: under it, near its middle, with
    /// nothing on it yet, at least nearly as big, and low enough in its stack for everything carried.
    public int? dropTarget(int @for)
    {
        var id = @for;
        if (first(b => b.id == id) is not { } ball) return null;
        var carried = stackHeight(ball);
        Snowball? best = null;
        foreach (var other in balls)
        {
            if (other.id == id) continue;
            if (other.support is not { } support || support == Snowball.Support.held || support == Snowball.Support.fox ||
                rests(other, id)) continue;
            if (!(ball.radius <= other.radius * SnowballSystem.maxStackRatio &&
                  depth(other) + 1 + carried <= SnowballSystem.maxStack &&
                  !balls.Any(b => b.support == Snowball.Support.ball(other.id)))) continue;
            var dx = Math.Abs(ball.position.x - other.position.x);
            if (!(dx < other.radius * 0.9 + ball.radius * 0.4 &&
                  ball.position.y > other.position.y &&
                  ball.bottom - other.top < 260)) continue;
            if (best is not { } b || other.top > b.top) best = other;
        }
        return best?.id;
    }

    /// The lowest surface with a visible cell at `x`: the ground, or the Dock over it.
    public static LandingSurface? floorSurface(double at, IReadOnlyList<LandingSurface> surfaces)
    {
        LandingSurface? best = null;
        foreach (var surface in surfaces)
        {
            if (surface.cell(at) == null) continue;
            if (best is not { } b || surface.y < b.y) best = surface;
        }
        return best;
    }

    /// Advances every ball by `dt`.
    /// - surfaces: window tops, the Dock and the ground, as for falling clumps.
    /// - surfaceTop: snow height on a surface's cell.
    /// - pointer, pointerVelocity: where the mouse is and how fast it moves (a carried ball follows it).
    /// - collect: removes snow from cells `from..<to` of a surface and returns the area taken (square points).
    public void step(double dt, IReadOnlyList<LandingSurface> surfaces, Func<int, int, float?> surfaceTop,
                     Double2? pointer, Double2 pointerVelocity, double floorY,
                     Func<int, int, int, float> collect)
    {
        if (!(dt > 0) || balls.Count == 0) return;
        if (heldID is int held && !balls.Any(b => b.id == held)) heldID = null;
        var byID = new Dictionary<int, LandingSurface>();
        foreach (var s in surfaces) byID.TryAdd(s.id, s);

        // Bottom balls first, then the ones resting on them, so a stack moves together.
        // (Swift's sort is stable; so is OrderBy.)
        var order = Enumerable.Range(0, balls.Count).OrderBy(i => depth(balls[i])).ToList();
        foreach (var index in order)
        {
            var ball = balls[index];
            switch (ball.support)
            {
                case Snowball.Support.Surface s:
                {
                    var id = s.id;
                    if (!byID.TryGetValue(id, out var surface)) { ball.support = null; break; }
                    // A dragged window carries the ball with it; the snow under it moves the same way.
                    if (ball.surfaceMinX is double last) ball.position.x += surface.minX - last;
                    ball.surfaceMinX = surface.minX;
                    // The pointer only moves a ball by picking it up: passing over it leaves it be.
                    var oldX = ball.position.x;
                    ball.velocity.x *= Math.Exp(-SnowballSystem.friction * dt);
                    if (Math.Abs(ball.velocity.x) < 2) ball.velocity.x = 0;
                    ball.position.x += ball.velocity.x * dt;
                    ball.roll -= (ball.position.x - oldX) / ball.radius;

                    if (surface.cell(ball.position.x) is not int cell)
                    {
                        // Rolled off the edge.
                        ball.support = null;
                        ball.velocity.y = 0;
                        ball.fromWindow = SnowballSystem.isWindow(id);
                        break;
                    }
                    // Pick up snow from the cells rolled over.
                    if (ball.position.x != oldX && surface.cell(oldX) is int from)
                    {
                        int lower = Math.Min(from, cell), upper = Math.Max(from, cell) + 1;
                        var area = (double)collect(id, lower, upper);
                        if (area > 0)
                        {
                            ball.radius = Math.Min(SnowballSystem.maxRadius, Math.Sqrt(ball.radius * ball.radius + area / Math.PI));
                        }
                    }
                    var height = (double)(surfaceTop(id, cell) ?? 0);
                    ball.position.y = surface.y + height * 0.6 + ball.radius * 0.94;
                    break;
                }
                case Snowball.Support.Ball sb:
                {
                    // A stack moves together, carried or falling.
                    if (first(b => b.id == sb.id) is not { } @base)
                    {
                        ball.support = null;
                        break;
                    }
                    ball.position = new Double2(@base.position.x, @base.top + ball.radius * 0.86);
                    ball.velocity = @base.velocity;
                    ball.roll = @base.roll * 0.15;
                    break;
                }
                case Snowball.Support.Held:
                    if (pointer is not { } p) break;
                    carry(ref ball, p - grabOffset, dt, surfaces, surfaceTop, collect);
                    break;
                case Snowball.Support.Fox:
                {
                    // He has to keep holding it: a ball he lets go of without a kick drops.
                    var age = cradleAge.GetValueOrDefault(ball.id) + 1;
                    cradleAge[ball.id] = age;
                    if (age > 3)
                    {
                        ball.support = null;
                        ball.velocity = Double2.zero;
                        cradleAge.Remove(ball.id);
                    }
                    break;
                }
                case null:
                    break;
            }

            if (ball.support == null)
            {
                var previousBottom = ball.bottom;
                ball.velocity.y = Math.Max(-SnowballSystem.maxFallSpeed, ball.velocity.y - SnowballSystem.gravity * dt);
                ball.velocity.x *= Math.Exp(-0.4 * dt);
                ball.position += ball.velocity * dt;
                ball.roll -= ball.velocity.x * dt / ball.radius;
                land(ref ball, index, previousBottom, surfaces, surfaceTop);
            }
            balls[index] = ball;
        }

        separateNeighbours();
        breakFallen();
        balls.RemoveAll(b => b.position.y < floorY - b.radius);
    }

    /// Window tops have ids from 0 up; the bottoms of the screens and the Dock are below 0.
    public static bool isWindow(int surface) => surface >= 0;

    /// The balls that broke since the last call (fallen from a window and landed), once each: the app
    /// bursts each into snow where it lies.
    public List<Snowball> takeBroken()
    {
        var result = broken;
        broken = new();
        return result;
    }

    /// Breaks a ball and everything stacked on it (a snowman hit three times, say): they are taken away
    /// and returned, to be burst into snow. A carried ball is left alone.
    public List<Snowball> breakStack(int from)
    {
        var id = from;
        if (id == heldID || !balls.Any(b => b.id == id)) return [];
        var gone = balls.Where(b => b.id == id || rests(b, id)).ToList();
        var ids = gone.Select(b => b.id).ToHashSet();
        balls.RemoveAll(b => ids.Contains(b.id));
        return gone;
    }

    /// A ball that came off a window and has landed breaks, with whatever is stacked on it.
    private void breakFallen()
    {
        // Swift iterates over a copy of the array while it changes.
        foreach (var ball in balls.ToList())
        {
            if (!ball.fromWindow) continue;
            if (ball.support is not Snowball.Support.Surface) continue;
            broken.AddRange(breakStack(ball.id));
        }
    }

    /// The plough's blade swept the ground from `fromX` to `toX` (moving `direction`, +1 or -1). Balls
    /// lying on a ground surface whose leading side it reached are taken away and returned; balls
    /// stacked on them topple forward, the higher the further, so a snowman comes apart and its
    /// pieces are ploughed in turn when they land ahead of the blade. A carried ball is left alone.
    public List<Snowball> plough(double fromX, double toX, double direction, Func<int, bool> isGround)
    {
        double low = Math.Min(fromX, toX), high = Math.Max(fromX, toX);
        var hit = balls.Where(ball =>
        {
            if (ball.support is not Snowball.Support.Surface s || !isGround(s.id)) return false;
            var leading = ball.position.x - ball.radius * direction;
            return leading >= low - ball.radius && leading <= high;
        }).ToList();
        if (hit.Count == 0) return [];
        var hitIDs = hit.Select(b => b.id).ToHashSet();
        // Everything stacked on them, found before any support changes.
        var stacked = balls.Where(ball =>
            !hitIDs.Contains(ball.id) && ball.support != Snowball.Support.held && hitIDs.Any(h => rests(ball, h))
        ).Select(b => b.id).ToHashSet();
        for (int index = 0; index < balls.Count; index++)
        {
            if (!stacked.Contains(balls[index].id)) continue;
            var height = Math.Max(0, balls[index].position.y - hit.Select(b => b.position.y).Min());
            slot(index).support = null;
            // Faster than the plough, so the pieces land ahead of the blade and are ploughed in turn.
            slot(index).velocity = new Double2(direction * (230 + height * 1.2), 170 + height * 0.6);
        }
        balls.RemoveAll(b => hitIDs.Contains(b.id));
        return hit;
    }

    /// Smaller than this, a melting ball is gone.
    public const double meltedRadius = 3;

    /// Balls near a fire melt. Each loses up to `rate` points of radius a second, less the further it
    /// is from the fire (`fire` is its middle, `halfWidth` half its width), and none beyond `reach`
    /// of its edge. A snowman melts from the top: its head, the smallest ball, goes first, and the
    /// balls above one that melts away drop onto what is below. A carried ball is left alone.
    /// Returns the balls that melted away.
    public List<Snowball> melt(Double2 near, double halfWidth, double reach, double rate, double dt)
    {
        var fire = near;
        if (!(dt > 0 && rate > 0 && reach > 0)) return [];
        var gone = new List<Snowball>();
        for (int index = 0; index < balls.Count; index++)
        {
            if (balls[index].support == Snowball.Support.held) continue;
            var d = balls[index].position - fire;
            var distance = Math.Max(0, Math.Sqrt(d.x * d.x + d.y * d.y) - balls[index].radius - halfWidth);
            var warmth = 1 - distance / reach;
            if (!(warmth > 0)) continue;
            slot(index).radius -= rate * warmth * dt;
            if (balls[index].radius < SnowballSystem.meltedRadius) gone.Add(balls[index]);
        }
        if (gone.Count == 0) return [];
        var goneIDs = gone.Select(b => b.id).ToHashSet();
        for (int index = 0; index < balls.Count; index++)
        {
            if (balls[index].support is Snowball.Support.Ball b && goneIDs.Contains(b.id))
            {
                slot(index).support = null;
                slot(index).velocity = Double2.zero;
            }
        }
        balls.RemoveAll(b => goneIDs.Contains(b.id));
        return gone;
    }

    /// A ball the fox can play with: lying on an edge, not carried, with nothing stacked on it.
    public bool isLoose(int id)
    {
        if (first(b => b.id == id) is not { } ball || id == heldID) return false;
        if (ball.support is Snowball.Support.Ball) return false;
        if (ball.support is Snowball.Support.Held) return false;
        return !balls.Any(b => b.support == Snowball.Support.ball(id));
    }

    /// The fox's paw hits a ball: it rolls off at `velocity.x` and, if `velocity.y` is above 0, hops.
    /// A zero velocity stops it (a paw on it). A ball in his paws flies off at `velocity`. Snowmen and carried balls are left alone.
    public void bat(int id, Double2 velocity)
    {
        if (!isLoose(id)) return;
        var index = firstIndex(id);
        if (index < 0) return;
        ref var ball = ref slot(index);
        ball.velocity.x = velocity.x;
        if (ball.support is Snowball.Support.Fox)
        {
            // Kicked out of his paws.
            ball.support = null;
            ball.velocity.y = velocity.y;
            cradleAge.Remove(id);
        }
        else if (velocity.y > 0 && ball.support is Snowball.Support.Surface)
        {
            ball.support = null;
            ball.velocity.y = velocity.y;
        }
    }

    /// The fox on his back holds a ball in his paws, its middle at `at`: it stays there, still, until
    /// he kicks it off (`bat`) or stops holding it (then it falls a few steps later). Only a loose ball,
    /// not one carried by the pointer or part of a snowman.
    public void cradle(int id, Double2 at)
    {
        var point = at;
        if (!isLoose(id)) return;
        var index = firstIndex(id);
        if (index < 0) return;
        ref var ball = ref slot(index);
        var old = ball.position;
        ball.support = Snowball.Support.fox;
        ball.velocity = Double2.zero;
        ball.roll -= (point.x - old.x) / Math.Max(ball.radius, 1);
        ball.position = point;
        cradleAge[id] = 0;
    }

    /// The fox's nose pushes a ball along an edge: its middle is kept at least at `x` (ahead of him,
    /// the way `speed` goes) and it rolls at his speed, picking up snow as it goes.
    public void shove(int id, double toX, double speed)
    {
        var x = toX;
        if (!isLoose(id)) return;
        var index = firstIndex(id);
        if (index < 0 || balls[index].support is not Snowball.Support.Surface) return;
        ref var ball = ref slot(index);
        if ((x - ball.position.x) * (speed == 0 ? 1 : speed) > 0) ball.position.x = x;
        ball.velocity.x = speed;
    }

    /// A shaken window throws off the balls on it (and the stacks on them), as it does its snow: a
    /// little of the window's sideways speed and a short hop, then they fall onto whatever is below.
    public void knockOff(int surface, Double2 windowVelocity)
    {
        var id = surface;
        for (int index = 0; index < balls.Count; index++)
        {
            if (balls[index].support != Snowball.Support.surface(id)) continue;
            ref var ball = ref slot(index);
            ball.support = null;
            ball.velocity = new Double2(Math.Min(Math.Max(windowVelocity.x * 0.15, -160), 160), 140);
            ball.fromWindow = SnowballSystem.isWindow(id);
        }
    }

    /// Follows the pointer. Pressed into the snow on the floor, it rolls along it and picks it up.
    private void carry(ref Snowball ball, Double2 to, double dt, IReadOnlyList<LandingSurface> surfaces,
                       Func<int, int, float?> surfaceTop, Func<int, int, int, float> collect)
    {
        var target = to;
        var old = ball.position;
        var next = old + (target - old) * Math.Min(1, dt * SnowballSystem.carryFollow);
        if (SnowballSystem.floorSurface(next.x, surfaces) is { } floor && floor.cell(next.x) is int cell)
        {
            var snowTop = floor.y + (double)(surfaceTop(floor.id, cell) ?? 0) * 0.6;
            if (next.y <= snowTop + ball.radius * 0.94 + 0.5)
            {
                if (next.x != old.x && floor.cell(old.x) is int from)
                {
                    var area = (double)collect(floor.id, Math.Min(from, cell), Math.Max(from, cell) + 1);
                    if (area > 0)
                    {
                        ball.radius = Math.Min(SnowballSystem.maxRadius, Math.Sqrt(ball.radius * ball.radius + area / Math.PI));
                    }
                    ball.roll -= (next.x - old.x) / ball.radius;
                }
                next.y = snowTop + ball.radius * 0.94;
            }
        }
        var moved = (next - old) / dt;
        ball.velocity = ball.velocity * 0.4 + moved * 0.6;
        ball.position = next;
    }

    /// True if `ball` sits on the ball `id`, directly or higher up its stack.
    private bool rests(Snowball ball, int on)
    {
        var id = on;
        var current = ball;
        var steps = 0;
        while (current.support is Snowball.Support.Ball b && steps < SnowballSystem.maxBalls)
        {
            if (b.id == id) return true;
            if (first(x => x.id == b.id) is not { } @base) return false;
            current = @base;
            steps += 1;
        }
        return false;
    }

    /// How many balls the stack from this one up has, itself included.
    private int stackHeight(Snowball of)
    {
        var height = 1;
        var current = of.id;
        while (first(b => b.support == Snowball.Support.ball(current)) is { } above && height < SnowballSystem.maxBalls)
        {
            height += 1;
            current = above.id;
        }
        return height;
    }

    /// 0 for a ball on a surface or falling, 1 on another ball, 2 on top of that.
    private int depth(Snowball of)
    {
        var depth = 0;
        var current = of;
        while (current.support is Snowball.Support.Ball b && first(x => x.id == b.id) is { } @base && depth < 4)
        {
            depth += 1;
            current = @base;
        }
        return depth;
    }

    private void land(ref Snowball ball, int index, double previousBottom,
                      IReadOnlyList<LandingSurface> surfaces, Func<int, int, float?> surfaceTop)
    {
        if (!(ball.velocity.y <= 0)) return;
        (double y, Snowball.Support support, double? x)? best = null;
        foreach (var surface in surfaces)
        {
            if (surface.cell(ball.position.x) is not int cell) continue;
            var top = surface.y + (double)(surfaceTop(surface.id, cell) ?? 0) * 0.6;
            if (previousBottom >= top - 1 && ball.bottom <= top && (best is not { } b || top > b.y))
            {
                best = (top, Snowball.Support.surface(surface.id), null);
            }
        }
        var carried = stackHeight(ball);
        var id = ball.id;
        foreach (var other in balls)
        {
            if (!(other.id != id && other.support != null && !rests(other, id))) continue;
            var dx = ball.position.x - other.position.x;
            if (!(Math.Abs(dx) < other.radius * SnowballSystem.stackTolerance && ball.radius <= other.radius * SnowballSystem.maxStackRatio &&
                  depth(other) + 1 + carried <= SnowballSystem.maxStack)) continue;
            var top = other.top - ball.radius * 0.14;
            // Nothing else may already sit on it.
            if (balls.Any(b => b.support == Snowball.Support.ball(other.id))) continue;
            if (previousBottom >= top - 1 && ball.bottom <= top && (best is not { } b || top > b.y))
            {
                best = (top, Snowball.Support.ball(other.id), other.position.x);
            }
        }
        if (best is not { } found) return;
        if (found.support is Snowball.Support.Ball) ball.fromWindow = false;
        ball.support = found.support;
        ball.position.y = found.y + ball.radius * 0.94;
        if (found.x is double fx) ball.position.x = fx;
        ball.velocity.y = 0;
    }

    /// Balls rolling on the same surface bump instead of passing through each other.
    private void separateNeighbours()
    {
        if (!(balls.Count > 1)) return;
        var span = CollectionsMarshal.AsSpan(balls);
        for (int i = 0; i < span.Length; i++)
        {
            if (span[i].support is not Snowball.Support.Surface sa) continue;
            for (int j = i + 1; j < span.Length; j++)
            {
                if (span[j].support is not Snowball.Support.Surface sb || sa.id != sb.id) continue;
                var dx = span[j].position.x - span[i].position.x;
                var minimum = span[i].radius + span[j].radius;
                if (!(Math.Abs(dx) < minimum)) continue;
                var push = (minimum - Math.Abs(dx)) / 2 * (dx >= 0 ? 1 : -1);
                span[i].position.x -= push;
                span[j].position.x += push;
                double vi = span[i].velocity.x, vj = span[j].velocity.x;
                span[i].velocity.x = vj * 0.8;
                span[j].velocity.x = vi * 0.8;
            }
        }
    }
}
