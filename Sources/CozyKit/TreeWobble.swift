import Foundation

/// The Christmas tree standing on a window top, rocked by the window moving under it. It is a weighted
/// pendulum on a wide, heavy base: a change in the window's speed tips it the other way (it lags
/// behind) and the base sets it upright again, so dragging a window only makes it wobble. A shake (the
/// window jerked back and forth, `shaken`) knocks it over: it falls and lies on the window. Shaken
/// again once it is down, it is thrown off and falls to the floor below. After `restSeconds` lying
/// down it is set up again. Angles are radians, positive leaning right (towards +x); positions are
/// global points, y up.
public struct TreeWobble: Sendable, Equatable {
    public enum State: Sendable, Equatable {
        case standing
        /// Knocked off balance by a shake: its weight is taking it over.
        case falling
        /// Fallen over on its window.
        case down(since: Double)
        /// Thrown off the window: where its base is and how fast it moves.
        case flying(position: SIMD2<Double>, velocity: SIMD2<Double>)
        /// Lying where it landed after being thrown off.
        case landed(position: SIMD2<Double>, since: Double)
    }

    /// Standing, it never leans further than this: the base catches it.
    public static let maxWobble = 0.32
    /// Wobble frequency (radians a second) and damping, while it stands.
    public static let stiffness = 9.0
    public static let damping = 3.2
    /// Once down this long, another shake throws it off its window.
    public static let throwAfter = 0.35
    public static let restSeconds = 6.0
    public static let gravity = 1500.0

    public private(set) var angle = 0.0
    public private(set) var spin = 0.0
    public private(set) var state = State.standing
    /// Its height (points): a taller tree rocks more slowly.
    public var height: Double

    public init(height: Double) { self.height = height }

    public var isStanding: Bool { state == .standing }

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

    /// The window under it was shaken; `velocity` is how it was moving at the end of the shake. A
    /// standing tree falls over, away from the way the window went; one already down is thrown off.
    public mutating func shaken(velocity: SIMD2<Double>, base: SIMD2<Double>, now: Double) {
        switch state {
        case .standing:
            let lean: Double = velocity.x > 0 ? -1 : (velocity.x < 0 ? 1 : (angle >= 0 ? 1 : -1))
            state = .falling
            spin = lean * 2.4
            if angle * lean < 0.05 { angle = lean * 0.05 }
        case .down(let since) where now - since > TreeWobble.throwAfter:
            state = .flying(position: base, velocity: SIMD2(min(max(velocity.x * 0.35, -520), 520), 280))
            spin = angle > 0 ? -2.5 : 2.5
        default:
            break
        }
    }

    /// Advances by `dt`. `acceleration` is the window's (points per second squared, y up) under its
    /// base; `floorY` is the top of whatever is below (for a tree thrown off).
    /// Returns true when it is time to set it up again.
    @discardableResult
    public mutating func step(dt: Double, acceleration: SIMD2<Double>, floorY: Double, now: Double) -> Bool {
        guard dt > 0 else { return false }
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
        case .falling:
            // Its weight takes it over.
            spin += TreeWobble.gravity / lever * sin(angle) * dt
            angle += spin * dt
            if abs(angle) >= .pi / 2 {
                angle = angle > 0 ? .pi / 2 : -.pi / 2
                spin = 0
                state = .down(since: now)
            }
        case .down(let since):
            return now - since > TreeWobble.restSeconds
        case .flying(var position, var velocity):
            velocity.y -= TreeWobble.gravity * dt
            position += velocity * dt
            angle += spin * dt
            if position.y <= floorY && velocity.y < 0 {
                position.y = floorY
                // It comes to rest on its side.
                angle = sin(angle) >= 0 ? .pi / 2 : -.pi / 2
                spin = 0
                state = .landed(position: position, since: now)
            } else {
                state = .flying(position: position, velocity: velocity)
            }
        case .landed(_, let since):
            return now - since > TreeWobble.restSeconds
        }
        return false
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
