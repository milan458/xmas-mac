import CozyKit
import QuartzCore

/// Full-screen effects shared by every screen: the bury-and-dig-out sequence and frost.
/// Runs on the main thread; renderers call `step(now:)` and read the state.
final class EffectsSystem {
    enum Effect: Equatable {
        case bury(start: CFTimeInterval)
        case frost(start: CFTimeInterval, thawAt: CFTimeInterval)
    }

    static let frostFadeIn: Double = 2.5
    static let frostThawAfter: Double = 40
    static let frostThawDuration: Double = 4
    static let cancelFade: Double = 0.5

    private(set) var effect: Effect?
    /// Changes with every new effect, so renderers reset per-effect state (the frost mask).
    private(set) var session = 0
    /// Set when the user stops an effect early; everything fades out from here.
    private(set) var cancelledAt: CFTimeInterval?
    let timeline = BuryTimeline()

    /// The overlay must take clicks and keys while this is true.
    var onInteractiveChange: ((Bool) -> Void)?
    /// The bury sequence ran to the end: the snow has been dug out.
    var onDugOut: (() -> Void)?

    var isActive: Bool { effect != nil }

    func startBury(now: CFTimeInterval = CACurrentMediaTime()) {
        begin(.bury(start: now))
    }

    func startFrost(now: CFTimeInterval = CACurrentMediaTime()) {
        if case .frost? = effect {
            // Frost again while frosted: thaw now.
            thaw(now: now)
            return
        }
        begin(.frost(start: now, thawAt: now + EffectsSystem.frostFadeIn + EffectsSystem.frostThawAfter))
    }

    /// Click or Esc during the bury, or Esc during frost.
    func cancel(now: CFTimeInterval = CACurrentMediaTime()) {
        guard let effect, cancelledAt == nil else { return }
        if case .frost = effect {
            thaw(now: now)
        } else {
            cancelledAt = now
        }
    }

    private func thaw(now: CFTimeInterval) {
        guard case .frost(let start, let thawAt)? = effect, thawAt > now else { return }
        effect = .frost(start: start, thawAt: now)
    }

    private func begin(_ new: Effect) {
        effect = new
        session &+= 1
        cancelledAt = nil
        onInteractiveChange?(true)
    }

    /// Overall opacity multiplier from an early stop.
    func cancelFade(now: CFTimeInterval) -> Float {
        guard let cancelledAt else { return 1 }
        return Float(max(0, 1 - (now - cancelledAt) / EffectsSystem.cancelFade))
    }

    /// Frost opacity at `now`: fades in, holds, thaws.
    func frostLevel(now: CFTimeInterval) -> Float {
        guard case .frost(let start, let thawAt)? = effect else { return 0 }
        let fadeIn = min(1, (now - start) / EffectsSystem.frostFadeIn)
        let thaw = now < thawAt ? 1 : max(0, 1 - (now - thawAt) / EffectsSystem.frostThawDuration)
        let eased = fadeIn * fadeIn * (3 - 2 * fadeIn)
        return Float(eased * thaw)
    }

    func step(now: CFTimeInterval) {
        guard let effect else { return }
        var finished = false
        if let cancelledAt, now - cancelledAt >= EffectsSystem.cancelFade { finished = true }
        switch effect {
        case .bury(let start):
            if timeline.phase(at: now - start) == .done {
                finished = true
                onDugOut?()
            }
        case .frost(_, let thawAt):
            if now - thawAt >= EffectsSystem.frostThawDuration { finished = true }
        }
        if finished {
            self.effect = nil
            cancelledAt = nil
            onInteractiveChange?(false)
        }
    }
}
