import AppKit
import Combine
import CozyKit

/// "Snow only when I step away" and the focus timer (docs/CHANGE_PLAN.md, 2.7). Says when the snow
/// should rest (`quietReason`, read by the overlay's config) and when the focus break's flurry is on.
/// Idle time comes from `CGEventSource`, as for the icicles: no permission.
final class SnowScheduler: ObservableObject {
    static let shared = SnowScheduler()

    @Published private(set) var quietReason: String?
    @Published private(set) var flurry = false
    /// When the focus timer was started, nil when it is off.
    @Published private(set) var focusStartedAt: Date?
    private var awaySnowing = false
    private var timer: Timer?

    var focusRunning: Bool { focusStartedAt != nil }

    func toggleFocus() {
        focusStartedAt = focusStartedAt == nil ? Date() : nil
        if focusStartedAt != nil, !AppSettings.shared.snowEnabled { AppSettings.shared.snowEnabled = true }
        update()
    }

    /// Checks once a second while the focus timer or step-away snow is on; otherwise sleeps.
    func update() {
        let settings = AppSettings.shared
        let needed = focusStartedAt != nil || settings.snowOnlyWhenAway
        if needed, timer == nil {
            let timer = Timer(timeInterval: 1, repeats: true) { [weak self] _ in self?.tick() }
            timer.tolerance = 0.3
            RunLoop.main.add(timer, forMode: .common)
            self.timer = timer
        } else if !needed {
            timer?.invalidate()
            timer = nil
        }
        tick()
    }

    private func tick() {
        let settings = AppSettings.shared
        var reason: String?
        var flurry = false
        if let started = focusStartedAt {
            let phase = FocusTimer.phase(startedAt: started, now: Date())
            if phase.isFlurry { flurry = true } else { reason = "Focus timer: clear until the break" }
        } else if settings.snowOnlyWhenAway {
            awaySnowing = SnowSchedule.awaySnows(idleSeconds: PlaySystem.secondsIdle(),
                                                 after: Double(max(1, settings.awayMinutes)) * 60, wasSnowing: awaySnowing)
            if !awaySnowing { reason = "Snow comes when you step away" }
        } else {
            awaySnowing = false
        }
        if reason != quietReason { quietReason = reason }
        if flurry != self.flurry { self.flurry = flurry }
    }
}
