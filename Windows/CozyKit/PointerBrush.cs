// Twin of Sources/CozyKit/PointerBrush.swift
namespace CozyKit;

/// The pointer playing with settled snow (Settings > Play with the pointer): brushing through the
/// snow on a window top or the Dock knocks it off, and a quick sweep through the drift at the bottom
/// kicks some of it up. Pure geometry; the app's SettledSnow takes the snow off and drops it.
public static class PointerBrush
{
    /// Half the width of snow the pointer knocks off a window top or the Dock, points.
    public static readonly double reach = 10;
    /// The band over an edge that counts as touching its snow: from this far below the edge…
    public static readonly double below = 4;
    /// …to this far above the top of the snow.
    public static readonly double above = 10;
    /// A sweep through the drift faster than this (points per second) kicks snow up.
    public static readonly double kickSpeed = 300;
    /// Half the width of drift a sweep kicks, points.
    public static readonly double kickReach = 14;
    /// Points taken off the top of the drift where it is kicked, each frame.
    public static readonly float kickDepth = 5;

    /// The x range of the pointer's move from `a` to `b` that passes through the horizontal band
    /// `minY...maxY`, or nil if the move misses it.
    public static ClosedRange<double>? span(Double2 from, Double2 to, double minY, double maxY)
    {
        Double2 a = from, b = to;
        double t0 = 0.0, t1 = 1.0;
        var dy = b.y - a.y;
        if (Math.Abs(dy) < 1e-9)
        {
            if (!(a.y >= minY && a.y <= maxY)) return null;
        }
        else
        {
            double ta = (minY - a.y) / dy, tb = (maxY - a.y) / dy;
            if (ta > tb) (ta, tb) = (tb, ta);
            t0 = Math.Max(t0, ta);
            t1 = Math.Min(t1, tb);
            if (!(t0 <= t1)) return null;
        }
        double x0 = a.x + (b.x - a.x) * t0, x1 = a.x + (b.x - a.x) * t1;
        return R.closed(Math.Min(x0, x1), Math.Max(x0, x1));
    }

    /// The visible cells of an edge whose snow the pointer's move from `a` to `b` knocks off: those
    /// within `reach` of where the move passes through the snow. `snowHeight` is the most snow the
    /// edge holds.
    public static List<HalfOpenRange<int>> cells(Double2 from, Double2 to, double edgeMinX, double edgeY,
                                                 double cellWidth, int cellCount, double snowHeight,
                                                 IReadOnlyList<HalfOpenRange<int>> visible)
    {
        if (!(cellWidth > 0)
            || span(from, to, minY: edgeY - below, maxY: edgeY + snowHeight + above) is not { } span_) return new();
        var lower = Math.Max(0, (int)Math.Floor((span_.lowerBound - reach - edgeMinX) / cellWidth));
        var upper = Math.Min(cellCount, (int)Math.Ceiling((span_.upperBound + reach - edgeMinX) / cellWidth));
        if (!(lower < upper)) return new();
        var result = new List<HalfOpenRange<int>>();
        foreach (var run in visible)
        {
            int l = Math.Max(run.lowerBound, lower), u = Math.Min(run.upperBound, upper);
            if (l < u) result.Add(R.halfOpen(l, u));
        }
        return result;
    }

    /// The visible cells of the drift a sweep at `pointer` kicks: within `kickReach` of it, where the
    /// pointer is down in the snow.
    public static List<HalfOpenRange<int>> kickCells(Double2 pointer, double edgeMinX, double edgeY, double cellWidth,
                                                     IReadOnlyList<float> heights, IReadOnlyList<HalfOpenRange<int>> visible)
    {
        if (!(cellWidth > 0)) return new();
        var lower = Math.Max(0, (int)Math.Floor((pointer.x - kickReach - edgeMinX) / cellWidth));
        var upper = Math.Min(heights.Count, (int)Math.Ceiling((pointer.x + kickReach - edgeMinX) / cellWidth));
        if (!(lower < upper)) return new();
        var runs = new List<HalfOpenRange<int>>();
        int? start = null;
        for (int i = lower; i < upper; i++)
        {
            var inside = heights[i] > 1 && pointer.y <= edgeY + (double)heights[i] + 2
                && visible.Any(r => r.contains(i));
            if (inside)
            {
                if (start == null) start = i;
            }
            else if (start is { } s)
            {
                runs.Add(R.halfOpen(s, i));
                start = null;
            }
        }
        if (start is { } s2) runs.Add(R.halfOpen(s2, upper));
        return runs;
    }
}
