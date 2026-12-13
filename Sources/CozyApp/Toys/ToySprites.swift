import CozyKit
import Metal

/// Turns placed toys into sprites: contact shadows, the pictures, bulb glows on the tree, and the
/// campfire's warm light, flame and embers. Light comes from the upper left in every picture.
enum ToySprites {
    struct Textures {
        var tree: MTLTexture?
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
            shadow(at: base, width: w * 0.62, height: max(8, h * 0.06), alpha: 0.5 * a, into: batch)
            batch.add(SpriteInstance(center: SIMD2(base.x, base.y + h / 2), size: SIMD2(w, h), mode: .texture,
                                     color: SIMD4(1, 1, 1, a)), texture: tree)
            let scale = h / 170
            for bulb in bulbs {
                let level = Twinkle.level(time: time, seed: bulb.seed)
                let centre = SIMD2(base.x - w / 2 + bulb.position.x * w, base.y + bulb.position.y * h)
                batch.add(SpriteInstance(center: centre, size: SIMD2(repeating: 20 * scale), mode: .glow,
                                         color: SIMD4(1, 0.8, 0.5, level * a)))
                batch.add(SpriteInstance(center: centre, size: SIMD2(repeating: 3.2 * scale), mode: .disc,
                                         color: SIMD4(1, 0.95, 0.82, (0.35 + 0.65 * level) * a)))
            }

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
                             into batch: SpriteBatch) {
        let wire = string.lights.wire
        let wireColour = SIMD4<Float>(0.09, 0.1, 0.09, 0.95)
        for i in 1..<max(1, wire.count) where string.segmentVisible[i - 1] {
            batch.add(.line(from: origin + wire[i - 1], to: origin + wire[i], width: 1.3, color: wireColour))
        }
        // Glows first, so a neighbour's glow never washes over a bulb.
        for (i, b) in string.lights.bulbs.enumerated() where string.bulbVisible[i] {
            let level = Twinkle.level(time: time, seed: b.seed)
            let c = LightString.palette[b.colour]
            batch.add(SpriteInstance(center: origin + b.position - SIMD2(0, 6), size: SIMD2(repeating: 30), mode: .glow,
                                     color: SIMD4(c.x, c.y, c.z, 0.85 * level)))
        }
        for (i, b) in string.lights.bulbs.enumerated() where string.bulbVisible[i] {
            let level = Twinkle.level(time: time, seed: b.seed)
            let c = LightString.palette[b.colour]
            let brightness = 0.45 + 0.65 * level
            let tint = SIMD4(min(1, c.x * brightness + 0.15 * level), min(1, c.y * brightness + 0.15 * level),
                             min(1, c.z * brightness + 0.15 * level), 1)
            // The bulb hangs from its socket at `position`; turn it about that point.
            let hang = SIMD2<Float>(sin(b.tilt) * 6, -cos(b.tilt) * 6)
            batch.add(SpriteInstance(center: origin + b.position + hang, size: SIMD2(8, 12), mode: .texture,
                                     color: tint, rotation: b.tilt), texture: bulb)
        }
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
