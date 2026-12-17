import Foundation

/// When the snow runs, for people who want to get work done (docs/CHANGE_PLAN.md, 2.7).
public enum SnowSchedule {
    /// "Snow only when I step away": snow starts after `after` seconds with no input, and clears the
    /// moment the user is back (input within the last `backWithin` seconds).
    public static let backWithin: TimeInterval = 2

    public static func awaySnows(idleSeconds: Double, after: TimeInterval, wasSnowing: Bool) -> Bool {
        if wasSnowing { return idleSeconds >= backWithin }
        return idleSeconds >= after
    }
}

/// The focus timer: 25 minutes clear, then a 5-minute flurry as the break signal, repeating.
public enum FocusTimer {
    public static let focus: TimeInterval = 25 * 60
    public static let flurry: TimeInterval = 5 * 60

    public enum Phase: Equatable, Sendable {
        case focus(remaining: TimeInterval, round: Int)
        case flurry(remaining: TimeInterval, round: Int)

        public var isFlurry: Bool { if case .flurry = self { return true } else { return false } }

        public var remaining: TimeInterval {
            switch self {
            case .focus(let r, _), .flurry(let r, _): return r
            }
        }
    }

    public static func phase(startedAt: Date, now: Date) -> Phase {
        let elapsed = max(0, now.timeIntervalSince(startedAt))
        let cycle = focus + flurry
        let round = Int(elapsed / cycle) + 1
        let into = elapsed.truncatingRemainder(dividingBy: cycle)
        if into < focus { return .focus(remaining: focus - into, round: round) }
        return .flurry(remaining: cycle - into, round: round)
    }

    /// "Focus 18:04" or "Break 3:10".
    public static func text(_ phase: Phase) -> String {
        let seconds = Int(phase.remaining.rounded(.up))
        let clock = String(format: "%d:%02d", seconds / 60, seconds % 60)
        return phase.isFlurry ? "Break \(clock)" : "Focus \(clock)"
    }
}
