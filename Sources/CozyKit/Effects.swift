import Foundation

/// The bury-and-dig-out sequence (docs/PLAN.md, section 3), as a pure function of time.
/// Snow rises from the bottom to a full whiteout, then a big plough clears horizontal bands out of
/// order and back and forth, leaving thin strips between bands that go last.
public struct BuryTimeline {
    public static let riseDuration: Double = 3
    public static let whiteoutDuration: Double = 2.5
    public static let bandDuration: Double = 2
    /// Bands from the top: middle first (right to left), then top (left to right), then bottom (right to left).
    public static let bandOrder: [(band: Int, rightToLeft: Bool)] = [(1, true), (0, false), (2, true)]
    public static let stripFade: Double = 1
    public static var duration: Double {
        riseDuration + whiteoutDuration + bandDuration * Double(bandOrder.count) + stripFade
    }

    public enum Phase: Equatable {
        case rising(progress: Double)
        case whiteout
        case clearing
        case strips(fade: Double)
        case done
    }

    public init() {}

    public func phase(at t: Double) -> Phase {
        if t < Self.riseDuration { return .rising(progress: max(0, t) / Self.riseDuration) }
        let afterRise = t - Self.riseDuration
        if afterRise < Self.whiteoutDuration { return .whiteout }
        let clearing = afterRise - Self.whiteoutDuration
        let clearTime = Self.bandDuration * Double(Self.bandOrder.count)
        if clearing < clearTime { return .clearing }
        let strips = clearing - clearTime
        if strips < Self.stripFade { return .strips(fade: strips / Self.stripFade) }
        return .done
    }

    /// How much of band `band` (0 = top) has been cleared at time `t`, 0...1, and its direction.
    public func bandProgress(_ band: Int, at t: Double) -> (progress: Double, rightToLeft: Bool) {
        guard let order = Self.bandOrder.firstIndex(where: { $0.band == band }) else { return (0, false) }
        let start = Self.riseDuration + Self.whiteoutDuration + Self.bandDuration * Double(order)
        let p = min(1, max(0, (t - start) / Self.bandDuration))
        // Ease in and out: the plough starts and stops smoothly.
        return (p * p * (3 - 2 * p), Self.bandOrder[order].rightToLeft)
    }

    /// The covered part of a band of width `width`, as an x-range, given its clearing progress.
    public static func coveredRange(width: Double, progress: Double, rightToLeft: Bool) -> ClosedRange<Double>? {
        guard progress < 1 else { return nil }
        if rightToLeft { return 0...(width * (1 - progress)) }
        return (width * progress)...width
    }
}

/// Where frost has been scraped off, at a quarter of the screen's point resolution.
/// 255 is full frost, 0 is clear glass. Brushes are soft so scraped edges are smooth.
public struct FrostMask {
    public let width: Int
    public let height: Int
    /// Points per mask cell.
    public let cellSize: Double
    public private(set) var values: [UInt8]
    public private(set) var dirty = true

    public init(screenSize: SIMD2<Double>, cellSize: Double = 4) {
        self.cellSize = cellSize
        width = max(1, Int((screenSize.x / cellSize).rounded(.up)))
        height = max(1, Int((screenSize.y / cellSize).rounded(.up)))
        values = Array(repeating: 255, count: width * height)
    }

    /// Scrape along a segment between two points (screen-local points, y up, row 0 at the top).
    public mutating func scrape(from a: SIMD2<Double>, to b: SIMD2<Double>, radius: Double) {
        let length = ((b - a) * (b - a)).sum().squareRoot()
        let steps = max(1, Int(length / (radius * 0.3)))
        for i in 0...steps {
            let p = a + (b - a) * (Double(i) / Double(steps))
            stamp(at: p, radius: radius)
        }
    }

    public mutating func markClean() { dirty = false }

    /// Fraction of the screen still frosted, 0...1.
    public var coverage: Double {
        Double(values.reduce(0) { $0 + Int($1) }) / Double(values.count * 255)
    }

    private mutating func stamp(at p: SIMD2<Double>, radius: Double) {
        let cx = p.x / cellSize
        let cy = Double(height) - p.y / cellSize
        let r = radius / cellSize
        let x0 = max(0, Int(cx - r - 1)), x1 = min(width - 1, Int(cx + r + 1))
        let y0 = max(0, Int(cy - r - 1)), y1 = min(height - 1, Int(cy + r + 1))
        guard x0 <= x1, y0 <= y1 else { return }
        for y in y0...y1 {
            for x in x0...x1 {
                let dx = Double(x) + 0.5 - cx, dy = Double(y) + 0.5 - cy
                let d = (dx * dx + dy * dy).squareRoot() / r
                guard d < 1 else { continue }
                // Soft brush: full strength in the middle, feathered over the outer 40%.
                let strength = d < 0.6 ? 1 : 1 - (d - 0.6) / 0.4
                let i = y * width + x
                let remaining = Double(values[i]) * (1 - strength)
                values[i] = UInt8(max(0, min(255, remaining)))
            }
        }
        dirty = true
    }
}
