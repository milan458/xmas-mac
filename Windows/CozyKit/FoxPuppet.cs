// Twin of Sources/CozyKit/FoxPuppet.swift

namespace CozyKit;

/// The fox's animation state between frames: the walk cycle, the tail's springs, blinking and laughing,
/// and the squash that swaps between the jointed puppet and the drawn sitting and sleeping pictures.
/// Lengths are fox pixels (see `FoxRig`); the caller converts its speeds with its own scale.
/// A struct in Swift; a class here (a system with state), with `copy()` for the places that copy it.
public sealed class FoxPuppet
{
    public float phase { get; private set; } = 0;
    public float walkAmount { get; private set; } = 0;
    /// The whole pose being shown, if any, and how far the switch to it has gone (0...1).
    public FoxWholePose? shown { get; private set; }
    public float shownAmount { get; private set; } = 0;
    public List<float> tail { get; private set; } = Enumerable.Repeat(0f, FoxRig.tailJoints).ToList();
    private List<float> tailSpeed = Enumerable.Repeat(0f, FoxRig.tailJoints).ToList();
    private Float2 smoothedAcceleration = Float2.zero;
    private float blink = 0;
    private float nextBlink = 2;
    private float laughFor = 0;
    private float laughAmount = 0;
    private float look = 0;
    private double time = 0;
    private float wag = 0;
    private float shake = 0;
    private float shakePhase = 0;
    private float bow = 0;
    private float hang = 0;
    private float strideScale = 1;
    private float pedal = 0;
    /// Legs whose paw came down this step (indices into the rig's legs), for paw prints.
    public List<int> planted { get; private set; } = [];
    private SplitMix64 rng;

    /// How long a switch between the puppet and a whole pose takes, each way (seconds).
    public const float switchTime = 0.2f;

    public FoxPuppet(ulong seed = 1)
    {
        rng = new SplitMix64(seed);
    }

    /// A copy with its own lists, as assigning the Swift struct makes.
    public FoxPuppet copy()
    {
        var c = (FoxPuppet)MemberwiseClone();
        c.tail = new List<float>(tail);
        c.tailSpeed = new List<float>(tailSpeed);
        c.planted = new List<int>(planted);
        return c;
    }

    /// The puppet is up on its feet (not sitting, lying or switching), so it can walk or jump.
    public bool isUp => shown == null && shownAmount == 0;

    public bool isLaughing => laughFor > 0;

    public void laugh(float seconds = 1.4f) { laughFor = seconds; }

    /// Inputs for one step.
    public struct Drive
    {
        /// Ground speed (fox pixels per second).
        public float speed = 0;
        /// The whole pose the fox wants (nil: up on its feet).
        public FoxWholePose? whole = null;
        public float crouch = 0;
        public float air = 0;
        public float tilt = 0;
        /// Where the head wants to turn (radians, clockwise on screen).
        public float look = 0;
        /// The body's acceleration, in fox space (pixels per second squared, x forward, y down).
        public Float2 acceleration = Float2.zero;
        /// Above 1: a trot, with a longer stride.
        public float stride = 1;
        public float bow = 0;
        public float shake = 0;
        public float wag = 0;
        public bool mouthOpen = false;
        public bool eyesClosed = false;
        /// Held up by the scruff, and the turn the caller gives the whole fox.
        public float hang = 0;
        public float hangAngle = 0;
        /// 0...1: the near front paw batting (passed straight through: the caller shapes the swipe).
        public float swipe = 0;
        /// 0...2: over onto his side (1) and his back (2) (the caller shapes the roll).
        public float belly = 0;
        /// 0...1: on his back, kicking a snowball he hugs.
        public float kick = 0;

        public Drive() { }
    }

    private Drive last = new();

    public void step(double dt, Drive drive)
    {
        var fdt = (float)Math.Min(Math.Max(dt, 0), 0.1);
        time += fdt;
        last = drive;

        // The walk cycle moves with the distance walked, so a planted paw never slides.
        walkAmount = Math.Min(Math.Max(drive.speed / 20, 0), 1);
        strideScale += (drive.stride - strideScale) * (1 - MathF.Exp(-4 * fdt));
        var strideNow = FoxRig.stride * Math.Max(walkAmount, 0.05f) * strideScale;
        var before = phase;
        phase = (phase + drive.speed * fdt * FoxRig.stance / strideNow) % 1;
        planted.Clear();
        if (walkAmount > 0.3f)
        {
            for (var i = 0; i < FoxRig.legCount; i++)
            {
                var g = FoxRigData.legs[i].gait;
                // A paw comes down when its own cycle wraps round to 0.
                float a = (before + g) % 1, b = (phase + g) % 1;
                if (b < a) planted.Add(i);
            }
        }
        void ease(ref float v, float to, float rate) { v += (to - v) * (1 - MathF.Exp(-rate * fdt)); }
        ease(ref wag, drive.wag, 5);
        ease(ref shake, drive.shake, 14);
        ease(ref bow, drive.bow, 7);
        ease(ref hang, drive.hang, 10);
        if (drive.belly > 0.3f)
            pedal = (pedal + fdt * 2 * SwiftMath.floatPi * (2.4f + 1.4f * drive.kick)) % (2 * SwiftMath.floatPi);
        shakePhase = shake > 0.01f ? (shakePhase + fdt * 2 * SwiftMath.floatPi * 8.5f) % (2 * SwiftMath.floatPi) : 0;

        // Switching between the puppet and a drawn pose: squash out of one, pop into the other.
        if (drive.hang > 0 && shown != null)
        {
            // Picked up: straight onto his feet, no squash in the air.
            shown = null;
            shownAmount = 0;
        }
        if (drive.whole != shown)
        {
            if (shown != null && shownAmount > 0)
            {
                shownAmount = Math.Max(0, shownAmount - fdt / switchTime);
                if (shownAmount == 0) shown = null;
            }
            else if (drive.speed < 4 * 3)
            {
                shown = drive.whole;
                shownAmount = 0;
            }
        }
        else if (shown != null)
        {
            shownAmount = Math.Min(1, shownAmount + fdt / switchTime);
        }

        look += (drive.look - look) * (1 - MathF.Exp(-6 * fdt));
        nextBlink -= fdt;
        if (nextBlink < 0) { blink = 0.001f; nextBlink = SwiftRandom.random(R.closed(2f, 6f), ref rng); }
        if (blink > 0) { blink += fdt / 0.15f; if (blink > 1) blink = 0; }
        if (laughFor > 0) laughFor = Math.Max(0, laughFor - fdt);
        laughAmount += ((laughFor > 0 ? 1 : 0) - laughAmount) * (1 - MathF.Exp(-10 * fdt));
        stepTail(dt: fdt, acceleration: drive.acceleration);
    }

    private void stepTail(float dt, Float2 acceleration)
    {
        if (!(dt > 0)) return;
        var a = acceleration;
        var m = MathF.Sqrt(a.x * a.x + a.y * a.y);
        if (m > 2500) a *= 2500 / m;
        smoothedAcceleration += (a - smoothedAcceleration) * 0.5f;
        var A = smoothedAcceleration;
        var t = (float)(time % 1000);
        float awake = shown == FoxWholePose.sleep ? 0 : 1;
        var laughing = laughAmount;
        int steps = Math.Max(1, (int)(dt * 240).rounded());
        var h = dt / steps;
        for (var s = 0; s < steps; s++)
        {
            for (var i = 0; i < FoxRig.tailJoints; i++)
            {
                var f = i / (float)(FoxRig.tailJoints - 1);
                var want = awake * (0.035f * MathF.Sin(t * 1.5f - i * 0.6f)
                                    + walkAmount * 0.05f * MathF.Sin(phase * SwiftMath.floatPi * 4 - i * 0.7f));
                want += laughing * 0.16f * MathF.Sin(t * 15 - i * 0.5f);
                want += wag * 0.17f * MathF.Sin(t * 13 - i * 0.5f) - wag * 0.05f;
                want += shake * 0.2f * MathF.Sin(shakePhase - i * 0.7f);
                want -= 0.08f * bow + 0.1f * hang;
                want -= 0.06f * last.air;
                float k = 260 + (120 - 260) * f, c = 2 * MathF.Sqrt(k) * 0.35f;
                var push = (-A.x * 0.0006f + A.y * 0.00025f) * (0.6f + f);
                tailSpeed[i] += (k * (want - tail[i]) - c * tailSpeed[i] + push * k) * h;
                tail[i] += tailSpeed[i] * h;
                // Past this the slices of the picture would part.
                if (MathF.Abs(tail[i]) > 0.22f) { tail[i] = tail[i] < 0 ? -0.22f : 0.22f; tailSpeed[i] *= 0.3f; }
            }
        }
    }

    /// The pose to draw now.
    public FoxPose pose
    {
        get
        {
            var p = new FoxPose();
            p.walkAmount = walkAmount;
            p.phase = phase;
            p.crouch = last.crouch;
            p.air = last.air;
            p.tilt = last.tilt;
            p.strideScale = strideScale;
            p.bow = bow;
            p.shake = shake;
            p.shakePhase = shakePhase;
            p.hang = hang;
            p.hangAngle = last.hangAngle;
            p.swipe = last.swipe;
            p.belly = last.belly;
            p.pedal = pedal;
            p.kick = last.kick;
            p.breathe = (float)Math.Sin(time * (shown == FoxWholePose.sleep ? 1.5 : 2.2));
            p.look = shown == FoxWholePose.sleep ? 0 : look + 0.03f * (float)Math.Sin(time * 0.8) * (1 - walkAmount);
            if (laughAmount > 0.5f || last.mouthOpen)
                p.head = FoxHead.laugh;
            else if (last.eyesClosed || (blink > 0 && blink < 1))
                p.head = FoxHead.closed;
            else
                p.head = FoxHead.open;
            p.tail = new List<float>(tail);
            // The swap happens at the bottom of the squash.
            p.whole = shownAmount >= 0.5f ? shown : null;
            p.squash = MathF.Sin(SwiftMath.floatPi * shownAmount);
            return p;
        }
    }
}
