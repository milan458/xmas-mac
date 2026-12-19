// Twin of Sources/CozyKit/SnowPile.swift
namespace CozyKit;

/// Settled snow along one horizontal edge (a window top, the Dock, the bottom of a screen), stored
/// as a height field of fixed-width cells, left to right.
///
/// Snow builds up from individual landings (small bumps at random places), is capped by a slowly
/// varying ceiling so the top stays irregular even when full, and slumps where it gets too steep.
/// The ends taper to nothing so snow does not overhang rounded window corners.
///
/// A class (the Swift is a struct): `copy()` stands in for Swift's `var other = pile`.
public sealed class SnowPile
{
    public enum ResizeAnchor
    {
        leading, trailing, stretch
    }

    public List<float> heights { get; private set; }
    public readonly float cellWidth;
    public readonly float maxHeight;
    public readonly float cornerRadius;
    /// Per-cell ceiling, 0...maxHeight: irregular profile times the corner taper, times `ceilingScale`.
    public List<float> caps { get; private set; }
    /// The profile before `ceilingScale`.
    private List<float> baseCaps = new();
    /// How deep the pile may get, as a share of its full depth (0...1). "Drift until Christmas" raises
    /// it day by day; lowering it trims the snow down to the new ceiling.
    public float ceilingScale { get; private set; } = 1;
    private SplitMix64 rng;

    /// Peak of one landing's bump, in points, and its shape over five cells.
    internal static readonly float bumpPeak = 0.3f;
    internal static readonly float[] bumpKernel = [0.3f, 0.7f, 1.0f, 0.7f, 0.3f];
    /// Angle of repose: the largest height step allowed between neighbouring cells.
    internal static readonly float maxStep = 0.45f;
    /// Share of new snow laid down evenly; the rest lands as bumps. The even part makes the strip
    /// continuous within a second or two, the bumps keep its top irregular.
    internal static readonly float evenShare = 0.5f;

    /// Swift's `init(width:cellWidth:maxHeight:cornerRadius:seed:)` with `cellWidth` left at 2.
    public SnowPile(double width, float maxHeight, float cornerRadius, ulong seed)
        : this(width, cellWidth: 2, maxHeight: maxHeight, cornerRadius: cornerRadius, seed: seed) { }

    public SnowPile(double width, float cellWidth, float maxHeight, float cornerRadius, ulong seed)
    {
        this.cellWidth = cellWidth;
        this.maxHeight = maxHeight;
        this.cornerRadius = cornerRadius;
        this.rng = new SplitMix64(seed);
        var count = SnowPile.cellCount(width, cellWidth);
        heights = Enumerable.Repeat(0f, count).ToList();
        caps = new();
        baseCaps = makeCaps(count);
        caps = new List<float>(baseCaps);
    }

    private SnowPile(SnowPile other)
    {
        heights = new List<float>(other.heights);
        cellWidth = other.cellWidth;
        maxHeight = other.maxHeight;
        cornerRadius = other.cornerRadius;
        caps = new List<float>(other.caps);
        baseCaps = new List<float>(other.baseCaps);
        ceilingScale = other.ceilingScale;
        rng = other.rng;
    }

    /// Swift's value copy: an independent pile with the same snow and the same random stream.
    public SnowPile copy() => new(this);

    public void setCeiling(float scale)
    {
        scale = Math.Min(1, Math.Max(0, scale));
        if (scale == ceilingScale) return;
        ceilingScale = scale;
        caps = baseCaps.Select(c => c * scale).ToList();
        for (int i = 0; i < heights.Count; i++) heights[i] = Math.Min(heights[i], caps[i]);
    }

    public static int cellCount(double width, float cellWidth)
        => Math.Max(1, (int)Math.Ceiling(width / (double)cellWidth));

    /// Mean height over all cells, in points.
    public float meanHeight => heights.Count == 0 ? 0 : sum(heights) / heights.Count;

    /// Match a new edge width. `anchor` says which end of the old pile stays put.
    public void resize(double toWidth, ResizeAnchor anchor)
    {
        var count = SnowPile.cellCount(toWidth, cellWidth);
        if (count == heights.Count) return;
        var old = heights;
        var @new = Enumerable.Repeat(0f, count).ToList();
        switch (anchor)
        {
            case ResizeAnchor.leading:
                for (int i = 0; i < Math.Min(count, old.Count); i++) @new[i] = old[i];
                break;
            case ResizeAnchor.trailing:
                var shift = old.Count - count;
                for (int i = 0; i < count; i++)
                    if (i + shift >= 0 && i + shift < old.Count) @new[i] = old[i + shift];
                break;
            case ResizeAnchor.stretch:
                for (int i = 0; i < count; i++)
                {
                    var source = (int)((float)i * (float)old.Count / (float)count);
                    @new[i] = old[Math.Min(old.Count - 1, source)];
                }
                break;
        }
        baseCaps = makeCaps(count);
        caps = baseCaps.Select(c => c * ceilingScale).ToList();
        heights = @new.Zip(caps, (h, c) => Math.Min(h, c)).ToList();
    }

    /// Let snow land on the visible cells for `dt` seconds. `rate` is the mean height gained per
    /// second while the pile is empty, in points; growth slows as each cell nears its ceiling.
    public void accumulate(float dt, float rate, IReadOnlyList<HalfOpenRange<int>> visible)
    {
        var visibleCells = 0;
        foreach (var r in visible) visibleCells += r.count;
        if (!(dt > 0 && rate > 0 && visibleCells > 0)) return;

        var even = rate * dt * SnowPile.evenShare;
        foreach (var segment in visible)
        {
            for (int i = segment.lowerBound; i < segment.upperBound; i++)
            {
                if (!(caps[i] > 0)) continue;
                heights[i] = Math.Min(caps[i], heights[i] + even * Math.Max(0, 1 - heights[i] / caps[i]));
            }
        }

        var bumpVolume = SnowPile.bumpPeak * sum(SnowPile.bumpKernel);
        var expected = rate * dt * (1 - SnowPile.evenShare) * (float)visibleCells / bumpVolume;
        var landings = (int)expected;
        if (SwiftRandom.random(R.halfOpen(0f, 1f), ref rng) < expected - (float)landings) landings += 1;

        var half = SnowPile.bumpKernel.Length / 2;
        for (int n = 0; n < landings; n++)
        {
            // Pick a visible cell uniformly across all visible segments.
            var pick = SwiftRandom.random(R.halfOpen(0, visibleCells), ref rng);
            var centre = 0;
            foreach (var segment in visible)
            {
                if (pick < segment.count) { centre = segment.lowerBound + pick; break; }
                pick -= segment.count;
            }
            for (int k = 0; k < SnowPile.bumpKernel.Length; k++)
            {
                var weight = SnowPile.bumpKernel[k];
                var i = centre + k - half;
                if (!(i >= 0 && i < heights.Count && caps[i] > 0)) continue;
                var room = Math.Max(0, 1 - heights[i] / caps[i]);
                heights[i] = Math.Min(caps[i], heights[i] + SnowPile.bumpPeak * weight * room);
            }
        }
        relax();
    }

    /// Remove snow uniformly (melting, or knocked off), in points.
    public void remove(float amount)
    {
        for (int i = 0; i < heights.Count; i++) heights[i] = Math.Max(0, heights[i] - amount);
    }

    /// Melt a hollow around `cell`: `amount` points at the centre, easing to nothing at `radius` cells.
    public void melt(int around, int radius, float amount)
    {
        var cell = around;
        if (!(radius > 0 && heights.Count > 0)) return;
        int lower = Math.Max(0, cell - radius), upper = Math.Min(heights.Count - 1, cell + radius);
        if (!(lower <= upper)) return;
        for (int i = lower; i <= upper; i++)
        {
            var t = (float)Math.Abs(i - cell) / (float)radius;
            var falloff = 0.5f + 0.5f * MathF.Cos(t * SwiftMath.floatPi);
            heights[i] = Math.Max(0, heights[i] - amount * falloff);
        }
    }

    /// Takes `fraction` of the snow in cells `range` (a rolling snowball) and returns the heights removed, summed.
    public float take(HalfOpenRange<int> range, float fraction)
    {
        int lower = Math.Max(0, range.lowerBound), upper = Math.Min(heights.Count, range.upperBound);
        if (!(lower < upper)) return 0;
        float taken = 0;
        for (int i = lower; i < upper; i++)
        {
            var amount = heights[i] * fraction;
            heights[i] -= amount;
            taken += amount;
        }
        return taken;
    }

    public void clear()
    {
        for (int i = 0; i < heights.Count; i++) heights[i] = 0;
    }

    /// A lump of snow taken off the pile.
    /// `centre`: in cells from the left end (fractional). `volume`: cross-section area in square points
    /// (height times width).
    public record struct Clump(float centre, float volume, float meanHeight);

    /// Knocks snow off as clumps of 2 to 4 cells. Each clump is taken with probability `fraction`
    /// (1 takes everything in `segments`). Clumps too small to see are dropped silently.
    public List<Clump> takeClumps(IReadOnlyList<HalfOpenRange<int>> from, float fraction)
    {
        var clumps = new List<Clump>();
        foreach (var segment in from)
        {
            var i = segment.lowerBound;
            while (i < segment.upperBound)
            {
                var size = Math.Min(SwiftRandom.random(R.closed(2, 4), ref rng), segment.upperBound - i);
                var take = fraction >= 1 || SwiftRandom.random(R.halfOpen(0f, 1f), ref rng) < fraction;
                if (take)
                {
                    float sum = 0;
                    for (int c = i; c < i + size; c++) { sum += heights[c]; heights[c] = 0; }
                    var volume = sum * cellWidth;
                    if (volume >= 0.6f)
                        clumps.Add(new Clump(centre: (float)i + (float)size / 2, volume: volume, meanHeight: sum / (float)size));
                }
                i += size;
            }
        }
        if (fraction < 1) relax();
        return clumps;
    }

    /// Takes up to `depth` points off the top of cells `range` (the pointer kicking the drift), as
    /// clumps of 2 to 4 cells. Clumps too small to see are dropped silently.
    public List<Clump> skim(HalfOpenRange<int> range, float depth)
    {
        int lower = Math.Max(0, range.lowerBound), upper = Math.Min(heights.Count, range.upperBound);
        if (!(lower < upper && depth > 0)) return new();
        var clumps = new List<Clump>();
        var i = lower;
        while (i < upper)
        {
            var size = Math.Min(SwiftRandom.random(R.closed(2, 4), ref rng), upper - i);
            float sum = 0;
            for (int c = i; c < i + size; c++)
            {
                var taken = Math.Min(heights[c], depth);
                heights[c] -= taken;
                sum += taken;
            }
            var volume = sum * cellWidth;
            if (volume >= 0.6f)
                clumps.Add(new Clump(centre: (float)i + (float)size / 2, volume: volume, meanHeight: sum / (float)size));
            i += size;
        }
        relax();
        return clumps;
    }

    /// Adds a landed clump's snow around `cell`, up to the ceiling there.
    public void deposit(int at, float volume)
    {
        var cell = at;
        float[] weights = [0.25f, 0.5f, 1, 0.5f, 0.25f];
        var total = sum(weights);
        var dh = volume / cellWidth / total;
        for (int k = 0; k < weights.Length; k++)
        {
            var i = cell + k - weights.Length / 2;
            if (!(i >= 0 && i < heights.Count)) continue;
            heights[i] = Math.Min(caps[i], heights[i] + dh * weights[k]);
        }
        relax();
    }

    /// Whether a clump landing on `cell` has room to stay (otherwise it slides off and keeps falling).
    public bool hasRoom(int at) => at >= 0 && at < heights.Count && heights[at] < caps[at] - 0.3f;

    /// Slump wherever neighbouring cells differ by more than the angle of repose.
    private void relax()
    {
        if (!(heights.Count > 1)) return;
        for (int pass = 0; pass < 2; pass++)
        {
            var forward = pass == 0;
            var i = forward ? 0 : heights.Count - 2;
            while (forward ? i < heights.Count - 1 : i >= 0)
            {
                var diff = heights[i] - heights[i + 1];
                if (Math.Abs(diff) > SnowPile.maxStep)
                {
                    var move = (Math.Abs(diff) - SnowPile.maxStep) / 2 * (diff > 0 ? 1 : -1);
                    heights[i] -= move;
                    heights[i + 1] += move;
                }
                i += forward ? 1 : -1;
            }
        }
        for (int i = 0; i < heights.Count; i++) heights[i] = Math.Min(heights[i], caps[i]);
    }

    private List<float> makeCaps(int count)
    {
        // Smooth noise between 0.7 and 1.0: random knots, cosine-interpolated. Deeper piles get
        // wider waves, so a deep drift rolls gently instead of looking spiky.
        var spacing = Math.Max(8, (int)(maxHeight * 1.5f / cellWidth).rounded());
        var knots = new List<float>();
        for (int n = 0; n <= count / spacing + 1; n++) knots.Add(SwiftRandom.random(R.closed(0.7f, 1.0f), ref rng));
        var width = (float)count * cellWidth;
        var result = new List<float>(count);
        for (int i = 0; i < count; i++)
        {
            var k = i / spacing;
            var t = (float)(i % spacing) / (float)spacing;
            var s = (1 - MathF.Cos(t * SwiftMath.floatPi)) / 2;
            var noise = knots[k] * (1 - s) + knots[k + 1] * s;
            var centre = ((float)i + 0.5f) * cellWidth;
            var fromEnd = Math.Min(centre, width - centre);
            result.Add(maxHeight * noise * SnowPile.taper(fromEnd, radius: cornerRadius));
        }
        return result;
    }

    internal static float taper(float distance, float radius)
    {
        if (!(radius > 0)) return 1;
        float start = radius * 0.25f;
        var t = Math.Min(Math.Max((distance - start) / (radius - start), 0), 1);
        return t * t * (3 - 2 * t);
    }

    // Swift's `reduce(0, +)` on Floats: added in order, in Float (LINQ's Sum adds Floats in double).
    private static float sum(IEnumerable<float> values)
    {
        float total = 0;
        foreach (var v in values) total += v;
        return total;
    }
}

/// `Range<Int>.count`, which Swift has built in.
public static class HalfOpenRangeIntExtensions
{
    extension(HalfOpenRange<int> r)
    {
        public int count => Math.Max(0, r.upperBound - r.lowerBound);
    }
}
