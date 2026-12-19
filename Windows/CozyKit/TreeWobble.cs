// Twin of Sources/CozyKit/TreeWobble.swift
namespace CozyKit;

/// The Christmas tree, rocked by the window it stands on, thrown off it by a shake, and picked up and
/// put down by the user. Standing, it is a weighted pendulum on a wide, heavy base: a change in the
/// window's speed tips it the other way (it lags behind) and the base sets it upright again, so dragging
/// a window only makes it wobble. A shake (the window jerked back and forth, `shaken`) throws it off: it
/// tumbles down to whatever is below, topples over there, lies a moment and gets up again where it
/// landed. Picked up (`pickUp`, `carry`), it trails behind the pointer; let go of gently it drops
/// upright onto what is under it, flung hard it tumbles. The owner learns where it came down from
/// `step`'s `.landed` and stands it there from then on. Angles are radians, positive leaning right
/// (towards +x); positions are global points, y up.
public record struct TreeWobble
{
    public abstract record State
    {
        public sealed record Standing : State;
        /// In the user's hand: where its base is.
        public sealed record Held(Double2 position) : State;
        /// In the air: thrown off a shaken window, let go of, or left with nothing under it. Tumbling, it
        /// comes down on its side; otherwise it rights itself on the way and lands standing.
        public sealed record Flying(Double2 position, Double2 velocity, bool tumbling) : State;
        /// Landed tumbling: its weight is taking it over.
        public sealed record Falling : State;
        /// On its side where it came down.
        public sealed record Lying(double since) : State;
        /// Getting up again.
        public sealed record Rising : State;

        public static readonly State standing = new Standing();
        public static readonly State falling = new Falling();
        public static readonly State rising = new Rising();
    }

    public abstract record Event
    {
        /// It came down here (its base): it stays here now.
        public sealed record Landed(Double2 position) : Event;
    }

    /// Standing, it never leans further than this: the base catches it.
    public const double maxWobble = 0.32;
    /// Wobble frequency (radians a second) and damping, while it stands.
    public const double stiffness = 9.0;
    public const double damping = 3.2;
    public const double gravity = 1500.0;
    /// How long it lies where it fell before getting up, and how fast it gets up (radians a second).
    public const double lieSeconds = 1.4;
    public const double riseSpeed = 2.8;
    /// Let go of faster than this (points a second) it was thrown, and tumbles.
    public const double flingSpeed = 1300.0;
    /// Fastest it leaves a shaken window or the user's hand.
    public static readonly Double2 maxThrow = new(900, 700);

    public double angle { get; private set; } = 0.0;
    public double spin { get; private set; } = 0.0;
    public State state { get; private set; } = State.standing;
    /// Its height (points): a taller tree rocks more slowly.
    public double height;

    public TreeWobble(double height) { this.height = height; }

    public bool isStanding => state == State.standing;

    /// In the user's hand or in the air: drawn where it is, not on any window.
    public bool isLoose => state is State.Held or State.Flying;

    /// Where it is while it is loose.
    public Double2? loosePosition => state switch
    {
        State.Held h => h.position,
        State.Flying f => f.position,
        _ => null,
    };

    /// It can be picked up standing or once it is lying still or getting up.
    public bool canPickUp => state is State.Standing or State.Lying or State.Rising;

    /// Set up again, upright in its place.
    public void reset()
    {
        angle = 0;
        spin = 0;
        state = State.standing;
    }

    /// A knock that rocks it while it stands (an axe, a tug), in radians a second.
    public void nudge(double spin)
    {
        if (state != State.standing) return;
        this.spin += spin;
    }

    /// The window under it was shaken; `velocity` is how it was moving at the end of the shake. It is
    /// thrown off that way, tipping over as it goes.
    public void shaken(Double2 velocity, Double2 @base, double now)
    {
        switch (state)
        {
            case State.Standing or State.Lying or State.Rising:
                double way = velocity.x > 0 ? 1 : (velocity.x < 0 ? -1 : (angle >= 0 ? 1 : -1));
                var vx = way * Math.Min(Math.Max(Math.Abs(velocity.x) * 0.35, 180), TreeWobble.maxThrow.x);
                state = new State.Flying(@base + new Double2(0, 2), new Double2(vx, 320), true);
                spin = way * 3.2;
                break;
        }
    }

    /// Its window went away under it: it drops from `base`.
    public void drop(Double2 from)
    {
        switch (state)
        {
            case State.Standing or State.Lying or State.Rising or State.Falling:
                state = new State.Flying(from, Double2.zero, Math.Abs(angle) > 0.6);
                break;
        }
    }

    /// The user took hold of it; its base is at `base`. Returns false if it cannot be picked up now.
    public bool pickUp(Double2 @base)
    {
        if (!canPickUp) return false;
        state = new State.Held(@base);
        return true;
    }

    /// Carried to `base`, the pointer moving at `velocity`: it trails behind, leaning back.
    public void carry(Double2 to, Double2 velocity, double dt)
    {
        if (state is not State.Held) return;
        state = new State.Held(to);
        if (!(dt > 0)) return;
        var target = Math.Min(Math.Max(-velocity.x * 0.0004, -0.45), 0.45);
        var next = angle + (target - angle) * Math.Min(1, dt * 8);
        spin = (next - angle) / dt;
        angle = next;
    }

    /// The user let go, the pointer moving at `velocity`.
    public void letGo(Double2 velocity)
    {
        if (state is not State.Held held) return;
        var position = held.position;
        var speed = Math.Sqrt(velocity.x * velocity.x + velocity.y * velocity.y);
        var v = new Double2(Math.Min(Math.Max(velocity.x, -TreeWobble.maxThrow.x), TreeWobble.maxThrow.x),
                            Math.Min(Math.Max(velocity.y, -TreeWobble.maxThrow.y), TreeWobble.maxThrow.y));
        var tumbling = speed > TreeWobble.flingSpeed;
        state = new State.Flying(position, v, tumbling);
        spin = tumbling ? (v.x >= 0 ? 3.2 : -3.2) : 0;
    }

    /// Advances by `dt`. `acceleration` is the window's (points per second squared, y up) under its
    /// base; `floorY` is the top of whatever is below it while it flies, and `bounds` the span of
    /// screens it stays within (nil: no limit, Swift's default `-.infinity...(.infinity)`).
    public Event? step(double dt, Double2 acceleration, double floorY, double now, ClosedRange<double>? bounds = null)
    {
        var limits = bounds ?? new ClosedRange<double>(double.NegativeInfinity, double.PositiveInfinity);
        if (!(dt > 0)) return null;
        var lever = height * 0.4;
        switch (state)
        {
            case State.Standing:
            {
                // Lags behind the window; the base sets it upright.
                var push = -Math.Min(Math.Max(acceleration.x, -60000), 60000) / lever
                    - TreeWobble.stiffness * TreeWobble.stiffness * angle - TreeWobble.damping * spin;
                spin += push * dt;
                angle += spin * dt;
                if (Math.Abs(angle) > TreeWobble.maxWobble)
                {
                    angle = angle > 0 ? TreeWobble.maxWobble : -TreeWobble.maxWobble;
                    spin *= -0.3;
                }
                break;
            }
            case State.Held:
                break;
            case State.Flying flying:
            {
                var position = flying.position;
                var velocity = flying.velocity;
                var tumbling = flying.tumbling;
                velocity.y -= TreeWobble.gravity * dt;
                position += velocity * dt;
                if (position.x < limits.lowerBound || position.x > limits.upperBound)
                {
                    position.x = Math.Min(Math.Max(position.x, limits.lowerBound), limits.upperBound);
                    velocity.x *= -0.3;
                }
                if (tumbling)
                {
                    angle = Math.Min(Math.Max(angle + spin * dt, -Math.PI / 2), Math.PI / 2);
                }
                else
                {
                    // It rights itself as it drops.
                    var next = angle * (1 - Math.Min(1, dt * 6));
                    spin = (next - angle) / dt;
                    angle = next;
                }
                if (!(position.y <= floorY && velocity.y < 0))
                {
                    state = new State.Flying(position, velocity, tumbling);
                    return null;
                }
                position.y = floorY;
                if (tumbling)
                {
                    // It goes over on its side.
                    double way = angle != 0 ? (angle > 0 ? 1 : -1) : (velocity.x >= 0 ? 1 : -1);
                    if (Math.Abs(angle) < 0.08) angle = way * 0.08;
                    spin = way * Math.Max(Math.Abs(spin) * 0.3, 1);
                    state = State.falling;
                }
                else
                {
                    // Its top carries on a little as its base stops.
                    spin = Math.Min(Math.Max(velocity.x * 0.004, -2), 2);
                    state = State.standing;
                }
                return new Event.Landed(position);
            }
            case State.Falling:
                // Its weight takes it over.
                spin += TreeWobble.gravity / lever * Math.Sin(angle) * dt;
                angle += spin * dt;
                if (Math.Abs(angle) >= Math.PI / 2)
                {
                    angle = angle > 0 ? Math.PI / 2 : -Math.PI / 2;
                    spin = 0;
                    state = new State.Lying(now);
                }
                break;
            case State.Lying lying:
                if (now - lying.since > TreeWobble.lieSeconds) state = State.rising;
                break;
            case State.Rising:
            {
                double way = angle > 0 ? 1 : -1;
                angle -= way * TreeWobble.riseSpeed * dt;
                spin = -way * TreeWobble.riseSpeed;
                if (angle * way < 0.06)
                {
                    // Up, with a little rock past upright.
                    angle = 0;
                    spin = -way * 0.9;
                    state = State.standing;
                }
                break;
            }
        }
        return null;
    }
}

/// Notices a window being shaken while the user drags it: its motion reverses sharply a couple of
/// times within a moment, or it is flung very fast. Kept per window by whoever watches it.
public sealed class ShakeDetector
{
    /// Below this speed (points a second) a change of direction is not counted.
    public const double reversalSpeed = 250.0;
    public const int reversals = 2;
    public const double span = 0.9;
    /// A fling this fast counts as a shake by itself.
    public const double flingSpeed = 1400.0;

    private Int2 lastSign = new(0, 0);
    private List<double> times = new();

    public ShakeDetector() { }

    /// Swift's value copy (`var copy = detector`).
    public ShakeDetector copy() => new() { lastSign = lastSign, times = new List<double>(times) };

    /// The window's velocity as of a new reading. Returns true when this reading completes a shake.
    public bool observe(Double2 velocity, bool dragging, double now)
    {
        var v = velocity;
        if (!dragging)
        {
            times.Clear();
            lastSign = Int2.zero;
            return false;
        }
        for (int axis = 0; axis < 2; axis++)
        {
            if (!(Math.Abs(v[axis]) > ShakeDetector.reversalSpeed)) continue;
            var sign = v[axis] > 0 ? 1 : -1;
            if (lastSign[axis] != 0 && lastSign[axis] != sign) times.Add(now);
            lastSign[axis] = sign;
        }
        times.RemoveAll(t => now - t > ShakeDetector.span);
        if (times.Count >= ShakeDetector.reversals || Math.Sqrt(v.x * v.x + v.y * v.y) > ShakeDetector.flingSpeed)
        {
            times.Clear();
            return true;
        }
        return false;
    }
}
