import CozyKit
import Metal

/// Turns placed toys into sprites: contact shadows, the pictures, bulb glows on the tree, and the
/// campfire's warm light, flame and embers. Light comes from the upper left in every picture.
enum ToySprites {
    struct Textures {
        var tree: MTLTexture?
        var felled: MTLTexture?
        var stump: MTLTexture?
        var gift: MTLTexture?
        var logs: MTLTexture?
        var flame: MTLTexture?
    }

    static func append(_ toy: ToyDrawable, base: SIMD2<Float>, time: Double, bulbs: [ToySystem.Bulb],
                       textures: Textures, into batch: SpriteBatch) {
        let a = Float(toy.alpha)
        let w = Float(toy.size.x), h = Float(toy.size.y)
        switch toy.kind {
        case .tree:
            guard let tree = textures.tree else { return }
            if toy.felled != 0 {
                appendFelledTree(base: base, height: h, direction: Float(toy.felled), alpha: a, textures: textures, into: batch)
                return
            }
            let tilt = Float(toy.tilt) + treeSway(time: time, tilt: toy.tilt)
            let middle = treePoint(SIMD2(0.5, 0.5), base: base, size: SIMD2(w, h), tilt: tilt)
            let lying = abs(sin(tilt))
            if !toy.carried {
                shadow(at: SIMD2(middle.x, base.y), width: w * 0.62 + h * 0.5 * lying, height: max(8, h * 0.06),
                       alpha: 0.5 * a, into: batch)
            }
            batch.add(SpriteInstance(center: middle, size: SIMD2(w, h), mode: .texture,
                                     color: SIMD4(1, 1, 1, a), rotation: -tilt), texture: tree)

        case .gift:
            guard let gift = textures.gift else { return }
            shadow(at: base, width: w * 1.05, height: max(6, h * 0.16), alpha: 0.5 * a, into: batch)
            batch.add(SpriteInstance(center: SIMD2(base.x, base.y + h / 2), size: SIMD2(w, h), mode: .texture,
                                     color: SIMD4(1, 1, 1, a)), texture: gift)

        case .campfire:
            let flicker = Float(0.82 + 0.10 * sin(time * 7.3) + 0.06 * sin(time * 13.1 + 1.7) + 0.04 * sin(time * 23.7 + 0.3))
            // Warm light on the snow and the desktop around the fire.
            batch.add(SpriteInstance(center: SIMD2(base.x, base.y + h * 0.45), size: SIMD2(w * 2.8, h * 2.6),
                                     mode: .glow, color: SIMD4(1, 0.45, 0.12, 0.6 * flicker * a)))
            shadow(at: SIMD2(base.x, base.y + h * 0.04), width: w * 1.05, height: h * 0.2, alpha: 0.3 * a, into: batch)

            // The flame sits in the teepee; the logs drawn after it hide its base.
            let flameBottom = base.y + h * 0.2
            if let flame = textures.flame {
                let fw = w * 0.56, fh = fw / Float(ToySystem.flameAspect)
                batch.add(SpriteInstance(center: SIMD2(base.x, flameBottom + fh / 2), size: SIMD2(fw, fh),
                                         mode: .lumaKey, color: SIMD4(1, 1, 1, a)), texture: flame)
            } else {
                for (i, offset) in [Float(-0.1), 0.08, 0].enumerated() {
                    let fw = w * (i == 2 ? 0.42 : 0.3), fh = h * (i == 2 ? 1.25 : 0.9)
                    batch.add(SpriteInstance(center: SIMD2(base.x + w * offset, flameBottom + fh / 2), size: SIMD2(fw, fh),
                                             mode: .flame, color: SIMD4(1, 1, 1, a), p2: Float(i) * 0.37))
                }
            }
            if let logs = textures.logs {
                batch.add(SpriteInstance(center: SIMD2(base.x, base.y + h / 2), size: SIMD2(w, h), mode: .texture,
                                         color: SIMD4(1, 1, 1, a)), texture: logs)
            }
            // A soft orange wash over the logs, pulsing with the flame.
            batch.add(SpriteInstance(center: SIMD2(base.x, base.y + h * 0.4), size: SIMD2(w * 0.9, h * 0.9),
                                     mode: .glow, color: SIMD4(1, 0.5, 0.15, 0.35 * flicker * a)))
            embers(base: SIMD2(base.x, flameBottom + h * 0.3), width: w, height: h, time: time, alpha: a, into: batch)
        }
    }

    static func appendLights(_ string: LightsDrawable, origin: SIMD2<Float>, time: Double, bulb: MTLTexture?,
                             show: Bool = false, into batch: SpriteBatch) {
        let count = string.lights.bulbs.count
        func bulbLevel(_ i: Int, _ seed: Float) -> Float {
            show ? LightShow.level(index: i, count: count, time: time) : Twinkle.level(time: time, seed: seed)
        }
        let wire = string.lights.wire
        let wireColour = SIMD4<Float>(0.09, 0.1, 0.09, 0.95)
        for i in 1..<max(1, wire.count) where string.segmentVisible[i - 1] {
            batch.add(.line(from: origin + wire[i - 1], to: origin + wire[i], width: 1.3, color: wireColour))
        }
        // Glows first, so a neighbour's glow never washes over a bulb.
        for (i, b) in string.lights.bulbs.enumerated() where string.bulbVisible[i] {
            let level = bulbLevel(i, b.seed)
            let c = LightString.palette[b.colour]
            batch.add(SpriteInstance(center: origin + b.position - SIMD2(0, 6), size: SIMD2(repeating: 30), mode: .glow,
                                     color: SIMD4(c.x, c.y, c.z, 0.85 * level)))
        }
        for (i, b) in string.lights.bulbs.enumerated() where string.bulbVisible[i] {
            let level = bulbLevel(i, b.seed)
            let c = LightString.palette[b.colour]
            let brightness = 0.45 + 0.65 * level
            let tint = SIMD4(min(1, c.x * brightness + 0.15 * level), min(1, c.y * brightness + 0.15 * level),
                             min(1, c.z * brightness + 0.15 * level), 1)
            // The bulb hangs from its socket at `position`; turn it about that point.
            let hang = SIMD2<Float>(sin(b.tilt) * 7, -cos(b.tilt) * 7)
            batch.add(SpriteInstance(center: origin + b.position + hang, size: SIMD2(7, 14), mode: .texture,
                                     color: tint, rotation: b.tilt), texture: bulb)
        }
    }

    /// A snowball, or a snowman when `role` says which part of a stack it is.
    enum SnowmanPart { case none, bottom, middle, head }

    /// `appear` grows the face, buttons and arms in when a snowman has just been finished.
    static func appendSnowball(_ ball: Snowball, centre: SIMD2<Float>, part: SnowmanPart, onSurface: Bool,
                               carrot: MTLTexture?, appear: Float = 1, into batch: SpriteBatch) {
        let r = Float(ball.radius)
        if onSurface {
            shadow(at: SIMD2(centre.x + r * 0.15, centre.y - r * 0.95), width: r * 2.3, height: max(5, r * 0.4),
                   alpha: 0.4, into: batch)
        }
        batch.add(SpriteInstance(center: centre, size: SIMD2(repeating: r * 2), mode: .snowBall,
                                 p2: Float(ball.roll), p3: ball.seed))
        let coal = SIMD4<Float>(0.08, 0.08, 0.09, 1)
        let wood = SIMD4<Float>(0.3, 0.19, 0.1, 1)
        let a = max(0, appear)
        guard a > 0.02 else { return }
        switch part {
        case .none, .bottom:
            break
        case .middle:
            for i in 0..<3 {
                batch.add(SpriteInstance(center: centre + SIMD2(0, r * (0.45 - Float(i) * 0.42)),
                                         size: SIMD2(repeating: r * 0.16 * a), mode: .disc, color: coal))
            }
            // Stick arms with a twig each.
            for side: Float in [-1, 1] {
                let shoulder = centre + SIMD2(side * r * 0.8, r * 0.25)
                let hand = shoulder + SIMD2(side * r * 1.3, r * 0.75) * a
                batch.add(.line(from: shoulder, to: hand, width: max(1.6, r * 0.09), color: wood))
                let fork = shoulder + (hand - shoulder) * 0.72
                batch.add(.line(from: fork, to: fork + SIMD2(side * r * 0.12, r * 0.4) * a, width: max(1.2, r * 0.06), color: wood))
            }
        case .head:
            for side: Float in [-1, 1] {
                batch.add(SpriteInstance(center: centre + SIMD2(side * r * 0.34, r * 0.24),
                                         size: SIMD2(repeating: r * 0.2 * a), mode: .disc, color: coal))
            }
            for i in 0..<5 {
                let t = Float(i) / 4 - 0.5
                batch.add(SpriteInstance(center: centre + SIMD2(t * r * 0.9, -r * 0.42 + t * t * r * 0.5),
                                         size: SIMD2(repeating: r * 0.11 * a), mode: .disc, color: coal))
            }
            if let carrot {
                // The carrot grows out from the face.
                batch.add(SpriteInstance(center: centre + SIMD2(r * 0.05 + r * 0.5 * a, -r * 0.02),
                                         size: SIMD2(r * 1.0 * a, r * 0.3 * a), mode: .texture, rotation: -0.12),
                          texture: carrot)
            }
        }
    }

    /// The knitted hat on a snowman's head and the scarf where the head meets the body.
    static func appendSnowmanClothes(centre: SIMD2<Float>, radius r: Float, hat: MTLTexture?, scarf: MTLTexture?,
                                     appear: Float = 1, into batch: SpriteBatch) {
        let a = max(0, appear)
        guard a > 0.02 else { return }
        if let scarf {
            let w = r * 2.3 * a, h = w * 176 / 320
            batch.add(SpriteInstance(center: centre + SIMD2(-r * 0.05, -r * 0.92 - h * 0.12), size: SIMD2(w, h),
                                     mode: .texture), texture: scarf)
        }
        if let hat {
            let w = r * 1.55 * a, h = w * 306 / 256
            batch.add(SpriteInstance(center: centre + SIMD2(r * 0.06, r * 0.5 + h * 0.5), size: SIMD2(w, h),
                                     mode: .texture, rotation: -0.14), texture: hat)
        }
    }

    /// Where a point of the tree picture (fractions, x from the left, y up from the bottom) is drawn,
    /// for a tree standing at `base` (bottom centre) and leaning by `tilt` (radians, positive to the
    /// right). It leans about the edge of its base on the side it leans to, so lying down it rests
    /// on its widest branches. The tree, its ornaments and whoever carries it share this.
    static func treePoint(_ f: SIMD2<Float>, base: SIMD2<Float>, size: SIMD2<Float>, tilt: Float) -> SIMD2<Float> {
        let pivot = SIMD2(base.x + max(-1, min(1, tilt / 0.3)) * size.x * 0.45, base.y)
        let p = SIMD2(base.x + (f.x - 0.5) * size.x, base.y + f.y * size.y)
        let c = cos(-tilt), s = sin(-tilt)
        let d = p - pivot
        return pivot + SIMD2(d.x * c - d.y * s, d.x * s + d.y * c)
    }

    /// The standing tree sways a little, as if in a breeze; knocked over, it lies still.
    static func treeSway(time: Double, tilt: Double) -> Float {
        guard abs(tilt) < 0.4 else { return 0 }
        return Float(0.014 * sin(time * 1.15) + 0.006 * sin(time * 2.7 + 1.3))
    }

    /// Felled by the yeti: the stump stays in the stand and the tree lies beside it, top away from him.
    private static func appendFelledTree(base: SIMD2<Float>, height h: Float, direction: Float, alpha a: Float,
                                         textures: Textures, into batch: SpriteBatch) {
        let scale = h / 720
        if let felled = textures.felled {
            let pic = RaidArt.picture("tree2_felled")
            let size = SIMD2(Float(pic.size.x) * scale, Float(pic.size.y) * scale)
            // The cut end lies by the stump; the picture's top points right.
            let x = base.x + direction * size.x * 0.48
            shadow(at: SIMD2(x, base.y), width: size.x * 0.9, height: max(8, size.y * 0.12), alpha: 0.4 * a, into: batch)
            var sprite = SpriteInstance(center: SIMD2(x, base.y + size.y / 2 - 2), size: size, mode: .texture,
                                        color: SIMD4(1, 1, 1, a))
            if direction < 0 { sprite.flipX() }
            batch.add(sprite, texture: felled)
        }
        if let stump = textures.stump {
            let pic = RaidArt.picture("tree2_stump")
            let size = SIMD2(Float(pic.size.x) * scale, Float(pic.size.y) * scale)
            let x = base.x + (0.5 - Float(pic.anchor.x)) * size.x
            batch.add(SpriteInstance(center: SIMD2(x, base.y + size.y / 2), size: size, mode: .texture,
                                     color: SIMD4(1, 1, 1, a)), texture: stump)
        }
    }

    /// One ornament hanging from `hook` (screen-local), swung by `swing`; the star stands on its hook,
    /// turned with the tree by `standTilt`. `scale` is points per picture pixel.
    static func appendOrnament(_ ornament: Ornament, hook: SIMD2<Float>, scale: Float, standTilt: Float, alpha: Float,
                               glow: Bool, texture: MTLTexture, into batch: SpriteBatch) {
        let pic = RaidArt.picture(ornament.kind.file)
        let size = SIMD2(Float(pic.size.x) * scale, Float(pic.size.y) * scale)
        let offset = SIMD2(Float(0.5 - pic.anchor.x) * size.x, Float(0.5 - pic.anchor.y) * size.y)
        let angle = ornament.isTopper ? -standTilt : Float(ornament.swing)
        let c = cos(angle), s = sin(angle)
        let centre = hook + SIMD2(offset.x * c - offset.y * s, offset.x * s + offset.y * c)
        if glow {
            batch.add(SpriteInstance(center: centre, size: size * 1.8, mode: .glow, color: SIMD4(1, 0.92, 0.65, 0.55 * alpha)))
        }
        batch.add(SpriteInstance(center: centre, size: size, mode: .texture, color: SIMD4(1, 1, 1, alpha), rotation: angle),
                  texture: texture)
    }

    private static func shadow(at base: SIMD2<Float>, width: Float, height: Float, alpha: Float, into batch: SpriteBatch) {
        batch.add(SpriteInstance(center: SIMD2(base.x, base.y + height * 0.15), size: SIMD2(width, height),
                                 mode: .shadow, color: SIMD4(0, 0, 0, alpha)))
    }

    /// Sparks rising from the fire. Stateless: each one's position is a function of time.
    private static func embers(base: SIMD2<Float>, width: Float, height: Float, time: Double, alpha: Float, into batch: SpriteBatch) {
        let count = 16
        for i in 0..<count {
            let seed = Double(i) * 0.6180339887
            let life = 1.6 + (seed * 7).truncatingRemainder(dividingBy: 1) * 1.2
            let phase = ((time / life) + seed).truncatingRemainder(dividingBy: 1)
            let rise = Float(phase) * height * 1.9
            let drift = Float(sin(time * 1.7 + seed * 11) * 0.12 + (seed * 3).truncatingRemainder(dividingBy: 1) * 0.3 - 0.15) * width
            let fade = Float(1 - phase) * Float(min(1, phase * 8))
            let twinkle = Float(0.6 + 0.4 * sin(time * 17 + seed * 29))
            let size = Float(1.6 + (seed * 13).truncatingRemainder(dividingBy: 1) * 1.6)
            let p = SIMD2(base.x + drift * Float(phase), base.y + rise)
            batch.add(SpriteInstance(center: p, size: SIMD2(repeating: size * 3), mode: .glow,
                                     color: SIMD4(1, 0.5, 0.12, fade * twinkle * alpha)))
            batch.add(SpriteInstance(center: p, size: SIMD2(repeating: size), mode: .disc,
                                     color: SIMD4(1, 0.78, 0.4, fade * twinkle * alpha)))
        }
    }
}
