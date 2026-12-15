import Foundation

/// The pointer playing with settled snow (Settings > Play with the pointer): brushing through the
/// snow on a window top or the Dock knocks it off, and a quick sweep through the drift at the bottom
/// kicks some of it up. Pure geometry; the app's SettledSnow takes the snow off and drops it.
public enum PointerBrush {
    /// Half the width of snow the pointer knocks off a window top or the Dock, points.
    public static let reach: Double = 10
    /// The band over an edge that counts as touching its snow: from this far below the edge…
    public static let below: Double = 4
    /// …to this far above the top of the snow.
    public static let above: Double = 10
    /// A sweep through the drift faster than this (points per second) kicks snow up.
    public static let kickSpeed: Double = 300
    /// Half the width of drift a sweep kicks, points.
    public static let kickReach: Double = 14
    /// Points taken off the top of the drift where it is kicked, each frame.
    public static let kickDepth: Float = 5

    /// The x range of the pointer's move from `a` to `b` that passes through the horizontal band
    /// `minY...maxY`, or nil if the move misses it.
    public static func span(from a: SIMD2<Double>, to b: SIMD2<Double>, minY: Double, maxY: Double) -> ClosedRange<Double>? {
        var t0 = 0.0, t1 = 1.0
        let dy = b.y - a.y
        if abs(dy) < 1e-9 {
            guard a.y >= minY, a.y <= maxY else { return nil }
        } else {
            var ta = (minY - a.y) / dy, tb = (maxY - a.y) / dy
            if ta > tb { swap(&ta, &tb) }
            t0 = max(t0, ta)
            t1 = min(t1, tb)
            guard t0 <= t1 else { return nil }
        }
        let x0 = a.x + (b.x - a.x) * t0, x1 = a.x + (b.x - a.x) * t1
        return min(x0, x1)...max(x0, x1)
    }

    /// The visible cells of an edge whose snow the pointer's move from `a` to `b` knocks off: those
    /// within `reach` of where the move passes through the snow. `snowHeight` is the most snow the
    /// edge holds.
    public static func cells(from a: SIMD2<Double>, to b: SIMD2<Double>, edgeMinX: Double, edgeY: Double,
                             cellWidth: Double, cellCount: Int, snowHeight: Double,
                             visible: [Range<Int>]) -> [Range<Int>] {
        guard cellWidth > 0,
              let span = span(from: a, to: b, minY: edgeY - below, maxY: edgeY + snowHeight + above) else { return [] }
        let lower = max(0, Int(((span.lowerBound - reach - edgeMinX) / cellWidth).rounded(.down)))
        let upper = min(cellCount, Int(((span.upperBound + reach - edgeMinX) / cellWidth).rounded(.up)))
        guard lower < upper else { return [] }
        return visible.compactMap { run in
            let l = max(run.lowerBound, lower), u = min(run.upperBound, upper)
            return l < u ? l..<u : nil
        }
    }

    /// The visible cells of the drift a sweep at `pointer` kicks: within `kickReach` of it, where the
    /// pointer is down in the snow.
    public static func kickCells(pointer: SIMD2<Double>, edgeMinX: Double, edgeY: Double, cellWidth: Double,
                                 heights: [Float], visible: [Range<Int>]) -> [Range<Int>] {
        guard cellWidth > 0 else { return [] }
        let lower = max(0, Int(((pointer.x - kickReach - edgeMinX) / cellWidth).rounded(.down)))
        let upper = min(heights.count, Int(((pointer.x + kickReach - edgeMinX) / cellWidth).rounded(.up)))
        guard lower < upper else { return [] }
        var runs: [Range<Int>] = []
        var start: Int?
        for i in lower..<upper {
            let inside = heights[i] > 1 && pointer.y <= edgeY + Double(heights[i]) + 2
                && visible.contains { $0.contains(i) }
            if inside {
                if start == nil { start = i }
            } else if let s = start {
                runs.append(s..<i)
                start = nil
            }
        }
        if let s = start { runs.append(s..<upper) }
        return runs
    }
}
