// Twin of Sources/CozyKit/EdgeVisibility.swift
namespace CozyKit;

/// Which parts of a pile's edge are not hidden by windows in front of it.
/// Coordinates are global, y up (Cocoa): the pile sits on `edgeY` and grows upward.
public static class EdgeVisibility
{
    /// - Parameters:
    ///   - occluders: frames of everything in front of the edge's owner.
    ///   - bandHeight: how far above the edge the pile can reach; an occluder overlapping that band hides the pile.
    /// - Returns: runs of visible cells, in order.
    public static List<HalfOpenRange<int>> visibleCells(double edgeMinX, double edgeY, int cellCount, double cellWidth,
                                                        double bandHeight, IEnumerable<Rect> occluders)
    {
        if (!(cellCount > 0)) return new();
        var visible = Enumerable.Repeat(true, cellCount).ToArray();
        foreach (var rect in occluders)
        {
            if (!(rect.maxY >= edgeY && rect.minY <= edgeY + bandHeight)) continue;
            // Cells whose centre lies inside the occluder's x-range are hidden.
            var first = (int)Math.Ceiling((rect.minX - edgeMinX) / cellWidth - 0.5);
            var last = (int)Math.Floor((rect.maxX - edgeMinX) / cellWidth - 0.5);
            var lo = Math.Max(0, first);
            var hi = Math.Min(cellCount - 1, last);
            if (lo <= hi) for (int i = lo; i <= hi; i++) visible[i] = false;
        }
        var runs = new List<HalfOpenRange<int>>();
        int? start = null;
        for (int i = 0; i < cellCount; i++)
        {
            if (visible[i])
            {
                if (start == null) start = i;
            }
            else if (start is { } s)
            {
                runs.Add(R.halfOpen(s, i));
                start = null;
            }
        }
        if (start is { } s2) runs.Add(R.halfOpen(s2, cellCount));
        return runs;
    }
}
