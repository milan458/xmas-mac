import Foundation

/// Which of the three drawn heads the fox wears.
public enum FoxHead: Sendable, Equatable {
    case open, closed, laugh
}

/// A whole drawn pose, shown instead of the jointed puppet.
public enum FoxWholePose: Sendable, Equatable {
    case sit, sleep
}

/// Everything the rig needs to draw one frame of the fox.
public struct FoxPose: Sendable, Equatable {
    /// 0 standing still ... 1 a full walking stride.
    public var walkAmount: Float = 0
    /// Where in the walk cycle the fox is, 0..<1.
    public var phase: Float = 0
    /// How long a stride is, against a walk: above 1 he trots.
    public var strideScale: Float = 1
    /// 0 ... 1, chest down and rump up: a stretch, or a bow to play.
    public var bow: Float = 0
    /// 0 ... 1, shaking himself off, and where in the shake he is (radians).
    public var shake: Float = 0
    public var shakePhase: Float = 0
    /// 0 ... 1, held up by the scruff: legs hang straight down. `hangAngle` is the turn the caller gives
    /// the whole fox (clockwise, radians), so the legs can hang plumb whatever it is.
    public var hang: Float = 0
    public var hangAngle: Float = 0
    /// 0...1: the near front paw reaching out and up (batting at something).
    public var swipe: Float = 0
    /// How many tails he has (his skin): 1 to 9, fanned out behind him.
    public var tails: Int = 1
    /// 0 upright ... 1 crouched to jump or just landed.
    public var crouch: Float = 0
    /// 0 on the ground ... 1 legs reaching out in a jump.
    public var air: Float = 0
    /// The body's turn about the hip (radians, clockwise on screen: nose down).
    public var tilt: Float = 0
    /// -1...1, a slow breath.
    public var breathe: Float = 0
    /// The head's turn about the neck (radians, clockwise on screen: looking down).
    public var look: Float = 0
    public var head: FoxHead = .open
    /// The tail's joints, from the base up (radians, clockwise on screen: leaning back).
    public var tail: [Float] = Array(repeating: 0, count: FoxRig.tailJoints)
    /// A whole drawn pose instead of the puppet.
    public var whole: FoxWholePose?
    /// 0...1, the quick squash while switching between the puppet and a whole pose.
    public var squash: Float = 0
    /// 0...1, turning round to face the other way: each part turns about his middle in its own time,
    /// the head first, then the body and legs, the tails last. At 1 he is drawn facing the other way.
    public var turn: Float = 0
    /// Over onto his back, in drawn stages: 0 on his feet, 1 flopped on his side, 2 belly up with his
    /// legs in the air. Between them he passes through crouched low and half over (see `FoxRig.roll`).
    public var belly: Float = 0
    /// Where the legs are in their paddling, on his back (radians).
    public var pedal: Float = 0
    /// 0...1, on his back hugging a snowball: the hind legs drawn up to it, bunny-kicking.
    public var kick: Float = 0

    public init() {}
}

/// One textured quad of the fox, in fox space: pixels of the drawing, y down, origin on the ground
/// under the fox's middle. The caller scales, mirrors and flips it onto the screen.
public struct FoxQuad: Sendable, Equatable {
    /// Source rectangle in `fox_atlas.png`: x, y, width, height (pixels, y down).
    public var atlas: SIMD4<Float>
    public var center: SIMD2<Float>
    public var size: SIMD2<Float>
    /// Clockwise on screen (fox space is y down).
    public var rotation: Float
    /// Which part of him it is. A negative `size.x` means the picture is drawn mirrored.
    public var part: FoxPart = .body
}

public enum FoxPart: UInt8, Sendable {
    case body, head, tail, nearLeg, farLeg, picture
}

/// The cartoon fox's puppet: legs and tail bend along their centre lines (drawn as thin slices, each
/// turned by the angle at its height), legs reach their paws with two-bone IK, and the head turns about
/// the neck. Sitting and sleeping are whole drawn pictures. Mirrors docs/prototypes/fox-cartoon.html.
public enum FoxRig {
    public static let tailJoints = 6
    /// Stride length, share of the cycle a paw is on the ground, and how high a paw lifts (fox pixels).
    public static let stride: Float = 46
    public static let stance: Float = 0.6
    public static let lift: Float = 13
    /// Rows of the picture in each slice of a bending leg or tail.
    public static let sliceRows: Float = 2

    /// Height of the standing fox from the tips of its ears to the ground (fox pixels).
    public static let standingHeight: Float = FoxRigData.origin.y - 16

    // MARK: Geometry

    static func F(_ p: SIMD2<Float>) -> SIMD2<Float> { p - FoxRigData.origin }

    static func rotate(_ v: SIMD2<Float>, _ a: Float) -> SIMD2<Float> {
        let c = cos(a), s = sin(a)
        return SIMD2(v.x * c - v.y * s, v.x * s + v.y * c)
    }

    static func angle(_ v: SIMD2<Float>) -> Float { atan2(v.y, v.x) }

    static func length(_ v: SIMD2<Float>) -> Float { (v.x * v.x + v.y * v.y).squareRoot() }

    static func smooth(_ a: Float, _ b: Float, _ x: Float) -> Float {
        let t = min(max((x - a) / (b - a), 0), 1)
        return t * t * (3 - 2 * t)
    }

    /// A leg ready for solving: its joints on the standing fox and its bone lengths.
    struct LegRig {
        let data: FoxRigData.Leg
        let at: SIMD2<Float>
        let top: SIMD2<Float>, knee: SIMD2<Float>, ankle: SIMD2<Float>
        let a: Float, b: Float
        /// Rest angles of the two bones.
        let u0: Float, l0: Float
        /// Which way the joint bends, as drawn.
        let bend: Float

        init(_ d: FoxRigData.Leg) {
            let origin = FoxRig.F(d.piece.at)
            func point(_ row: Float) -> SIMD2<Float> {
                origin + SIMD2(d.centre[Int(row.rounded())], row)
            }
            let t = point(d.topRow), k = point(d.kneeRow), f = point(d.ankleRow)
            let cross = (f.x - t.x) * (k.y - t.y) - (f.y - t.y) * (k.x - t.x)
            data = d
            at = origin
            top = t; knee = k; ankle = f
            a = FoxRig.length(k - t); b = FoxRig.length(f - k)
            u0 = FoxRig.angle(k - t); l0 = FoxRig.angle(f - k)
            bend = cross == 0 ? (d.front ? -1 : 1) : (cross > 0 ? 1 : -1)
        }
    }

    static let legs = FoxRigData.legs.map(LegRig.init)

    /// The body's pose: a turn about the hip and an offset.
    struct Body {
        var rotation: Float
        var offset: SIMD2<Float>
        func point(_ p: SIMD2<Float>) -> SIMD2<Float> {
            let hip = FoxRig.F(FoxRigData.hip)
            return hip + FoxRig.rotate(p - hip, rotation) + offset
        }
    }

    static func body(_ p: FoxPose) -> Body {
        let bob = p.walkAmount * p.strideScale * 2.4 * abs(sin(p.phase * .pi * 2))
        let shake = p.shake * sin(p.shakePhase)
        return Body(rotation: p.tilt + 0.04 * p.crouch + 0.3 * p.bow + 0.05 * shake,
                    offset: SIMD2(2.5 * shake, 14 * p.crouch - bob + 0.32 * p.breathe + 3 * p.bow
                                  - 2 * p.shake * abs(cos(p.shakePhase))))
    }

    /// Where a leg's paw goes this frame (relative to where it stands at rest), and the paw's angle.
    static func gait(_ leg: LegRig, _ p: FoxPose) -> (offset: SIMD2<Float>, paw: Float) {
        let amount = p.walkAmount
        guard amount > 0.001 else { return (.zero, 0) }
        let phi = (p.phase + leg.data.gait).truncatingRemainder(dividingBy: 1)
        let st = stride * amount * p.strideScale
        let front = leg.data.front
        if phi < stance {
            let u = phi / stance
            let paw: Float = u > 0.8 ? (front ? -0.25 : 0.35) * amount * (u - 0.8) / 0.2 : 0
            return (SIMD2(st / 2 - u * st, 0), paw)
        }
        let u = (phi - stance) / (1 - stance)
        let e = u * u * (3 - 2 * u)
        let up = sin(Float.pi * u)
        return (SIMD2(-st / 2 + e * st, -(lift + (front ? 4 : 0)) * amount * up * (0.6 + 0.4 * p.strideScale)),
                (front ? -0.9 : 0.7) * amount * sin(Float.pi * pow(u, 0.75)))
    }

    struct SolvedLeg {
        var top: SIMD2<Float>, knee: SIMD2<Float>, foot: SIMD2<Float>
        var upper: Float, lower: Float, paw: Float
    }

    static func ik(_ j: SIMD2<Float>, _ t: SIMD2<Float>, _ a: Float, _ b: Float, bend: Float) -> (knee: SIMD2<Float>, foot: SIMD2<Float>) {
        let d = t - j
        let dist = min(max(length(d), 0.01), a + b - 0.3)
        let dir = angle(d)
        let k = acos(min(max((a * a + dist * dist - b * b) / (2 * a * dist), -1), 1))
        let knee = j + SIMD2(cos(dir + bend * k), sin(dir + bend * k)) * a
        return (knee, j + SIMD2(cos(dir), sin(dir)) * dist)
    }

    static func solve(_ leg: LegRig, _ p: FoxPose, _ body: Body) -> SolvedLeg {
        let top = body.point(leg.top)
        let g = gait(leg, p)
        var target = leg.ankle + g.offset
        var paw = g.paw
        if p.air > 0 {
            let reach: SIMD2<Float> = leg.data.front ? SIMD2(34, -18) : SIMD2(-34, -10)
            let air = top + (leg.ankle - leg.top) + reach
            target += (air - target) * p.air
            paw += ((leg.data.front ? 0.5 : 0.9) - paw) * p.air
        }
        if p.swipe > 0, leg.data.front, !leg.data.far {
            // Batting: the near front paw goes out and up, the paw turned down.
            target += SIMD2<Float>(48, -40) * p.swipe
            paw += (0.75 - paw) * p.swipe
        }
        if p.belly > 0 {
            // On his back: legs folded a little, paws curled, paddling in the air.
            let fold = top + (leg.ankle - leg.top) * 0.74
            let circle = SIMD2(cos(p.pedal + leg.data.gait * 2 * .pi), sin(p.pedal + leg.data.gait * 2 * .pi)) * 9
            let w = smooth(0, 0.6, p.belly)
            target += (fold + circle - target) * w
            paw += ((leg.data.front ? 0.7 : 0.9) - paw) * w
        }
        if p.hang > 0 {
            // Plumb: straight down on screen, slightly apart, a little short of full stretch.
            let down = rotate(SIMD2(leg.data.front ? 3 : -3, (leg.a + leg.b) * 0.97), -p.hangAngle)
            target += (top + down - target) * p.hang
            paw += (0.35 - paw) * p.hang
        } else {
            target.y = min(target.y, leg.ankle.y)
        }
        let s = ik(top, target, leg.a, leg.b, bend: leg.bend)
        return SolvedLeg(top: top, knee: s.knee, foot: s.foot,
                         upper: angle(s.knee - top) - leg.u0, lower: angle(s.foot - s.knee) - leg.l0, paw: paw)
    }

    // MARK: Slices

    /// Slices of a picture bent along its centre line. `angleAt(row)` gives each row's turn; the slices
    /// are laid end to end from `anchorRow`, which sits at `anchor`.
    static func bend(piece: FoxRigData.Piece, centre: [Float], anchorRow: Float, anchor: SIMD2<Float>,
                     angleAt: (Float) -> Float, into out: inout [FoxQuad]) {
        let h = sliceRows, rows = piece.atlas.w, width = piece.atlas.z
        func cc(_ y: Float) -> Float { centre[min(max(Int(y.rounded()), 0), centre.count - 1)] }
        let kMin = Int((-anchorRow / h).rounded(.down)) - 1
        let kMax = Int(((rows - anchorRow) / h).rounded(.up))
        var pos = [Int: SIMD2<Float>]()
        pos[0] = anchor
        if kMax > 0 {
            for k in 0..<kMax {
                let y = anchorRow + Float(k) * h
                pos[k + 1] = pos[k]! + rotate(SIMD2(cc(y + h) - cc(y), h), angleAt(y))
            }
        }
        var k = 0
        while k > kMin {
            let y = anchorRow + Float(k) * h
            pos[k - 1] = pos[k]! - rotate(SIMD2(cc(y) - cc(y - h), h), angleAt(y - h))
            k -= 1
        }
        var fillers: [FoxQuad] = []
        var slices: [FoxQuad] = []
        for k in kMin...kMax {
            let y = anchorRow + Float(k) * h
            guard y + h >= 0, y < rows, let p = pos[k] else { continue }
            let rot = angleAt(y)
            let turn = abs(angleAt(y + h) - rot)
            // Slices that keep the same angle meet exactly; where they turn, they share a row.
            let sy = max(0, y), sh = min(rows, y + h + (turn < 0.0005 ? 0 : 1)) - sy
            guard sh > 0 else { continue }
            // The slice spans x from -cc(y) to width - cc(y), and y from sy - y to sy - y + sh, around p.
            let local = SIMD2(width / 2 - cc(y), sy - y + sh / 2)
            slices.append(FoxQuad(atlas: SIMD4(piece.atlas.x, piece.atlas.y + sy, width, sh),
                                  center: p + rotate(local, rot), size: SIMD2(width, sh), rotation: rot))
            // Where the next slice turns away, a wedge opens on the outer edge. Its first row, stretched
            // down at this slice's angle and drawn behind the slices, fills it with the right colours.
            let reach = min(12, (turn * width / 2).rounded(.up))
            let row = y + h
            if turn >= 0.0005, row >= 0, row < rows, reach >= 1 {
                let c = SIMD2(width / 2 - cc(y), h - 0.25 + (reach + 0.25) / 2)
                fillers.append(FoxQuad(atlas: SIMD4(piece.atlas.x, piece.atlas.y + row + 0.4, width, 0.2),
                                       center: p + rotate(c, rot), size: SIMD2(width, reach + 0.25), rotation: rot))
            }
        }
        out += fillers
        out += slices
    }

    static func whole(_ piece: FoxRigData.Piece, at: SIMD2<Float>, rotation: Float = 0,
                      pivot: SIMD2<Float>? = nil) -> FoxQuad {
        let size = SIMD2(piece.atlas.z, piece.atlas.w)
        var center = at + size / 2
        if let pivot { center = pivot + rotate(center - pivot, rotation) }
        return FoxQuad(atlas: piece.atlas, center: center, size: size, rotation: rotation)
    }

    static func headPiece(_ h: FoxHead) -> FoxRigData.Piece {
        switch h {
        case .open: return FoxRigData.headOpen
        case .closed: return FoxRigData.headClosed
        case .laugh: return FoxRigData.headLaugh
        }
    }

    // MARK: Frame

    /// The quads for one frame, back to front.
    public static func quads(_ p: FoxPose) -> [FoxQuad] {
        var out: [FoxQuad] = []
        out.reserveCapacity(420)
        switch p.whole {
        case .sit?:
            let at = F(SIMD2(FoxRigData.headOpen.at.x - FoxRigData.sitHead.x, FoxRigData.origin.y - FoxRigData.sitBottom))
            // Extra tails stand up in a fan behind his back; the picture's own tail wraps round his paws.
            if p.tails > 1 {
                extraTails(p.tails - 1, anchor: at + sitTailBase, from: -1.25, to: 0.15, into: &out)
            }
            for i in out.indices { out[i].part = .tail }
            var picture = breathing(whole(FoxRigData.sit, at: at), amount: 0.008 * p.breathe)
            picture.part = .picture
            out.append(picture)
            let headAt = at + FoxRigData.sitHead
            let pivot = headAt + (FoxRigData.neck - FoxRigData.headOpen.at)
            var head = whole(headPiece(p.head), at: headAt, rotation: p.look, pivot: pivot)
            head.part = .head
            out.append(head)
        case .sleep?:
            let x = FoxRigData.origin.x - (FoxRigData.sleepLeft + FoxRigData.sleepRight) / 2
            let at = F(SIMD2(x, FoxRigData.origin.y - FoxRigData.sleepBottom))
            // Asleep, the extra tails lie in a fan over his back.
            if p.tails > 1 {
                extraTails(p.tails - 1, anchor: at + sleepTailBase, from: 1.0, to: 1.95, into: &out)
            }
            for i in out.indices { out[i].part = .tail }
            var picture = breathing(whole(FoxRigData.sleep, at: at), amount: 0.018 * p.breathe)
            picture.part = .picture
            out.append(picture)
        case nil:
            if p.belly > 0 { roll(p, into: &out) } else { puppet(p, into: &out) }
        }
        if p.squash > 0 {
            let s = SIMD2<Float>(1 + 0.06 * p.squash, 1 - 0.12 * p.squash)
            for i in out.indices {
                out[i].center *= s
                out[i].size *= s
            }
        }
        if p.turn > 0 {
            let u = min(p.turn, 1)
            if p.whole == nil, p.belly == 0, abs(u - 0.5) < frontHalf {
                out = [facingYou(u)]
            } else {
                turnRound(&out, u)
            }
        }
        return out
    }

    // MARK: Turning in depth

    /// How far through its own part of a turn each part is (0...1), given the whole turn's progress: the
    /// head leads and the tails follow, so he never goes flat all at once.
    static func stagger(_ part: FoxPart, _ u: Float, lead: [FoxPart: Float], spread: Float) -> Float {
        let start = lead[part] ?? 0
        return smooth(0, 1, (u - start) / (1 - spread))
    }

    /// A part seen as it turns: its width (or height) shrinks with the cosine of the angle, but never
    /// below its depth, then it is seen from the other side.
    static func foreshorten(_ u: Float, depth: Float) -> Float {
        let k = cos(Float.pi * u)
        return k >= 0 ? max(k, depth) : min(k, -depth)
    }

    /// Mirrors a quad's picture: a negative width.
    static func mirrored(_ q: FoxQuad) -> FoxQuad {
        var q = q
        q.size.x = -q.size.x
        return q
    }

    /// Turning round about his middle (a vertical line through the origin). Where each part is moves with
    /// the cosine of the angle, as points on a turning body do; how wide each part is drawn shrinks far
    /// less, because the parts are round: legs and the bushy tail are as wide from the front as from the
    /// side, and the body and head keep their thickness.
    static func turnRound(_ out: inout [FoxQuad], _ u: Float) {
        let lead: [FoxPart: Float] = [.head: 0, .body: 0.12, .picture: 0.12, .nearLeg: 0.18, .farLeg: 0.2, .tail: 0.32]
        let thick: [FoxPart: Float] = [.head: 0.62, .body: 0.5, .picture: 0.5, .nearLeg: 0.85, .farLeg: 0.85, .tail: 0.72]
        let dip = 6 * sin(Float.pi * u)
        for i in out.indices {
            let q = out[i]
            let v = stagger(q.part, u, lead: lead, spread: 0.32)
            let at = foreshorten(v, depth: 0.22)
            let wide = foreshorten(v, depth: thick[q.part] ?? 0.6)
            var n = q
            n.center.x = q.center.x * at
            n.center.y = q.center.y + dip
            n.size.x = q.size.x * abs(wide)
            // The direction along the quad, squeezed sideways, then mirrored if seen from the other side.
            n.rotation = atan2(sin(q.rotation), cos(q.rotation) * abs(wide))
            if wide < 0 {
                n.rotation = -n.rotation
                n = mirrored(n)
            }
            out[i] = n
        }
    }

    /// The lowest point of a quad (fox space, y down).
    static func bottom(_ q: FoxQuad) -> Float {
        q.center.y + abs(q.size.x / 2 * sin(q.rotation)) + abs(q.size.y / 2 * cos(q.rotation))
    }

    /// Halfway round he is drawn from the front, looking at you, for this much of the turn either side of
    /// the middle: a squeezed side view there reads as a paper cut-out.
    static let frontHalf: Float = 0.13

    /// The front picture in the middle of a turn: a little narrow as it comes in and goes, full width
    /// when he faces you square on.
    static func facingYou(_ u: Float) -> FoxQuad {
        let k = cos(Float.pi / 2 * min(abs(u - 0.5) / frontHalf, 1))
        var q = picture(FoxRigData.front)
        q.center.x *= 0.8 + 0.2 * k
        q.size.x *= 0.8 + 0.2 * k
        q.center.y += 6 * sin(Float.pi * u)
        return q
    }

    /// A whole drawn picture standing on the ground, its middle over the origin.
    static func picture(_ pic: FoxRigData.Picture) -> FoxQuad {
        var q = whole(pic.piece, at: SIMD2(-pic.middle * pic.piece.atlas.z, -pic.bottom))
        q.part = .picture
        return q
    }

    // MARK: Rolling over

    /// Where the roll changes drawing (`FoxPose.belly`): the crouched puppet to lying on his side, his
    /// side to half over, half over to the puppet on his back.
    public static let rollSwaps: [Float] = [0.5, 1.25, 1.75]
    static let rollSquashWidth: Float = 0.15

    /// 0...1, how squashed he is on the way over: most at each change of drawing, so the change hides
    /// inside a quick squash and stretch and the eye reads one round body turning about its spine.
    public static func rollSquash(_ belly: Float) -> Float {
        rollSwaps.map { 1 - smooth(0, rollSquashWidth, abs(belly - $0)) }.max() ?? 0
    }

    /// Over onto his back and back again, as drawings: crouched low (the puppet), flopped on his side,
    /// half over, then belly up as a puppet of its own whose hind legs paddle. `tilt` rocks him on the
    /// round of his back.
    static func roll(_ p: FoxPose, into out: inout [FoxQuad]) {
        let b = min(max(p.belly, 0), 2)
        let first = out.count
        if b < rollSwaps[0] {
            puppet(p, into: &out)
        } else if b < rollSwaps[1] {
            out.append(picture(FoxRigData.side))
        } else if b < rollSwaps[2] {
            out.append(picture(FoxRigData.over))
        } else {
            backPuppet(p, into: &out)
        }
        let s = rollSquash(b)
        if s > 0 {
            let k = SIMD2<Float>(1 + 0.12 * s, 1 - 0.38 * s)
            for i in first..<out.count {
                out[i].center *= k
                out[i].size *= k
            }
        }
        if b >= rollSwaps[0], p.tilt != 0 {
            let a = p.tilt * (b >= rollSwaps[2] ? 1 : 0.35)
            let pivot = SIMD2<Float>(0, -45)
            for i in first..<out.count {
                out[i].center = pivot + rotate(out[i].center - pivot, a)
                out[i].rotation += a
            }
        }
    }

    /// Where a hugged snowball rests on him, belly up (fox space): on his tummy, between his front paws
    /// (drawn over it) and his hind feet (kicking it).
    public static var backChest: SIMD2<Float> {
        (SIMD2(-FoxRigData.backBodyMiddle, -FoxRigData.backBodyBottom) + SIMD2(150, 32)) * backScale
    }

    /// The belly-up drawing is long (stretched out, head and tail flat on the snow); drawn at this
    /// size it matches the side and half-over pictures it follows.
    static let backScale: Float = 0.86

    /// Belly up: the body (front paws folded on his chest), the hind legs up in the air and paddling, the
    /// head upside down at the neck, the tail out behind along the snow. His back rests on the ground.
    static func backPuppet(_ p: FoxPose, into out: inout [FoxQuad]) {
        let first = out.count
        defer {
            for i in first..<out.count {
                out[i].center *= backScale
                out[i].size *= backScale
            }
        }
        let corner = SIMD2(-FoxRigData.backBodyMiddle, -FoxRigData.backBodyBottom)
        func joint(_ piece: FoxRigData.Piece, _ j: FoxRigData.Joint, turn extra: Float,
                   mirrored m: Bool = false, _ part: FoxPart) {
            let size = SIMD2(piece.atlas.z, piece.atlas.w)
            let pivot = m ? SIMD2(size.x - j.pivot.x, j.pivot.y) : j.pivot
            let turn = j.turn + extra
            out.append(FoxQuad(atlas: piece.atlas, center: corner + j.at + rotate(size / 2 - pivot, turn),
                               size: SIMD2(m ? -size.x : size.x, size.y), rotation: turn, part: part))
        }
        let swish = 0.16 * sin(p.pedal * 0.5) + 0.5 * (p.tail.first ?? 0)
        let fan = tailFan(min(max(p.tails, 1), 9))
        for turn in fan {
            joint(FoxRigData.backTail, FoxRigData.backTailJoint, turn: swish + 0.5 * turn, mirrored: true, .tail)
        }
        // Paddling, the legs go in turn; kicking a ball they come up to it and kick almost together, harder.
        let reach = 0.75 * p.kick, swing = 0.3 + 0.16 * p.kick
        joint(FoxRigData.backLegFar, FoxRigData.backFar, turn: 0.75 * reach + swing * sin(p.pedal + .pi * (1 - 0.8 * p.kick)),
              .farLeg)
        let size = SIMD2(FoxRigData.backBody.atlas.z, FoxRigData.backBody.atlas.w)
        out.append(breathing(FoxQuad(atlas: FoxRigData.backBody.atlas, center: corner + size / 2, size: size,
                                     rotation: 0, part: .body), amount: 0.02 * p.breathe))
        joint(FoxRigData.backLegNear, FoxRigData.backNear, turn: reach + swing * sin(p.pedal), .nearLeg)
        let head = p.head == .open ? FoxRigData.backHeadOpen : FoxRigData.backHeadLaugh
        joint(head, FoxRigData.backHead, turn: 0.5 * p.look, .head)
    }

    /// Where extra tails join the sitting and the sleeping pictures (pixels of those pictures).
    static let sitTailBase = SIMD2<Float>(50, 255)
    static let sleepTailBase = SIMD2<Float>(225, 140)

    /// The spread of `n` tails on the standing fox: turns from the drawn tail (clockwise, leaning back),
    /// the one drawn first first.
    public static func tailFan(_ n: Int) -> [Float] {
        guard n > 1 else { return [0] }
        let spread = min(Float(n - 1) * 0.27, 2.0)
        let start = -0.7 * min(1, spread / 1.2)
        return (0..<n).map { start + spread * Float(n - 1 - $0) / Float(n - 1) }
    }

    /// Unbending tails, their bases at `anchor`, turned evenly from `from` to `to`.
    static func extraTails(_ n: Int, anchor: SIMD2<Float>, from: Float, to: Float, into out: inout [FoxQuad]) {
        let base = FoxRigData.tailBaseRow
        let foot = SIMD2(FoxRigData.tailCentre[Int(base)], base)
        for k in 0..<n {
            let angle = n == 1 ? (from + to) / 2 : to + (from - to) * Float(k) / Float(n - 1)
            out.append(whole(FoxRigData.tail, at: anchor - foot, rotation: angle, pivot: anchor))
        }
    }

    /// A picture that breathes: it grows taller by `amount` from the ground up.
    static func breathing(_ q: FoxQuad, amount: Float) -> FoxQuad {
        var q = q
        let bottom = q.center.y + q.size.y / 2
        q.size.y *= 1 + amount
        q.center.y = bottom - q.size.y / 2
        return q
    }

    static func puppet(_ p: FoxPose, into out: inout [FoxQuad]) {
        let body = body(p)
        let solved = legs.map { solve($0, p, body) }

        // Tail, from its base on the body up to the tip.
        let base = FoxRigData.tailBaseRow
        let tailAt = F(FoxRigData.tail.at)
        let anchor = body.point(tailAt + SIMD2(FoxRigData.tailCentre[Int(base)], base))
        let joints = p.tail
        var mark = out.count
        func tag(_ part: FoxPart) {
            for i in mark..<out.count { out[i].part = part }
            mark = out.count
        }
        let fan = tailFan(min(max(p.tails, 1), 9))
        for (k, turn) in fan.enumerated() {
            // Each tail sways a little more or less than the next, so they don't move as one.
            let sway: Float = fan.count == 1 ? 1 : 0.7 + 0.6 * ((Float(k) * 0.618).truncatingRemainder(dividingBy: 1))
            bend(piece: FoxRigData.tail, centre: FoxRigData.tailCentre, anchorRow: base, anchor: anchor, angleAt: { y in
                guard y < base else { return body.rotation + turn }
                let f = (base - y) / base * Float(tailJoints - 1)
                var a = body.rotation + turn
                for i in 0..<min(tailJoints, joints.count) { a += joints[i] * sway * min(max(f - Float(i) + 1, 0), 1) }
                return a
            }, into: &out)
        }

        func leg(_ i: Int) {
            let rig = legs[i], s = solved[i]
            let k = rig.data.kneeRow, a = rig.data.ankleRow
            bend(piece: rig.data.piece, centre: rig.data.centre, anchorRow: rig.data.topRow, anchor: s.top, angleAt: { y in
                if y < k - 9 { return s.upper }
                if y < k + 9 { return s.upper + (s.lower - s.upper) * smooth(k - 9, k + 9, y) }
                if y < a - 5 { return s.lower }
                return s.lower + (s.paw - s.lower) * smooth(a - 5, a + 6, y)
            }, into: &out)
        }
        tag(.tail)
        for i in legs.indices where legs[i].data.far { leg(i) }
        tag(.farLeg)

        let bodyAt = F(FoxRigData.body.at)
        let size = SIMD2(FoxRigData.body.atlas.z, FoxRigData.body.atlas.w)
        out.append(FoxQuad(atlas: FoxRigData.body.atlas, center: body.point(bodyAt + size / 2), size: size,
                           rotation: body.rotation))

        tag(.body)
        for i in legs.indices where !legs[i].data.far { leg(i) }
        tag(.nearLeg)

        let neck = F(FoxRigData.neck)
        let neckNow = body.point(neck)
        let nod = p.walkAmount * 0.025 * sin(p.phase * .pi * 4)
        let headAt = F(FoxRigData.headOpen.at) + (neckNow - neck)
        out.append(whole(headPiece(p.head), at: headAt, rotation: body.rotation + p.look + nod, pivot: neckNow))
        tag(.head)
    }

    /// Where his mouth is now (fox space): where a carried leaf hangs.
    public static func mouth(_ p: FoxPose) -> SIMD2<Float> {
        let inHead = SIMD2<Float>(122, 118)
        if p.whole == nil, p.belly >= rollSwaps[0] { return SIMD2(112, -70) }
        switch p.whole {
        case .sit?:
            let at = F(SIMD2(FoxRigData.headOpen.at.x - FoxRigData.sitHead.x, FoxRigData.origin.y - FoxRigData.sitBottom))
            let headAt = at + FoxRigData.sitHead
            let pivot = headAt + (FoxRigData.neck - FoxRigData.headOpen.at)
            return pivot + rotate(headAt + inHead - pivot, p.look)
        case .sleep?:
            return SIMD2(-70, -40)
        case nil:
            let body = body(p)
            let neck = F(FoxRigData.neck)
            let neckNow = body.point(neck)
            let headAt = F(FoxRigData.headOpen.at) + (neckNow - neck)
            let nod = p.walkAmount * 0.025 * sin(p.phase * .pi * 4)
            return neckNow + rotate(headAt + inHead - neckNow, body.rotation + p.look + nod)
        }
    }

    /// Where a leg's paw comes down at the start of its stride (fox space, x along the ground).
    public static func plantX(_ leg: Int, _ p: FoxPose) -> Float {
        legs[leg].ankle.x + stride * p.walkAmount * p.strideScale / 2
    }

    public static var legCount: Int { legs.count }

    /// The ground under a leg's paw at rest, for tests: where a planted paw stays.
    static func restAnkle(_ i: Int) -> SIMD2<Float> { legs[i].ankle }
}
