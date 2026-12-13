#if canImport(CoreGraphics)
import CoreGraphics
#endif
import Foundation

/// Which parts of a pile's edge are not hidden by windows in front of it.
/// Coordinates are global, y up (Cocoa): the pile sits on `edgeY` and grows upward.
public enum EdgeVisibility {
    /// - Parameters:
    ///   - occluders: frames of everything in front of the edge's owner.
    ///   - bandHeight: how far above the edge the pile can reach; an occluder overlapping that band hides the pile.
    /// - Returns: runs of visible cells, in order.
    public static func visibleCells(edgeMinX: Double, edgeY: Double, cellCount: Int, cellWidth: Double,
                                    bandHeight: Double, occluders: [CGRect]) -> [Range<Int>] {
        guard cellCount > 0 else { return [] }
        var visible = Array(repeating: true, count: cellCount)
        for rect in occluders where rect.maxY >= edgeY && rect.minY <= edgeY + bandHeight {
            // Cells whose centre lies inside the occluder's x-range are hidden.
            let first = Int(((Double(rect.minX) - edgeMinX) / cellWidth - 0.5).rounded(.up))
            let last = Int(((Double(rect.maxX) - edgeMinX) / cellWidth - 0.5).rounded(.down))
            let lo = max(0, first)
            let hi = min(cellCount - 1, last)
            if lo <= hi { for i in lo...hi { visible[i] = false } }
        }
        var runs: [Range<Int>] = []
        var start: Int?
        for i in 0..<cellCount {
            if visible[i] {
                if start == nil { start = i }
            } else if let s = start {
                runs.append(s..<i)
                start = nil
            }
        }
        if let s = start { runs.append(s..<cellCount) }
        return runs
    }
}
