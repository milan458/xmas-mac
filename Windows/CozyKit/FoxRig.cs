// Twin of Sources/CozyKit/FoxRig.swift

using System.Runtime.InteropServices;

namespace CozyKit;

/// Which of the three drawn heads the fox wears.
public enum FoxHead
{
    open, closed, laugh,
}

/// A whole drawn pose, shown instead of the jointed puppet.
public enum FoxWholePose
{
    sit, sleep,
}

/// Everything the rig needs to draw one frame of the fox.
/// A struct as in Swift. `tail` is a list, so give a copy a new list before changing its joints.
public struct FoxPose : IEquatable<FoxPose>
{
    /// 0 standing still ... 1 a full walking stride.
    public float walkAmount = 0;
    /// Where in the walk cycle the fox is, 0..<1.
    public float phase = 0;
    /// How long a stride is, against a walk: above 1 he trots.
    public float strideScale = 1;
    /// 0 ... 1, chest down and rump up: a stretch, or a bow to play.
    public float bow = 0;
    /// 0 ... 1, shaking himself off, and where in the shake he is (radians).
    public float shake = 0;
    public float shakePhase = 0;
    /// 0 ... 1, held up by the scruff: legs hang straight down. `hangAngle` is the turn the caller gives
    /// the whole fox (clockwise, radians), so the legs can hang plumb whatever it is.
    public float hang = 0;
    public float hangAngle = 0;
    /// 0...1: the near front paw reaching out and up (batting at something).
    public float swipe = 0;
    /// How many tails he has (his skin): 1 to 9, fanned out behind him.
    public int tails = 1;
    /// 0 upright ... 1 crouched to jump or just landed.
    public float crouch = 0;
    /// 0 on the ground ... 1 legs reaching out in a jump.
    public float air = 0;
    /// The body's turn about the hip (radians, clockwise on screen: nose down).
    public float tilt = 0;
    /// -1...1, a slow breath.
    public float breathe = 0;
    /// The head's turn about the neck (radians, clockwise on screen: looking down).
    public float look = 0;
    public FoxHead head = FoxHead.open;
    /// The tail's joints, from the base up (radians, clockwise on screen: leaning back).
    public List<float> tail = Enumerable.Repeat(0f, FoxRig.tailJoints).ToList();
    /// A whole drawn pose instead of the puppet.
    public FoxWholePose? whole = null;
    /// 0...1, the quick squash while switching between the puppet and a whole pose.
    public float squash = 0;
    /// 0...1, turning round to face the other way: each part turns about his middle in its own time,
    /// the head first, then the body and legs, the tails last. At 1 he is drawn facing the other way.
    public float turn = 0;
    /// Over onto his back, in drawn stages: 0 on his feet, 1 flopped on his side, 2 belly up with his
    /// legs in the air. Between them he passes through crouched low and half over (see `FoxRig.roll`).
    public float belly = 0;
    /// Where the legs are in their paddling, on his back (radians).
    public float pedal = 0;
    /// 0...1, on his back hugging a snowball: the hind legs drawn up to it, bunny-kicking.
    public float kick = 0;

    public FoxPose() { }

    public bool Equals(FoxPose o) =>
        walkAmount == o.walkAmount && phase == o.phase && strideScale == o.strideScale && bow == o.bow
        && shake == o.shake && shakePhase == o.shakePhase && hang == o.hang && hangAngle == o.hangAngle
        && swipe == o.swipe && tails == o.tails && crouch == o.crouch && air == o.air && tilt == o.tilt
        && breathe == o.breathe && look == o.look && head == o.head
        && (tail ?? []).SequenceEqual(o.tail ?? []) && whole == o.whole && squash == o.squash
        && turn == o.turn && belly == o.belly && pedal == o.pedal && kick == o.kick;

    public override bool Equals(object? o) => o is FoxPose p && Equals(p);
    public override int GetHashCode() => HashCode.Combine(walkAmount, phase, whole, belly, turn, head);
    public static bool operator ==(FoxPose a, FoxPose b) => a.Equals(b);
    public static bool operator !=(FoxPose a, FoxPose b) => !a.Equals(b);
}

/// One textured quad of the fox, in fox space: pixels of the drawing, y down, origin on the ground
/// under the fox's middle. The caller scales, mirrors and flips it onto the screen.
public record struct FoxQuad
{
    /// Source rectangle in `fox_atlas.png`: x, y, width, height (pixels, y down).
    public Float4 atlas;
    public Float2 center;
    public Float2 size;
    /// Clockwise on screen (fox space is y down).
    public float rotation;
    /// Which part of him it is. A negative `size.x` means the picture is drawn mirrored.
    public FoxPart part;

    public FoxQuad(Float4 atlas, Float2 center, Float2 size, float rotation, FoxPart part = FoxPart.body)
    {
        this.atlas = atlas;
        this.center = center;
        this.size = size;
        this.rotation = rotation;
        this.part = part;
    }
}

public enum FoxPart : byte
{
    body, head, tail, nearLeg, farLeg, picture,
}

/// The cartoon fox's puppet: legs and tail bend along their centre lines (drawn as thin slices, each
/// turned by the angle at its height), legs reach their paws with two-bone IK, and the head turns about
/// the neck. Sitting and sleeping are whole drawn pictures. Mirrors docs/prototypes/fox-cartoon.html.
public static class FoxRig
{
    public const int tailJoints = 6;
    /// Stride length, share of the cycle a paw is on the ground, and how high a paw lifts (fox pixels).
    public const float stride = 46;
    public const float stance = 0.6f;
    public const float lift = 13;
    /// Rows of the picture in each slice of a bending leg or tail.
    public const float sliceRows = 2;

    /// Height of the standing fox from the tips of its ears to the ground (fox pixels).
    public static readonly float standingHeight = FoxRigData.origin.y - 16;

    // MARK: Geometry

    internal static Float2 F(Float2 p) => p - FoxRigData.origin;

    internal static Float2 rotate(Float2 v, float a)
    {
        float c = MathF.Cos(a), s = MathF.Sin(a);
        return new Float2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    internal static float angle(Float2 v) => MathF.Atan2(v.y, v.x);

    internal static float length(Float2 v) => MathF.Sqrt(v.x * v.x + v.y * v.y);

    internal static float smooth(float a, float b, float x)
    {
        var t = Math.Min(Math.Max((x - a) / (b - a), 0), 1);
        return t * t * (3 - 2 * t);
    }

    /// A leg ready for solving: its joints on the standing fox and its bone lengths.
    internal readonly struct LegRig
    {
        public readonly FoxRigData.Leg data;
        public readonly Float2 at;
        public readonly Float2 top, knee, ankle;
        public readonly float a, b;
        /// Rest angles of the two bones.
        public readonly float u0, l0;
        /// Which way the joint bends, as drawn.
        public readonly float bend;

        public LegRig(FoxRigData.Leg d)
        {
            var origin = F(d.piece.at);
            Float2 point(float row) => origin + new Float2(d.centre[(int)row.rounded()], row);
            Float2 t = point(d.topRow), k = point(d.kneeRow), f = point(d.ankleRow);
            var cross = (f.x - t.x) * (k.y - t.y) - (f.y - t.y) * (k.x - t.x);
            data = d;
            at = origin;
            top = t; knee = k; ankle = f;
            a = length(k - t); b = length(f - k);
            u0 = angle(k - t); l0 = angle(f - k);
            bend = cross == 0 ? (d.front ? -1 : 1) : (cross > 0 ? 1 : -1);
        }
    }

    internal static readonly List<LegRig> legs = FoxRigData.legs.Select(d => new LegRig(d)).ToList();

    /// The body's pose: a turn about the hip and an offset.
    internal struct Body
    {
        public float rotation;
        public Float2 offset;

        public Body(float rotation, Float2 offset) { this.rotation = rotation; this.offset = offset; }

        public readonly Float2 point(Float2 p)
        {
            var hip = F(FoxRigData.hip);
            return hip + rotate(p - hip, rotation) + offset;
        }
    }

    internal static Body body(FoxPose p)
    {
        var bob = p.walkAmount * p.strideScale * 2.4f * MathF.Abs(MathF.Sin(p.phase * SwiftMath.floatPi * 2));
        var shake = p.shake * MathF.Sin(p.shakePhase);
        return new Body(rotation: p.tilt + 0.04f * p.crouch + 0.3f * p.bow + 0.05f * shake,
                        offset: new Float2(2.5f * shake, 14 * p.crouch - bob + 0.32f * p.breathe + 3 * p.bow
                                                         - 2 * p.shake * MathF.Abs(MathF.Cos(p.shakePhase))));
    }

    /// Where a leg's paw goes this frame (relative to where it stands at rest), and the paw's angle.
    internal static (Float2 offset, float paw) gait(LegRig leg, FoxPose p)
    {
        var amount = p.walkAmount;
        if (!(amount > 0.001f)) return (Float2.zero, 0);
        var phi = (p.phase + leg.data.gait) % 1;
        var st = stride * amount * p.strideScale;
        var front = leg.data.front;
        if (phi < stance)
        {
            var u0 = phi / stance;
            float paw = u0 > 0.8f ? (front ? -0.25f : 0.35f) * amount * (u0 - 0.8f) / 0.2f : 0;
            return (new Float2(st / 2 - u0 * st, 0), paw);
        }
        var u = (phi - stance) / (1 - stance);
        var e = u * u * (3 - 2 * u);
        var up = MathF.Sin(SwiftMath.floatPi * u);
        return (new Float2(-st / 2 + e * st, -(lift + (front ? 4 : 0)) * amount * up * (0.6f + 0.4f * p.strideScale)),
                (front ? -0.9f : 0.7f) * amount * MathF.Sin(SwiftMath.floatPi * MathF.Pow(u, 0.75f)));
    }

    internal struct SolvedLeg
    {
        public Float2 top, knee, foot;
        public float upper, lower, paw;
    }

    internal static (Float2 knee, Float2 foot) ik(Float2 j, Float2 t, float a, float b, float bend)
    {
        var d = t - j;
        var dist = Math.Min(Math.Max(length(d), 0.01f), a + b - 0.3f);
        var dir = angle(d);
        var k = MathF.Acos(Math.Min(Math.Max((a * a + dist * dist - b * b) / (2 * a * dist), -1), 1));
        var knee = j + new Float2(MathF.Cos(dir + bend * k), MathF.Sin(dir + bend * k)) * a;
        return (knee, j + new Float2(MathF.Cos(dir), MathF.Sin(dir)) * dist);
    }

    internal static SolvedLeg solve(LegRig leg, FoxPose p, Body body)
    {
        var top = body.point(leg.top);
        var g = gait(leg, p);
        var target = leg.ankle + g.offset;
        var paw = g.paw;
        if (p.air > 0)
        {
            var reach = leg.data.front ? new Float2(34, -18) : new Float2(-34, -10);
            var air = top + (leg.ankle - leg.top) + reach;
            target += (air - target) * p.air;
            paw += ((leg.data.front ? 0.5f : 0.9f) - paw) * p.air;
        }
        if (p.swipe > 0 && leg.data.front && !leg.data.far)
        {
            // Batting: the near front paw goes out and up, the paw turned down.
            target += new Float2(48, -40) * p.swipe;
            paw += (0.75f - paw) * p.swipe;
        }
        if (p.belly > 0)
        {
            // On his back: legs folded a little, paws curled, paddling in the air.
            var fold = top + (leg.ankle - leg.top) * 0.74f;
            var circle = new Float2(MathF.Cos(p.pedal + leg.data.gait * 2 * SwiftMath.floatPi),
                                    MathF.Sin(p.pedal + leg.data.gait * 2 * SwiftMath.floatPi)) * 9;
            var w = smooth(0, 0.6f, p.belly);
            target += (fold + circle - target) * w;
            paw += ((leg.data.front ? 0.7f : 0.9f) - paw) * w;
        }
        if (p.hang > 0)
        {
            // Plumb: straight down on screen, slightly apart, a little short of full stretch.
            var down = rotate(new Float2(leg.data.front ? 3 : -3, (leg.a + leg.b) * 0.97f), -p.hangAngle);
            target += (top + down - target) * p.hang;
            paw += (0.35f - paw) * p.hang;
        }
        else
        {
            target.y = Math.Min(target.y, leg.ankle.y);
        }
        var s = ik(top, target, leg.a, leg.b, bend: leg.bend);
        return new SolvedLeg
        {
            top = top, knee = s.knee, foot = s.foot,
            upper = angle(s.knee - top) - leg.u0, lower = angle(s.foot - s.knee) - leg.l0, paw = paw,
        };
    }

    // MARK: Slices

    /// Slices of a picture bent along its centre line. `angleAt(row)` gives each row's turn; the slices
    /// are laid end to end from `anchorRow`, which sits at `anchor`.
    internal static void bend(FoxRigData.Piece piece, List<float> centre, float anchorRow, Float2 anchor,
                              Func<float, float> angleAt, List<FoxQuad> into)
    {
        float h = sliceRows, rows = piece.atlas.w, width = piece.atlas.z;
        float cc(float y) => centre[Math.Min(Math.Max((int)y.rounded(), 0), centre.Count - 1)];
        var kMin = (int)MathF.Floor(-anchorRow / h) - 1;
        var kMax = (int)MathF.Ceiling((rows - anchorRow) / h);
        var pos = new Dictionary<int, Float2>();
        pos[0] = anchor;
        if (kMax > 0)
        {
            for (var k1 = 0; k1 < kMax; k1++)
            {
                var y = anchorRow + k1 * h;
                pos[k1 + 1] = pos[k1] + rotate(new Float2(cc(y + h) - cc(y), h), angleAt(y));
            }
        }
        var k = 0;
        while (k > kMin)
        {
            var y = anchorRow + k * h;
            pos[k - 1] = pos[k] - rotate(new Float2(cc(y) - cc(y - h), h), angleAt(y - h));
            k -= 1;
        }
        var fillers = new List<FoxQuad>();
        var slices = new List<FoxQuad>();
        for (var k2 = kMin; k2 <= kMax; k2++)
        {
            var y = anchorRow + k2 * h;
            if (!(y + h >= 0 && y < rows && pos.TryGetValue(k2, out var p))) continue;
            var rot = angleAt(y);
            var turn = MathF.Abs(angleAt(y + h) - rot);
            // Slices that keep the same angle meet exactly; where they turn, they share a row.
            float sy = Math.Max(0, y), sh = Math.Min(rows, y + h + (turn < 0.0005f ? 0 : 1)) - sy;
            if (!(sh > 0)) continue;
            // The slice spans x from -cc(y) to width - cc(y), and y from sy - y to sy - y + sh, around p.
            var local = new Float2(width / 2 - cc(y), sy - y + sh / 2);
            slices.Add(new FoxQuad(atlas: new Float4(piece.atlas.x, piece.atlas.y + sy, width, sh),
                                   center: p + rotate(local, rot), size: new Float2(width, sh), rotation: rot));
            // Where the next slice turns away, a wedge opens on the outer edge. Its first row, stretched
            // down at this slice's angle and drawn behind the slices, fills it with the right colours.
            var reach = Math.Min(12, MathF.Ceiling(turn * width / 2));
            var row = y + h;
            if (turn >= 0.0005f && row >= 0 && row < rows && reach >= 1)
            {
                var c = new Float2(width / 2 - cc(y), h - 0.25f + (reach + 0.25f) / 2);
                fillers.Add(new FoxQuad(atlas: new Float4(piece.atlas.x, piece.atlas.y + row + 0.4f, width, 0.2f),
                                        center: p + rotate(c, rot), size: new Float2(width, reach + 0.25f), rotation: rot));
            }
        }
        into.AddRange(fillers);
        into.AddRange(slices);
    }

    internal static FoxQuad whole(FoxRigData.Piece piece, Float2 at, float rotation = 0, Float2? pivot = null)
    {
        var size = new Float2(piece.atlas.z, piece.atlas.w);
        var center = at + size / 2;
        if (pivot is { } pv) center = pv + rotate(center - pv, rotation);
        return new FoxQuad(atlas: piece.atlas, center: center, size: size, rotation: rotation);
    }

    internal static FoxRigData.Piece headPiece(FoxHead h) => h switch
    {
        FoxHead.open => FoxRigData.headOpen,
        FoxHead.closed => FoxRigData.headClosed,
        _ => FoxRigData.headLaugh,
    };

    private static void setPart(List<FoxQuad> list, int from, FoxPart part)
    {
        var span = CollectionsMarshal.AsSpan(list);
        for (var i = from; i < span.Length; i++) span[i].part = part;
    }

    private static void scale(List<FoxQuad> list, int from, Float2 s)
    {
        var span = CollectionsMarshal.AsSpan(list);
        for (var i = from; i < span.Length; i++)
        {
            span[i].center *= s;
            span[i].size *= s;
        }
    }

    // MARK: Frame

    /// The quads for one frame, back to front.
    public static List<FoxQuad> quads(FoxPose p)
    {
        var @out = new List<FoxQuad>(420);
        switch (p.whole)
        {
            case FoxWholePose.sit:
            {
                var at = F(new Float2(FoxRigData.headOpen.at.x - FoxRigData.sitHead.x, FoxRigData.origin.y - FoxRigData.sitBottom));
                // Extra tails stand up in a fan behind his back; the picture's own tail wraps round his paws.
                if (p.tails > 1)
                    extraTails(p.tails - 1, anchor: at + sitTailBase, from: -1.25f, to: 0.15f, into: @out);
                setPart(@out, 0, FoxPart.tail);
                var picture = breathing(whole(FoxRigData.sit, at: at), amount: 0.008f * p.breathe);
                picture.part = FoxPart.picture;
                @out.Add(picture);
                var headAt = at + FoxRigData.sitHead;
                var pivot = headAt + (FoxRigData.neck - FoxRigData.headOpen.at);
                var head = whole(headPiece(p.head), at: headAt, rotation: p.look, pivot: pivot);
                head.part = FoxPart.head;
                @out.Add(head);
                break;
            }
            case FoxWholePose.sleep:
            {
                var x = FoxRigData.origin.x - (FoxRigData.sleepLeft + FoxRigData.sleepRight) / 2;
                var at = F(new Float2(x, FoxRigData.origin.y - FoxRigData.sleepBottom));
                // Asleep, the extra tails lie in a fan over his back.
                if (p.tails > 1)
                    extraTails(p.tails - 1, anchor: at + sleepTailBase, from: 1.0f, to: 1.95f, into: @out);
                setPart(@out, 0, FoxPart.tail);
                var picture = breathing(whole(FoxRigData.sleep, at: at), amount: 0.018f * p.breathe);
                picture.part = FoxPart.picture;
                @out.Add(picture);
                break;
            }
            case null:
                if (p.belly > 0) roll(p, into: @out); else puppet(p, into: @out);
                break;
        }
        if (p.squash > 0)
            scale(@out, 0, new Float2(1 + 0.06f * p.squash, 1 - 0.12f * p.squash));
        if (p.turn > 0)
        {
            var u = Math.Min(p.turn, 1);
            if (p.whole == null && p.belly == 0 && MathF.Abs(u - 0.5f) < frontHalf)
                @out = [facingYou(u)];
            else
                turnRound(@out, u);
        }
        return @out;
    }

    // MARK: Turning in depth

    /// How far through its own part of a turn each part is (0...1), given the whole turn's progress: the
    /// head leads and the tails follow, so he never goes flat all at once.
    internal static float stagger(FoxPart part, float u, Dictionary<FoxPart, float> lead, float spread)
    {
        var start = lead.GetValueOrDefault(part, 0);
        return smooth(0, 1, (u - start) / (1 - spread));
    }

    /// A part seen as it turns: its width (or height) shrinks with the cosine of the angle, but never
    /// below its depth, then it is seen from the other side.
    internal static float foreshorten(float u, float depth)
    {
        var k = MathF.Cos(SwiftMath.floatPi * u);
        return k >= 0 ? Math.Max(k, depth) : Math.Min(k, -depth);
    }

    /// Mirrors a quad's picture: a negative width.
    internal static FoxQuad mirrored(FoxQuad q)
    {
        q.size.x = -q.size.x;
        return q;
    }

    private static readonly Dictionary<FoxPart, float> turnLead = new()
    {
        [FoxPart.head] = 0, [FoxPart.body] = 0.12f, [FoxPart.picture] = 0.12f,
        [FoxPart.nearLeg] = 0.18f, [FoxPart.farLeg] = 0.2f, [FoxPart.tail] = 0.32f,
    };

    private static readonly Dictionary<FoxPart, float> turnThick = new()
    {
        [FoxPart.head] = 0.62f, [FoxPart.body] = 0.5f, [FoxPart.picture] = 0.5f,
        [FoxPart.nearLeg] = 0.85f, [FoxPart.farLeg] = 0.85f, [FoxPart.tail] = 0.72f,
    };

    /// Turning round about his middle (a vertical line through the origin). Where each part is moves with
    /// the cosine of the angle, as points on a turning body do; how wide each part is drawn shrinks far
    /// less, because the parts are round: legs and the bushy tail are as wide from the front as from the
    /// side, and the body and head keep their thickness.
    internal static void turnRound(List<FoxQuad> @out, float u)
    {
        var dip = 6 * MathF.Sin(SwiftMath.floatPi * u);
        for (var i = 0; i < @out.Count; i++)
        {
            var q = @out[i];
            var v = stagger(q.part, u, lead: turnLead, spread: 0.32f);
            var at = foreshorten(v, depth: 0.22f);
            var wide = foreshorten(v, depth: turnThick.GetValueOrDefault(q.part, 0.6f));
            var n = q;
            n.center.x = q.center.x * at;
            n.center.y = q.center.y + dip;
            n.size.x = q.size.x * MathF.Abs(wide);
            // The direction along the quad, squeezed sideways, then mirrored if seen from the other side.
            n.rotation = MathF.Atan2(MathF.Sin(q.rotation), MathF.Cos(q.rotation) * MathF.Abs(wide));
            if (wide < 0)
            {
                n.rotation = -n.rotation;
                n = mirrored(n);
            }
            @out[i] = n;
        }
    }

    /// The lowest point of a quad (fox space, y down).
    internal static float bottom(FoxQuad q) =>
        q.center.y + MathF.Abs(q.size.x / 2 * MathF.Sin(q.rotation)) + MathF.Abs(q.size.y / 2 * MathF.Cos(q.rotation));

    /// Halfway round he is drawn from the front, looking at you, for this much of the turn either side of
    /// the middle: a squeezed side view there reads as a paper cut-out.
    internal const float frontHalf = 0.13f;

    /// The front picture in the middle of a turn: a little narrow as it comes in and goes, full width
    /// when he faces you square on.
    internal static FoxQuad facingYou(float u)
    {
        var k = MathF.Cos(SwiftMath.floatPi / 2 * Math.Min(MathF.Abs(u - 0.5f) / frontHalf, 1));
        var q = picture(FoxRigData.front);
        q.center.x *= 0.8f + 0.2f * k;
        q.size.x *= 0.8f + 0.2f * k;
        q.center.y += 6 * MathF.Sin(SwiftMath.floatPi * u);
        return q;
    }

    /// A whole drawn picture standing on the ground, its middle over the origin.
    internal static FoxQuad picture(FoxRigData.Picture pic)
    {
        var q = whole(pic.piece, at: new Float2(-pic.middle * pic.piece.atlas.z, -pic.bottom));
        q.part = FoxPart.picture;
        return q;
    }

    // MARK: Rolling over

    /// Where the roll changes drawing (`FoxPose.belly`): the crouched puppet to lying on his side, his
    /// side to half over, half over to the puppet on his back.
    public static readonly IReadOnlyList<float> rollSwaps = [0.5f, 1.25f, 1.75f];
    internal const float rollSquashWidth = 0.15f;

    /// 0...1, how squashed he is on the way over: most at each change of drawing, so the change hides
    /// inside a quick squash and stretch and the eye reads one round body turning about its spine.
    public static float rollSquash(float belly) =>
        rollSwaps.Count == 0 ? 0 : rollSwaps.Select(s => 1 - smooth(0, rollSquashWidth, MathF.Abs(belly - s))).Max();

    /// Over onto his back and back again, as drawings: crouched low (the puppet), flopped on his side,
    /// half over, then belly up as a puppet of its own whose hind legs paddle. `tilt` rocks him on the
    /// round of his back.
    internal static void roll(FoxPose p, List<FoxQuad> into)
    {
        var @out = into;
        var b = Math.Min(Math.Max(p.belly, 0), 2);
        var first = @out.Count;
        if (b < rollSwaps[0])
            puppet(p, into: @out);
        else if (b < rollSwaps[1])
            @out.Add(picture(FoxRigData.side));
        else if (b < rollSwaps[2])
            @out.Add(picture(FoxRigData.over));
        else
            backPuppet(p, into: @out);
        var s = rollSquash(b);
        if (s > 0)
            scale(@out, first, new Float2(1 + 0.12f * s, 1 - 0.38f * s));
        if (b >= rollSwaps[0] && p.tilt != 0)
        {
            var a = p.tilt * (b >= rollSwaps[2] ? 1 : 0.35f);
            var pivot = new Float2(0, -45);
            var span = CollectionsMarshal.AsSpan(@out);
            for (var i = first; i < span.Length; i++)
            {
                span[i].center = pivot + rotate(span[i].center - pivot, a);
                span[i].rotation += a;
            }
        }
    }

    /// Where a hugged snowball rests on him, belly up (fox space): on his tummy, between his front paws
    /// (drawn over it) and his hind feet (kicking it).
    public static Float2 backChest =>
        (new Float2(-FoxRigData.backBodyMiddle, -FoxRigData.backBodyBottom) + new Float2(150, 32)) * backScale;

    /// The belly-up drawing is long (stretched out, head and tail flat on the snow); drawn at this
    /// size it matches the side and half-over pictures it follows.
    internal const float backScale = 0.86f;

    /// Belly up: the body (front paws folded on his chest), the hind legs up in the air and paddling, the
    /// head upside down at the neck, the tail out behind along the snow. His back rests on the ground.
    internal static void backPuppet(FoxPose p, List<FoxQuad> into)
    {
        var @out = into;
        var first = @out.Count;
        var corner = new Float2(-FoxRigData.backBodyMiddle, -FoxRigData.backBodyBottom);
        void joint(FoxRigData.Piece piece, FoxRigData.Joint j, float extra, FoxPart part, bool m = false)
        {
            var size = new Float2(piece.atlas.z, piece.atlas.w);
            var pivot = m ? new Float2(size.x - j.pivot.x, j.pivot.y) : j.pivot;
            var turn = j.turn + extra;
            @out.Add(new FoxQuad(atlas: piece.atlas, center: corner + j.at + rotate(size / 2 - pivot, turn),
                                 size: new Float2(m ? -size.x : size.x, size.y), rotation: turn, part: part));
        }
        var swish = 0.16f * MathF.Sin(p.pedal * 0.5f) + 0.5f * (p.tail.Count > 0 ? p.tail[0] : 0);
        var fan = tailFan(Math.Min(Math.Max(p.tails, 1), 9));
        foreach (var turn in fan)
            joint(FoxRigData.backTail, FoxRigData.backTailJoint, extra: swish + 0.5f * turn, FoxPart.tail, m: true);
        // Paddling, the legs go in turn; kicking a ball they come up to it and kick almost together, harder.
        float reach = 0.75f * p.kick, swing = 0.3f + 0.16f * p.kick;
        joint(FoxRigData.backLegFar, FoxRigData.backFar,
              extra: 0.75f * reach + swing * MathF.Sin(p.pedal + SwiftMath.floatPi * (1 - 0.8f * p.kick)), FoxPart.farLeg);
        var size = new Float2(FoxRigData.backBody.atlas.z, FoxRigData.backBody.atlas.w);
        @out.Add(breathing(new FoxQuad(atlas: FoxRigData.backBody.atlas, center: corner + size / 2, size: size,
                                       rotation: 0, part: FoxPart.body), amount: 0.02f * p.breathe));
        joint(FoxRigData.backLegNear, FoxRigData.backNear, extra: reach + swing * MathF.Sin(p.pedal), FoxPart.nearLeg);
        var head = p.head == FoxHead.open ? FoxRigData.backHeadOpen : FoxRigData.backHeadLaugh;
        joint(head, FoxRigData.backHead, extra: 0.5f * p.look, FoxPart.head);
        // Swift's `defer`: everything drawn here is scaled down to match the pictures before it.
        scale(@out, first, Float2.repeating(backScale));
    }

    /// Where extra tails join the sitting and the sleeping pictures (pixels of those pictures).
    internal static readonly Float2 sitTailBase = new(50, 255);
    internal static readonly Float2 sleepTailBase = new(225, 140);

    /// The spread of `n` tails on the standing fox: turns from the drawn tail (clockwise, leaning back),
    /// the one drawn first first.
    public static List<float> tailFan(int n)
    {
        if (!(n > 1)) return [0];
        var spread = Math.Min((n - 1) * 0.27f, 2.0f);
        var start = -0.7f * Math.Min(1, spread / 1.2f);
        return Enumerable.Range(0, n).Select(i => start + spread * (n - 1 - i) / (float)(n - 1)).ToList();
    }

    /// Unbending tails, their bases at `anchor`, turned evenly from `from` to `to`.
    internal static void extraTails(int n, Float2 anchor, float from, float to, List<FoxQuad> into)
    {
        var @base = FoxRigData.tailBaseRow;
        var foot = new Float2(FoxRigData.tailCentre[(int)@base], @base);
        for (var k = 0; k < n; k++)
        {
            var angle = n == 1 ? (from + to) / 2 : to + (from - to) * k / (float)(n - 1);
            into.Add(whole(FoxRigData.tail, at: anchor - foot, rotation: angle, pivot: anchor));
        }
    }

    /// A picture that breathes: it grows taller by `amount` from the ground up.
    internal static FoxQuad breathing(FoxQuad q, float amount)
    {
        var bottom = q.center.y + q.size.y / 2;
        q.size.y *= 1 + amount;
        q.center.y = bottom - q.size.y / 2;
        return q;
    }

    internal static void puppet(FoxPose p, List<FoxQuad> into)
    {
        var @out = into;
        var body = FoxRig.body(p);
        var solved = legs.Select(l => solve(l, p, body)).ToList();

        // Tail, from its base on the body up to the tip.
        var @base = FoxRigData.tailBaseRow;
        var tailAt = F(FoxRigData.tail.at);
        var anchor = body.point(tailAt + new Float2(FoxRigData.tailCentre[(int)@base], @base));
        var joints = p.tail;
        var mark = @out.Count;
        void tag(FoxPart part)
        {
            setPart(@out, mark, part);
            mark = @out.Count;
        }
        var fan = tailFan(Math.Min(Math.Max(p.tails, 1), 9));
        for (var k = 0; k < fan.Count; k++)
        {
            var turn = fan[k];
            // Each tail sways a little more or less than the next, so they don't move as one.
            float sway = fan.Count == 1 ? 1 : 0.7f + 0.6f * ((k * 0.618f) % 1);
            bend(piece: FoxRigData.tail, centre: FoxRigData.tailCentre, anchorRow: @base, anchor: anchor, angleAt: y =>
            {
                if (!(y < @base)) return body.rotation + turn;
                var f = (@base - y) / @base * (tailJoints - 1);
                var a = body.rotation + turn;
                for (var i = 0; i < Math.Min(tailJoints, joints.Count); i++)
                    a += joints[i] * sway * Math.Min(Math.Max(f - i + 1, 0), 1);
                return a;
            }, into: @out);
        }

        void leg(int i)
        {
            var rig = legs[i];
            var s = solved[i];
            float k = rig.data.kneeRow, a = rig.data.ankleRow;
            bend(piece: rig.data.piece, centre: rig.data.centre, anchorRow: rig.data.topRow, anchor: s.top, angleAt: y =>
            {
                if (y < k - 9) return s.upper;
                if (y < k + 9) return s.upper + (s.lower - s.upper) * smooth(k - 9, k + 9, y);
                if (y < a - 5) return s.lower;
                return s.lower + (s.paw - s.lower) * smooth(a - 5, a + 6, y);
            }, into: @out);
        }
        tag(FoxPart.tail);
        for (var i = 0; i < legs.Count; i++) if (legs[i].data.far) leg(i);
        tag(FoxPart.farLeg);

        var bodyAt = F(FoxRigData.body.at);
        var size = new Float2(FoxRigData.body.atlas.z, FoxRigData.body.atlas.w);
        @out.Add(new FoxQuad(atlas: FoxRigData.body.atlas, center: body.point(bodyAt + size / 2), size: size,
                             rotation: body.rotation));

        tag(FoxPart.body);
        for (var i = 0; i < legs.Count; i++) if (!legs[i].data.far) leg(i);
        tag(FoxPart.nearLeg);

        var neck = F(FoxRigData.neck);
        var neckNow = body.point(neck);
        var nod = p.walkAmount * 0.025f * MathF.Sin(p.phase * SwiftMath.floatPi * 4);
        var headAt = F(FoxRigData.headOpen.at) + (neckNow - neck);
        @out.Add(whole(headPiece(p.head), at: headAt, rotation: body.rotation + p.look + nod, pivot: neckNow));
        tag(FoxPart.head);
    }

    /// Where his mouth is now (fox space): where a carried leaf hangs.
    public static Float2 mouth(FoxPose p)
    {
        var inHead = new Float2(122, 118);
        if (p.whole == null && p.belly >= rollSwaps[0]) return new Float2(112, -70);
        switch (p.whole)
        {
            case FoxWholePose.sit:
            {
                var at = F(new Float2(FoxRigData.headOpen.at.x - FoxRigData.sitHead.x, FoxRigData.origin.y - FoxRigData.sitBottom));
                var headAt = at + FoxRigData.sitHead;
                var pivot = headAt + (FoxRigData.neck - FoxRigData.headOpen.at);
                return pivot + rotate(headAt + inHead - pivot, p.look);
            }
            case FoxWholePose.sleep:
                return new Float2(-70, -40);
            default:
            {
                var body = FoxRig.body(p);
                var neck = F(FoxRigData.neck);
                var neckNow = body.point(neck);
                var headAt = F(FoxRigData.headOpen.at) + (neckNow - neck);
                var nod = p.walkAmount * 0.025f * MathF.Sin(p.phase * SwiftMath.floatPi * 4);
                return neckNow + rotate(headAt + inHead - neckNow, body.rotation + p.look + nod);
            }
        }
    }

    /// Where a leg's paw comes down at the start of its stride (fox space, x along the ground).
    public static float plantX(int leg, FoxPose p) => legs[leg].ankle.x + stride * p.walkAmount * p.strideScale / 2;

    public static int legCount => legs.Count;

    /// The ground under a leg's paw at rest, for tests: where a planted paw stays.
    internal static Float2 restAnkle(int i) => legs[i].ankle;
}
