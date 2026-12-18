import Foundation

/// The fox's animation state between frames: the walk cycle, the tail's springs, blinking and laughing,
/// and the squash that swaps between the jointed puppet and the drawn sitting and sleeping pictures.
/// Lengths are fox pixels (see `FoxRig`); the caller converts its speeds with its own scale.
public struct FoxPuppet {
    public private(set) var phase: Float = 0
    public private(set) var walkAmount: Float = 0
    /// The whole pose being shown, if any, and how far the switch to it has gone (0...1).
    public private(set) var shown: FoxWholePose?
    public private(set) var shownAmount: Float = 0
    public private(set) var tail = [Float](repeating: 0, count: FoxRig.tailJoints)
    private var tailSpeed = [Float](repeating: 0, count: FoxRig.tailJoints)
    private var smoothedAcceleration = SIMD2<Float>.zero
    private var blink: Float = 0
    private var nextBlink: Float = 2
    private var laughFor: Float = 0
    private var laughAmount: Float = 0
    private var look: Float = 0
    private var time: Double = 0
    private var rng: SplitMix64

    /// How long a switch between the puppet and a whole pose takes, each way (seconds).
    public static let switchTime: Float = 0.2

    public init(seed: UInt64 = 1) {
        rng = SplitMix64(seed: seed)
    }

    /// The puppet is up on its feet (not sitting, lying or switching), so it can walk or jump.
    public var isUp: Bool { shown == nil && shownAmount == 0 }

    public var isLaughing: Bool { laughFor > 0 }

    public mutating func laugh(for seconds: Float = 1.4) { laughFor = seconds }

    /// Inputs for one step.
    public struct Drive: Sendable {
        /// Ground speed (fox pixels per second).
        public var speed: Float = 0
        /// The whole pose the fox wants (nil: up on its feet).
        public var whole: FoxWholePose?
        public var crouch: Float = 0
        public var air: Float = 0
        public var tilt: Float = 0
        /// Where the head wants to turn (radians, clockwise on screen).
        public var look: Float = 0
        /// The body's acceleration, in fox space (pixels per second squared, x forward, y down).
        public var acceleration: SIMD2<Float> = .zero
        public init() {}
    }

    private var last = Drive()

    public mutating func step(dt: Double, drive: Drive) {
        let dt = Float(min(max(dt, 0), 0.1))
        time += Double(dt)
        last = drive

        // The walk cycle moves with the distance walked, so a planted paw never slides.
        walkAmount = min(max(drive.speed / 20, 0), 1)
        let strideNow = FoxRig.stride * max(walkAmount, 0.05)
        phase = (phase + drive.speed * dt * FoxRig.stance / strideNow).truncatingRemainder(dividingBy: 1)

        // Switching between the puppet and a drawn pose: squash out of one, pop into the other.
        if drive.whole != shown {
            if shown != nil && shownAmount > 0 {
                shownAmount = max(0, shownAmount - dt / Self.switchTime)
                if shownAmount == 0 { shown = nil }
            } else if drive.speed < 4 * 3 {
                shown = drive.whole
                shownAmount = 0
            }
        } else if shown != nil {
            shownAmount = min(1, shownAmount + dt / Self.switchTime)
        }

        look += (drive.look - look) * (1 - exp(-6 * dt))
        nextBlink -= dt
        if nextBlink < 0 { blink = 0.001; nextBlink = Float.random(in: 2...6, using: &rng) }
        if blink > 0 { blink += dt / 0.15; if blink > 1 { blink = 0 } }
        if laughFor > 0 { laughFor = max(0, laughFor - dt) }
        laughAmount += ((laughFor > 0 ? 1 : 0) - laughAmount) * (1 - exp(-10 * dt))
        stepTail(dt: dt, acceleration: drive.acceleration)
    }

    private mutating func stepTail(dt: Float, acceleration: SIMD2<Float>) {
        guard dt > 0 else { return }
        var a = acceleration
        let m = (a.x * a.x + a.y * a.y).squareRoot()
        if m > 2500 { a *= 2500 / m }
        smoothedAcceleration += (a - smoothedAcceleration) * 0.5
        let A = smoothedAcceleration
        let t = Float(time.truncatingRemainder(dividingBy: 1000))
        let awake: Float = shown == .sleep ? 0 : 1
        let laughing = laughAmount
        let steps = max(1, Int((dt * 240).rounded())), h = dt / Float(steps)
        for _ in 0..<steps {
            for i in 0..<FoxRig.tailJoints {
                let f = Float(i) / Float(FoxRig.tailJoints - 1)
                var want = awake * (0.035 * sin(t * 1.5 - Float(i) * 0.6)
                                    + walkAmount * 0.05 * sin(phase * .pi * 4 - Float(i) * 0.7))
                want += laughing * 0.16 * sin(t * 15 - Float(i) * 0.5)
                want -= 0.06 * last.air
                let k = 260 + (120 - 260) * f, c = 2 * k.squareRoot() * 0.35
                let push = (-A.x * 0.0006 + A.y * 0.00025) * (0.6 + f)
                tailSpeed[i] += (k * (want - tail[i]) - c * tailSpeed[i] + push * k) * h
                tail[i] += tailSpeed[i] * h
                // Past this the slices of the picture would part.
                if abs(tail[i]) > 0.22 { tail[i] = tail[i] < 0 ? -0.22 : 0.22; tailSpeed[i] *= 0.3 }
            }
        }
    }

    /// The pose to draw now.
    public var pose: FoxPose {
        var p = FoxPose()
        p.walkAmount = walkAmount
        p.phase = phase
        p.crouch = last.crouch
        p.air = last.air
        p.tilt = last.tilt
        p.breathe = Float(sin(time * (shown == .sleep ? 1.5 : 2.2)))
        p.look = shown == .sleep ? 0 : look + 0.03 * Float(sin(time * 0.8)) * (1 - walkAmount)
        if laughAmount > 0.5 {
            p.head = .laugh
        } else if blink > 0 && blink < 1 {
            p.head = .closed
        } else {
            p.head = .open
        }
        p.tail = tail
        // The swap happens at the bottom of the squash.
        p.whole = shownAmount >= 0.5 ? shown : nil
        p.squash = sin(Float.pi * shownAmount)
        return p
    }
}
