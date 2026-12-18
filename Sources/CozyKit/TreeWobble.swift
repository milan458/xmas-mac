import Foundation

/// The Christmas tree, rocked by the window it stands on, thrown off it by a shake, and picked up and
/// put down by the user. Standing, it is a weighted pendulum on a wide, heavy base: a change in the
/// window's speed tips it the other way (it lags behind) and the base sets it upright again, so dragging
/// a window only makes it wobble. A shake (the window jerked back and forth, `shaken`) throws it off: it
/// tumbles down to whatever is below, topples over there, lies a moment and gets up again where it
/// landed. Picked up (`pickUp`, `carry`), it trails behind the pointer; let go of gently it drops
/// upright onto what is under it, flung hard it tumbles. The owner learns where it came down from
/// `step`'s `.landed` and stands it there from then on. Angles are radians, positive leaning right
/// (towards +x); positions are global points, y up.
public struct TreeWobble: Sendable, Equatable {
    public enum State: Sendable, Equatable {
        case standing
        /// In the user's hand: where its base is.
        case held(position: SIMD2<Double>)
        /// In the air: thrown off a shaken window, let go of, or left with nothing under it. Tumbling, it
        /// comes down on its side; otherwise it rights itself on the way and lands standing.
        case flying(position: SIMD2<Double>, velocity: SIMD2<Double>, tumbling: Bool)
        /// Landed tumbling: its weight is taking it over.
        case falling
        /// On its side where it came down.
        case lying(since: Double)
        /// Getting up again.
        case rising
    }

    public enum Event: Sendable, Equatable {
        /// It came down here (its base): it stays here now.
        case landed(SIMD2<Double>)
    }

    /// Standing, it never leans further than this: the base catches it.
    public static let maxWobble = 0.32
    /// Wobble frequency (radians a second) and damping, while it stands.
    public static let stiffness = 9.0
    public static let damping = 3.2
    public static let gravity = 1500.0
    /// How long it lies where it fell before getting up, and how fast it gets up (radians a second).
    public static let lieSeconds = 1.4
    public static let riseSpeed = 2.8
    /// Let go of faster than this (points a second) it was thrown, and tumbles.
    public static let flingSpeed = 1300.0
    /// Fastest it leaves a shaken window or the user's hand.
    public static let maxThrow = SIMD2<Double>(900, 700)

    public private(set) var angle = 0.0
    public private(set) var spin = 0.0
    public private(set) var state = State.standing
    /// Its height (points): a taller tree rocks more slowly.
    public var height: Double

    public init(height: Double) { self.height = height }

    public var isStanding: Bool { state == .standing }

    /// In the user's hand or in the air: drawn where it is, not on any window.
    public var isLoose: Bool {
        switch state {
        case .held, .flying: return true
        default: return false
        }
    }

    /// Where it is while it is loose.
    public var loosePosition: SIMD2<Double>? {
        switch state {
        case .held(let position), .flying(let position, _, _): return position
        default: return nil
        }
    }

    /// It can be picked up standing or once it is lying still or getting up.
    public var canPickUp: Bool {
        switch state {
        case .standing, .lying, .rising: return true
        default: return false
        }
    }

    /// Set up again, upright in its place.
    public mutating func reset() {
        angle = 0
        spin = 0
        state = .standing
    }

    /// A knock that rocks it while it stands (an axe, a tug), in radians a second.
    public mutating func nudge(_ spin: Double) {
        guard state == .standing else { return }
        self.spin += spin
    }

    /// The window under it was shaken; `velocity` is how it was moving at the end of the shake. It is
    /// thrown off that way, tipping over as it goes.
    public mutating func shaken(velocity: SIMD2<Double>, base: SIMD2<Double>, now: Double) {
        switch state {
        case .standing, .lying, .rising:
            let way: Double = velocity.x > 0 ? 1 : (velocity.x < 0 ? -1 : (angle >= 0 ? 1 : -1))
            let vx = way * min(max(abs(velocity.x) * 0.35, 180), TreeWobble.maxThrow.x)
            state = .flying(position: base + SIMD2(0, 2), velocity: SIMD2(vx, 320), tumbling: true)
            spin = way * 3.2
        default:
            break
        }
    }

    /// Its window went away under it: it drops from `base`.
    public mutating func drop(from base: SIMD2<Double>) {
        switch state {
        case .standing, .lying, .rising, .falling:
            state = .flying(position: base, velocity: .zero, tumbling: abs(angle) > 0.6)
        default:
            break
        }
    }

    /// The user took hold of it; its base is at `base`. Returns false if it cannot be picked up now.
    @discardableResult
    public mutating func pickUp(base: SIMD2<Double>) -> Bool {
        guard canPickUp else { return false }
        state = .held(position: base)
        return true
    }

    /// Carried to `base`, the pointer moving at `velocity`: it trails behind, leaning back.
    public mutating func carry(to base: SIMD2<Double>, velocity: SIMD2<Double>, dt: Double) {
        guard case .held = state else { return }
        state = .held(position: base)
        guard dt > 0 else { return }
        let target = min(max(-velocity.x * 0.0004, -0.45), 0.45)
        let next = angle + (target - angle) * min(1, dt * 8)
        spin = (next - angle) / dt
        angle = next
    }

    /// The user let go, the pointer moving at `velocity`.
    public mutating func letGo(velocity: SIMD2<Double>) {
        guard case .held(let position) = state else { return }
        let speed = (velocity.x * velocity.x + velocity.y * velocity.y).squareRoot()
        let v = SIMD2(min(max(velocity.x, -TreeWobble.maxThrow.x), TreeWobble.maxThrow.x),
                      min(max(velocity.y, -TreeWobble.maxThrow.y), TreeWobble.maxThrow.y))
        let tumbling = speed > TreeWobble.flingSpeed
        state = .flying(position: position, velocity: v, tumbling: tumbling)
        spin = tumbling ? (v.x >= 0 ? 3.2 : -3.2) : 0
    }

    /// Advances by `dt`. `acceleration` is the window's (points per second squared, y up) under its
    /// base; `floorY` is the top of whatever is below it while it flies, and `bounds` the span of
    /// screens it stays within.
    @discardableResult
    public mutating func step(dt: Double, acceleration: SIMD2<Double>, floorY: Double,
                              bounds: ClosedRange<Double> = -.infinity...(.infinity), now: Double) -> Event? {
        guard dt > 0 else { return nil }
        let lever = height * 0.4
        switch state {
        case .standing:
            // Lags behind the window; the base sets it upright.
            let push = -min(max(acceleration.x, -60000), 60000) / lever
                - TreeWobble.stiffness * TreeWobble.stiffness * angle - TreeWobble.damping * spin
            spin += push * dt
            angle += spin * dt
            if abs(angle) > TreeWobble.maxWobble {
                angle = angle > 0 ? TreeWobble.maxWobble : -TreeWobble.maxWobble
                spin *= -0.3
            }
        case .held:
            break
        case .flying(var position, var velocity, let tumbling):
            velocity.y -= TreeWobble.gravity * dt
            position += velocity * dt
            if position.x < bounds.lowerBound || position.x > bounds.upperBound {
                position.x = min(max(position.x, bounds.lowerBound), bounds.upperBound)
                velocity.x *= -0.3
            }
            if tumbling {
                angle = min(max(angle + spin * dt, -.pi / 2), .pi / 2)
            } else {
                // It rights itself as it drops.
                let next = angle * (1 - min(1, dt * 6))
                spin = (next - angle) / dt
                angle = next
            }
            guard position.y <= floorY && velocity.y < 0 else {
                state = .flying(position: position, velocity: velocity, tumbling: tumbling)
                return nil
            }
            position.y = floorY
            if tumbling {
                // It goes over on its side.
                let way: Double = angle != 0 ? (angle > 0 ? 1 : -1) : (velocity.x >= 0 ? 1 : -1)
                if abs(angle) < 0.08 { angle = way * 0.08 }
                spin = way * max(abs(spin) * 0.3, 1)
                state = .falling
            } else {
                // Its top carries on a little as its base stops.
                spin = min(max(velocity.x * 0.004, -2), 2)
                state = .standing
            }
            return .landed(position)
        case .falling:
            // Its weight takes it over.
            spin += TreeWobble.gravity / lever * sin(angle) * dt
            angle += spin * dt
            if abs(angle) >= .pi / 2 {
                angle = angle > 0 ? .pi / 2 : -.pi / 2
                spin = 0
                state = .lying(since: now)
            }
        case .lying(let since):
            if now - since > TreeWobble.lieSeconds { state = .rising }
        case .rising:
            let way: Double = angle > 0 ? 1 : -1
            angle -= way * TreeWobble.riseSpeed * dt
            spin = -way * TreeWobble.riseSpeed
            if angle * way < 0.06 {
                // Up, with a little rock past upright.
                angle = 0
                spin = -way * 0.9
                state = .standing
            }
        }
        return nil
    }
}

/// Notices a window being shaken while the user drags it: its motion reverses sharply a couple of
/// times within a moment, or it is flung very fast. Kept per window by whoever watches it.
public struct ShakeDetector: Sendable, Equatable {
    /// Below this speed (points a second) a change of direction is not counted.
    public static let reversalSpeed = 250.0
    public static let reversals = 2
    public static let span = 0.9
    /// A fling this fast counts as a shake by itself.
    public static let flingSpeed = 1400.0

    private var lastSign = SIMD2<Int>(0, 0)
    private var times: [Double] = []

    public init() {}

    /// The window's velocity as of a new reading. Returns true when this reading completes a shake.
    public mutating func observe(velocity v: SIMD2<Double>, dragging: Bool, now: Double) -> Bool {
        guard dragging else {
            times.removeAll()
            lastSign = .zero
            return false
        }
        for axis in 0..<2 where abs(v[axis]) > ShakeDetector.reversalSpeed {
            let sign = v[axis] > 0 ? 1 : -1
            if lastSign[axis] != 0 && lastSign[axis] != sign { times.append(now) }
            lastSign[axis] = sign
        }
        times.removeAll { now - $0 > ShakeDetector.span }
        if times.count >= ShakeDetector.reversals || (v.x * v.x + v.y * v.y).squareRoot() > ShakeDetector.flingSpeed {
            times.removeAll()
            return true
        }
        return false
    }
}
