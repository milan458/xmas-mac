// Twin of Sources/CozyKit/Ornaments.swift
using System.Runtime.InteropServices;
using System.Text.Json;

namespace CozyKit;

/// A Christmas ornament the user has put out: hanging on the tree, or anywhere else on the screen.
/// `hook` is where its thread hangs from: on the tree, a point in the tree picture (fractions, x across
/// from the left, y up from the bottom of the picture), so it moves, leans and falls with the tree;
/// anywhere else, a global point (y up), where it stays.
public record struct Ornament
{
    public enum Kind
    {
        baubleRed, baubleGold, baubleBlue, baubleGreen, star, bell, candycane, pinecone, gingerbread, robin,
        icicle, snowflake, heart, present,
    }

    public int id;
    public Kind kind;
    public bool onTree;
    public Double2 hook;
    /// How far it swings from hanging straight down (radians, positive to the left), and how fast.
    public double swing = 0.0;
    public double spin = 0.0;

    public Ornament(int id, Kind kind, bool onTree, Double2 hook)
    {
        this.id = id;
        this.kind = kind;
        this.onTree = onTree;
        this.hook = hook;
    }

    /// The star goes on the tip of the tree and stands up instead of hanging.
    public bool isTopper => kind == Kind.star;
}

public static class OrnamentKindExtensions
{
    private static readonly Ornament.Kind[] all = Enum.GetValues<Ornament.Kind>();

    extension(Ornament.Kind kind)
    {
        public string rawValue => kind switch
        {
            Ornament.Kind.baubleRed => "bauble_red",
            Ornament.Kind.baubleGold => "bauble_gold",
            Ornament.Kind.baubleBlue => "bauble_blue",
            Ornament.Kind.baubleGreen => "bauble_green",
            _ => kind.ToString(),
        };

        /// The picture's name in the bundle.
        public string file => "orn_" + kind.rawValue;
    }

    extension(Ornament.Kind)
    {
        /// `CaseIterable`, in declaration order.
        public static IReadOnlyList<Ornament.Kind> allCases => all;
    }

    /// `Ornament.Kind(rawValue:)`: nil for unknown text.
    public static Ornament.Kind? from(string rawValue)
    {
        foreach (var k in all) if (k.rawValue == rawValue) return k;
        return null;
    }
}

/// The new tree's branches, as half-widths of the foliage across the picture (fractions of its width)
/// every twentieth of its height, measured from `tree.png`. An ornament dropped inside them hangs
/// on the tree.
public static class TreeShape
{
    internal static readonly double[] halfWidths = [0, 0, 0, 0, 0.31, 0.48, 0.42, 0.39, 0.36, 0.38, 0.32, 0.29, 0.28,
                                                    0.22, 0.19, 0.19, 0.13, 0.09, 0.055, 0.03, 0];
    /// Where the star sits: the tip of the tree.
    public static readonly Double2 tip = new(0.5, 0.965);

    /// True if `point` (fractions of the picture, y up) is on the branches.
    public static bool covers(Double2 point)
    {
        if (!(point.y >= 0 && point.y <= 1)) return false;
        var f = point.y * 20;
        var i = Math.Min(19, (int)f);
        var t = f - i;
        var half = halfWidths[i] * (1 - t) + halfWidths[i + 1] * t;
        return half > 0.01 && Math.Abs(point.x - 0.5) <= half + 0.02;
    }
}

/// The ornaments on the desktop: put out from the box, carried with the pointer, dropped on the tree
/// or anywhere, swinging as they move. Saved between launches as JSON (`encoded`).
public sealed class OrnamentBox
{
    public List<Ornament> ornaments { get; private set; } = new();
    private int nextID = 1;

    public OrnamentBox() { }

    /// Swift's value copy (`var copy = box`).
    public OrnamentBox copy() => new() { ornaments = new List<Ornament>(ornaments), nextID = nextID };

    // The saved form: Swift's Codable keys (`id`, `kind`, `onTree`, `hook`), the kind as its raw value
    // and the hook as `[x, y]`, as Swift encodes a SIMD2.
    private sealed record Saved(int id, string kind, bool onTree, double[] hook);

    /// Swift's failable `init?(encoded:)`: nil if the data isn't a saved box.
    public static OrnamentBox? decode(byte[] encoded)
    {
        try
        {
            var saved = JsonSerializer.Deserialize<List<Saved>>(encoded);
            if (saved == null) return null;
            var list = new List<Ornament>();
            foreach (var s in saved)
            {
                if (s == null || s.kind == null || s.hook is not { Length: 2 }) return null;
                if (OrnamentKindExtensions.from(s.kind) is not { } kind) return null;
                list.Add(new Ornament(s.id, kind, s.onTree, new Double2(s.hook[0], s.hook[1])));
            }
            return new OrnamentBox { ornaments = list, nextID = (list.Count > 0 ? list.Max(o => o.id) : 0) + 1 };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public byte[] encoded =>
        JsonSerializer.SerializeToUtf8Bytes(ornaments.Select(o => new Saved(o.id, o.kind.rawValue, o.onTree, [o.hook.x, o.hook.y])).ToList());

    public bool isEmpty => ornaments.Count == 0;

    /// Puts out one of each kind not already out, in a row of free ornaments from `start` going
    /// right, `spacing` apart. Returns how many were added.
    public int openBox(Double2 start, double spacing)
    {
        var @out = ornaments.Select(o => o.kind).ToHashSet();
        var x = start.x;
        var added = 0;
        foreach (var kind in Ornament.Kind.allCases)
        {
            if (@out.Contains(kind)) continue;
            ornaments.Add(new Ornament(nextID, kind, false, new Double2(x, start.y)));
            nextID += 1;
            x += spacing;
            added += 1;
        }
        return added;
    }

    /// Hangs one of each kind on the tree, spread over the branches, and the star on top.
    public void decorateTree<G>(ref G @using) where G : struct, IRandomNumberGenerator
    {
        ornaments.RemoveAll(o => o.onTree);
        var placed = new List<Double2>();
        foreach (var kind in Ornament.Kind.allCases)
        {
            if (kind == Ornament.Kind.star)
            {
                ornaments.RemoveAll(o => o.kind == Ornament.Kind.star);
                ornaments.Add(new Ornament(nextID, kind, true, TreeShape.tip));
                nextID += 1;
                continue;
            }
            // A spot on the branches, not too close to the others.
            Double2 best = new(0.5, 0.5);
            var bestGap = -1.0;
            for (int n = 0; n < 24; n++)
            {
                var y = SwiftRandom.random(R.closed(0.28, 0.8), ref @using);
                var x = 0.5 + SwiftRandom.random(R.closed(-1.0, 1.0), ref @using) * 0.8 * (TreeShape.halfWidths[(int)(y * 20)]);
                var p = new Double2(x, y);
                if (!TreeShape.covers(p)) continue;
                var gap = placed.Count > 0 ? placed.Select(q => OrnamentBox.distance(q, p)).Min() : 1;
                if (gap > bestGap) { best = p; bestGap = gap; }
            }
            placed.Add(best);
            ornaments.RemoveAll(o => o.kind == kind && !o.onTree);
            ornaments.Add(new Ornament(nextID, kind, true, best));
            nextID += 1;
        }
    }

    public void removeAll() => ornaments.Clear();

    /// The most that can be out at once; taking another from the toolbar puts the oldest away.
    public const int limit = 120;

    /// A new ornament of `kind`, free at `global` (taken from the toolbar). Returns its id.
    public int add(Ornament.Kind kind, Double2 at)
    {
        if (ornaments.Count >= OrnamentBox.limit) ornaments.RemoveRange(0, ornaments.Count - OrnamentBox.limit + 1);
        var id = nextID;
        nextID += 1;
        ornaments.Add(new Ornament(id, kind, false, at));
        return id;
    }

    /// Takes one away (the yeti made off with it).
    public void remove(int id) => ornaments.RemoveAll(o => o.id == id);

    internal static double distance(Double2 a, Double2 b)
    {
        var d = (a - b) * new Double2(1, 1.2);
        return Math.Sqrt(d.x * d.x + d.y * d.y);
    }

    public Ornament? ornament(int id)
    {
        foreach (var o in ornaments) if (o.id == id) return o;
        return null;
    }

    /// Lets go of a carried ornament. `treePoint` is where its hook is in the tree picture (nil if the
    /// tree is not out or not standing); it hangs on the tree if that is on the branches, otherwise
    /// it stays at `global`.
    public void drop(int id, Double2 global, Double2? treePoint)
    {
        var i = ornaments.FindIndex(o => o.id == id);
        if (i < 0) return;
        ref var o = ref CollectionsMarshal.AsSpan(ornaments)[i];
        if (treePoint is { } p)
        {
            if (o.isTopper && OrnamentBox.distance(p, TreeShape.tip) < 0.16)
            {
                o.onTree = true;
                o.hook = TreeShape.tip;
                return;
            }
            if (!o.isTopper && TreeShape.covers(p))
            {
                o.onTree = true;
                o.hook = p;
                return;
            }
        }
        o.onTree = false;
        o.hook = global;
    }

    /// Moves a carried ornament (free while carried) and kicks its swing with the pointer's motion.
    public void carry(int id, Double2 to, Double2 velocity)
    {
        var i = ornaments.FindIndex(o => o.id == id);
        if (i < 0) return;
        ref var o = ref CollectionsMarshal.AsSpan(ornaments)[i];
        o.onTree = false;
        o.hook = to;
        o.spin += Math.Min(Math.Max(velocity.x * 0.004, -3), 3);
    }

    /// Swings every ornament back towards hanging straight down; `push` gives a sideways kick (radians a
    /// second) to the ones on the tree, from the tree rocking.
    public void step(double dt, double treePush)
    {
        var span = CollectionsMarshal.AsSpan(ornaments);
        for (int i = 0; i < span.Length; i++)
        {
            ref var o = ref span[i];
            if (o.onTree) o.spin += treePush;
            o.spin += (-38 * o.swing - 2.2 * o.spin) * dt;
            o.swing += o.spin * dt;
            o.swing = Math.Min(Math.Max(o.swing, -1.2), 1.2);
        }
    }
}
