// Twin of Sources/CozyKit/Effects.swift
namespace CozyKit;

/// The bury-and-dig-out sequence (docs/PLAN.md, section 3), as a pure function of time.
/// Snow rises from the bottom to a full whiteout, then a big plough clears horizontal bands out of
/// order and back and forth, leaving thin strips between bands that go last.
public readonly struct BuryTimeline
{
    public const double riseDuration = 3;
    public const double whiteoutDuration = 2.5;
    public const double bandDuration = 2;
    /// Bands from the top: middle first (right to left), then top (left to right), then bottom (right to left).
    public static readonly IReadOnlyList<(int band, bool rightToLeft)> bandOrder = new List<(int, bool)> { (1, true), (0, false), (2, true) };
    public const double stripFade = 1;
    public static double duration => riseDuration + whiteoutDuration + bandDuration * bandOrder.Count + stripFade;

    public abstract record Phase
    {
        private Phase() { }

        public sealed record Rising(double progress) : Phase;
        public sealed record Whiteout : Phase;
        public sealed record Clearing : Phase;
        public sealed record Strips(double fade) : Phase;
        public sealed record Done : Phase;

        public static Phase rising(double progress) => new Rising(progress);
        public static readonly Phase whiteout = new Whiteout();
        public static readonly Phase clearing = new Clearing();
        public static Phase strips(double fade) => new Strips(fade);
        public static readonly Phase done = new Done();
    }

    public BuryTimeline() { }

    public Phase phase(double at)
    {
        if (at < riseDuration) return Phase.rising(Math.Max(0, at) / riseDuration);
        var afterRise = at - riseDuration;
        if (afterRise < whiteoutDuration) return Phase.whiteout;
        var clearing = afterRise - whiteoutDuration;
        var clearTime = bandDuration * bandOrder.Count;
        if (clearing < clearTime) return Phase.clearing;
        var strips = clearing - clearTime;
        if (strips < stripFade) return Phase.strips(strips / stripFade);
        return Phase.done;
    }

    /// How much of band `band` (0 = top) has been cleared at time `at`, 0...1, and its direction.
    public (double progress, bool rightToLeft) bandProgress(int band, double at)
    {
        var order = -1;
        for (int i = 0; i < bandOrder.Count; i++) if (bandOrder[i].band == band) { order = i; break; }
        if (order < 0) return (0, false);
        var start = riseDuration + whiteoutDuration + bandDuration * order;
        var p = Math.Min(1, Math.Max(0, (at - start) / bandDuration));
        // Ease in and out: the plough starts and stops smoothly.
        return (p * p * (3 - 2 * p), bandOrder[order].rightToLeft);
    }

    /// The covered part of a band of width `width`, as an x-range, given its clearing progress.
    public static ClosedRange<double>? coveredRange(double width, double progress, bool rightToLeft)
    {
        if (!(progress < 1)) return null;
        if (rightToLeft) return R.closed(0.0, width * (1 - progress));
        return R.closed(width * progress, width);
    }
}

/// Where frost has been scraped off, at a quarter of the screen's point resolution.
/// 255 is full frost, 0 is clear glass. Brushes are soft so scraped edges are smooth.
public sealed class FrostMask
{
    public readonly int width;
    public readonly int height;
    /// Points per mask cell.
    public readonly double cellSize;
    public byte[] values { get; private set; }
    public bool dirty { get; private set; } = true;

    public FrostMask(Double2 screenSize, double cellSize = 4)
    {
        this.cellSize = cellSize;
        width = Math.Max(1, (int)Math.Ceiling(screenSize.x / cellSize));
        height = Math.Max(1, (int)Math.Ceiling(screenSize.y / cellSize));
        values = Enumerable.Repeat((byte)255, width * height).ToArray();
    }

    /// A copy, as Swift's value semantics give with `var copy = mask`.
    public FrostMask copy()
    {
        var c = (FrostMask)MemberwiseClone();
        c.values = (byte[])values.Clone();
        return c;
    }

    /// Scrape along a segment between two points (screen-local points, y up, row 0 at the top).
    public void scrape(Double2 from, Double2 to, double radius)
    {
        var a = from;
        var b = to;
        var length = Math.Sqrt(((b - a) * (b - a)).sum());
        var steps = Math.Max(1, (int)(length / (radius * 0.3)));
        for (int i = 0; i <= steps; i++)
        {
            var p = a + (b - a) * ((double)i / steps);
            stamp(p, radius);
        }
    }

    public void markClean() { dirty = false; }

    /// Fraction of the screen still frosted, 0...1.
    public double coverage
    {
        get
        {
            long sum = 0;
            foreach (var v in values) sum += v;
            return (double)sum / (values.Length * 255.0);
        }
    }

    private void stamp(Double2 p, double radius)
    {
        var cx = p.x / cellSize;
        var cy = height - p.y / cellSize;
        var r = radius / cellSize;
        int x0 = Math.Max(0, (int)(cx - r - 1)), x1 = Math.Min(width - 1, (int)(cx + r + 1));
        int y0 = Math.Max(0, (int)(cy - r - 1)), y1 = Math.Min(height - 1, (int)(cy + r + 1));
        if (!(x0 <= x1 && y0 <= y1)) return;
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                double dx = x + 0.5 - cx, dy = y + 0.5 - cy;
                var d = Math.Sqrt(dx * dx + dy * dy) / r;
                if (!(d < 1)) continue;
                // Soft brush: full strength in the middle, feathered over the outer 40%.
                var strength = d < 0.6 ? 1 : 1 - (d - 0.6) / 0.4;
                var i = y * width + x;
                var remaining = values[i] * (1 - strength);
                values[i] = (byte)Math.Max(0, Math.Min(255, remaining));
            }
        }
        dirty = true;
    }
}
