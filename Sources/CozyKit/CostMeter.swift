import Foundation

/// SkyDrift's own cost, measured on its own process with no permission (docs/CHANGE_PLAN.md, 2.5):
/// CPU averaged over the last ten seconds, and frames per second.
public struct CPUMeter {
    public static let window: TimeInterval = 10
    private var samples: [(wall: TimeInterval, cpu: TimeInterval)] = []

    public init() {}

    /// `cpu`: the process's user plus system CPU seconds so far; `wall`: a monotonic clock.
    public mutating func add(wall: TimeInterval, cpu: TimeInterval) {
        samples.append((wall, cpu))
        // Keep one sample at or before the window's start, so the average spans the whole window.
        while samples.count > 2, samples[1].wall <= wall - CPUMeter.window { samples.removeFirst() }
    }

    /// Percent of one core over the window; nil until a second of samples is in.
    public var percent: Double? {
        guard let first = samples.first, let last = samples.last, last.wall - first.wall >= 1 else { return nil }
        return max(0, (last.cpu - first.cpu) / (last.wall - first.wall) * 100)
    }
}

/// Frames drawn per second over the last two seconds.
public struct FrameMeter {
    public static let window: TimeInterval = 2
    private var times: [TimeInterval] = []

    public init() {}

    public mutating func frame(at time: TimeInterval) {
        times.append(time)
        trim(now: time)
    }

    public mutating func trim(now: TimeInterval) {
        if let cut = times.firstIndex(where: { $0 > now - FrameMeter.window }) {
            if cut > 0 { times.removeFirst(cut) }
        } else {
            times.removeAll()
        }
    }

    public func fps(now: TimeInterval) -> Double {
        let recent = times.filter { $0 > now - FrameMeter.window }
        return Double(recent.count) / FrameMeter.window
    }
}

public enum CostText {
    /// "CPU 2.1% · 84 MB · 60 fps · 1,240 flakes".
    public static func line(cpu: Double?, memoryBytes: UInt64, fps: Double, flakes: Int) -> String {
        let cpuText = cpu.map { String(format: "CPU %.1f%%", $0) } ?? "CPU measuring…"
        let megabytes = Int((Double(memoryBytes) / 1_048_576).rounded())
        let formatter = NumberFormatter()
        formatter.numberStyle = .decimal
        formatter.locale = Locale(identifier: "en_US")
        let flakeText = formatter.string(from: NSNumber(value: flakes)) ?? "\(flakes)"
        return "\(cpuText) · \(megabytes) MB · \(Int(fps.rounded())) fps · \(flakeText) flakes"
    }
}
