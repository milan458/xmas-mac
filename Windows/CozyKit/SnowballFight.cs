// Twin of Sources/CozyKit/SnowballFight.swift
namespace CozyKit;

/// Snowmen throwing snowballs at each other, by turns. Who throws first is chosen at random; after
/// that each throws in turn, a moment after the last throw. Every hit counts against the snowman it
/// hits, and the third breaks it (`hitsToBreak`): the fight is over and the one left standing wins.
/// Snowmen may stand on any edge: the ground, the Dock or a window top.
public sealed class SnowballFight
{
    public const int hitsToBreak = 3;
    /// The first throw comes this long after the fight starts, and each answer this long after the
    /// throw before it (seconds).
    public static readonly ClosedRange<double> firstThrow = R.closed(0.6, 1.4);
    public static readonly ClosedRange<double> answer = R.closed(1.1, 2.1);

    /// Hits taken so far, by snowman (the id of its bottom ball).
    public Dictionary<int, int> hits { get; private set; } = new();
    /// Whose turn it is, and when they throw.
    public int? turn { get; private set; }
    public double due { get; private set; }
    /// The snowman broken by the last hit, and the one left standing.
    public int? broken { get; private set; }
    public int? winner { get; private set; }
    /// Snowmen that have thrown, in order (for the turns, and for tests).
    public List<int> thrown { get; private set; } = new();

    public bool isOver => broken != null;

    // Swift's `init(now:rng: inout some RandomNumberGenerator)`; C# constructors can't be generic, so
    // one overload per generator.
    public SnowballFight(double now, ref SplitMix64 rng) { due = now + SwiftRandom.random(SnowballFight.firstThrow, ref rng); }
    public SnowballFight(double now, ref SystemRandomNumberGenerator rng) { due = now + SwiftRandom.random(SnowballFight.firstThrow, ref rng); }

    /// The snowman that thrown now, if it is someone's turn: the first is picked at random among
    /// `fighters`, then the turn goes round them. Nil while fewer than two are standing.
    public int? thrower<G>(IReadOnlyList<int> among, double now, ref G rng) where G : struct, IRandomNumberGenerator
    {
        var fighters = among;
        if (isOver || fighters.Count < 2) return null;
        if (turn == null || !fighters.Contains(turn.Value))
        {
            int? next = null;
            if (thrown.Count > 0)
            {
                var last = thrown[^1];
                foreach (var f in fighters) if (f != last) { next = f; break; }
            }
            turn = next ?? SwiftRandom.randomElement(fighters, ref rng);
        }
        if (!(now >= due) || turn is not int thrower) return null;
        thrown.Add(thrower);
        // The next one round answers.
        var order = fighters.OrderBy(f => f).ToList();
        var i = order.IndexOf(thrower);
        if (i < 0) i = 0;
        turn = order[(i + 1) % order.Count];
        due = now + SwiftRandom.random(SnowballFight.answer, ref rng);
        return thrower;
    }

    /// A snowball hit this snowman. True if that was the hit that breaks it.
    public bool hit(int id, IReadOnlyList<int> fighters)
    {
        if (isOver) return false;
        var n = hits.GetValueOrDefault(id) + 1;
        hits[id] = n;
        if (n < SnowballFight.hitsToBreak) return false;
        broken = id;
        var left = fighters.Where(f => f != id).ToList();
        winner = left.Count == 1 ? left[0] : null;
        return true;
    }
}
