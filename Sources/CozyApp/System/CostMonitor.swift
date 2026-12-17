import CozyKit
import Darwin
import Foundation
import QuartzCore

/// SkyDrift's own CPU, memory, frame rate and flake count, for Settings > General and Copy Diagnostics
/// (docs/CHANGE_PLAN.md, 2.5). Read from its own process only: no permission is needed.
final class CostMonitor: ObservableObject {
    static let shared = CostMonitor()

    @Published private(set) var line = "Measuring…"
    private var cpu = CPUMeter()
    private var frames: [ObjectIdentifier: FrameMeter] = [:]
    private var flakes: [ObjectIdentifier: Int] = [:]
    private var timer: Timer?

    /// Samples every two seconds: one `getrusage` call, cheap enough to leave running.
    func start() {
        guard timer == nil else { return }
        sample()
        let timer = Timer(timeInterval: 2, repeats: true) { [weak self] _ in self?.sample() }
        timer.tolerance = 1
        RunLoop.main.add(timer, forMode: .common)
        self.timer = timer
    }

    /// Each screen's renderer, after every frame (main thread).
    func frameDrawn(by renderer: AnyObject, flakes count: Int, at time: CFTimeInterval) {
        let id = ObjectIdentifier(renderer)
        frames[id, default: FrameMeter()].frame(at: time)
        flakes[id] = count
    }

    private func sample() {
        let now = CACurrentMediaTime()
        cpu.add(wall: now, cpu: Self.cpuSeconds())
        var fps = 0.0
        var flakeTotal = 0
        for (id, meter) in frames {
            let rate = meter.fps(now: now)
            if rate == 0 {
                // That screen stopped drawing (or its overlay went away).
                frames[id] = nil
                flakes[id] = nil
                continue
            }
            fps = max(fps, rate)
            flakeTotal += flakes[id] ?? 0
        }
        let text = CostText.line(cpu: cpu.percent, memoryBytes: Self.memoryBytes(), fps: fps, flakes: flakeTotal)
        if text != line { line = text }
    }

    /// User plus system CPU seconds used by SkyDrift so far.
    static func cpuSeconds() -> TimeInterval {
        var usage = rusage()
        getrusage(RUSAGE_SELF, &usage)
        func seconds(_ t: timeval) -> Double { Double(t.tv_sec) + Double(t.tv_usec) / 1_000_000 }
        return seconds(usage.ru_utime) + seconds(usage.ru_stime)
    }

    /// The memory figure Activity Monitor shows for the app (its physical footprint).
    static func memoryBytes() -> UInt64 {
        var info = task_vm_info_data_t()
        var count = mach_msg_type_number_t(MemoryLayout<task_vm_info_data_t>.size / MemoryLayout<natural_t>.size)
        let result = withUnsafeMutablePointer(to: &info) {
            $0.withMemoryRebound(to: integer_t.self, capacity: Int(count)) {
                task_info(mach_task_self_, task_flavor_t(TASK_VM_INFO), $0, &count)
            }
        }
        return result == KERN_SUCCESS ? info.phys_footprint : 0
    }
}
