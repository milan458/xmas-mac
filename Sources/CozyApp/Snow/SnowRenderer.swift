import CozyKit
import MetalKit
import QuartzCore

/// Draws one screen: settled snow from `SettledSnow`, then the falling flakes on top.
/// All flakes live in one static buffer; each frame the CPU only advances a few offsets and uploads
/// 64 bytes of uniforms. Settled-snow vertices are rebuilt only when the piles change.
final class SnowRenderer: NSObject, MTKViewDelegate {
    struct Tuning {
        var intensity: Double = 0.6
        var speedMultiplier: Double = 1
        var swayScale: Double = 1
        var gustScale: Double = 1
        var storm: Double = 0
        var precipitation: Precipitation = .snow
    }

    var tuning = Tuning()
    /// 1 while snowing, 0 when switched off. Opacity eases toward it.
    var targetOpacity: Double = 1
    private(set) var opacity: Double = 0
    /// Called once, from `draw(in:)`, when opacity reaches 0 with a target of 0.
    var onFadedOut: (() -> Void)?
    /// Shared settled snow, and this screen's frame in global coordinates (to place it).
    var settled: SettledSnow?
    /// Shared toys (tree, gift, campfire), drawn between the piles and the falling snow.
    var toys: ToySystem?
    /// Bury and frost, drawn over everything.
    var effects: EffectsSystem?
    /// Stockings, advent surprise, seasons, fireworks and the pointer.
    var extras: ExtrasSystem?
    /// The winter toys you play with (fox, throwing, icicles, rink...), drawn after the extras.
    var play: PlaySystem?
    /// The fox companion, drawn last of the toys.
    var companion: CompanionSystem?
    var screenFrame: CGRect = .zero

    private let pipeline: SnowPipeline
    private let layers = SnowPreset.layers
    private let fadeDuration: Double = 1.5
    private let wind = WindModel()
    private var field: SnowField
    private var flakeBuffer: MTLBuffer
    private var viewSize: CGSize
    private var motion = SnowMotion()
    private var lastTimestamp: CFTimeInterval?

    // Settled snow: a ring of vertex buffers so the CPU never writes one the GPU is still reading.
    private static let framesInFlight = 3
    /// Stop extrapolating a moving pile when its last measurement is older than this.
    private static let maxExtrapolation: CFTimeInterval = 0.12
    private static let displayLead: CFTimeInterval = 1.0 / 60
    private let inFlight = DispatchSemaphore(value: SnowRenderer.framesInFlight)
    private var pileSlots = Array(repeating: PileSlot(), count: SnowRenderer.framesInFlight)
    private var slotIndex = 0
    private var scratchVertices: [PileVertex] = []
    private var chunkBuffers: [MTLBuffer?] = Array(repeating: nil, count: SnowRenderer.framesInFlight)
    private var scratchChunks: [SIMD4<Float>] = []
    private let sprites = SpriteBatch()
    private var spriteBuffers: [MTLBuffer?] = Array(repeating: nil, count: SnowRenderer.framesInFlight)
    private var effectBuffers: [MTLBuffer?] = Array(repeating: nil, count: SnowRenderer.framesInFlight)
    private let effectSprites = SpriteBatch()
    private var frostMask: FrostMask?
    private var frostTexture: MTLTexture?
    private var frostSession = -1

    private struct PileSlot {
        var buffer: MTLBuffer?
        var version = -1
        var draws: [(start: Int, count: Int, velocity: SIMD2<Float>, timestamp: CFTimeInterval)] = []
    }

    init?(pipeline: SnowPipeline, viewSize: CGSize) {
        self.pipeline = pipeline
        self.viewSize = viewSize
        let field = SnowField.make(viewSize: SIMD2<Double>(Double(viewSize.width), Double(viewSize.height)), seed: UInt64.random(in: 0...UInt64.max))
        guard let buffer = SnowRenderer.makeBuffer(device: pipeline.device, field: field) else { return nil }
        self.field = field
        self.flakeBuffer = buffer
        super.init()
    }

    private static func makeBuffer(device: MTLDevice, field: SnowField) -> MTLBuffer? {
        field.instances.withUnsafeBytes { bytes in
            guard let base = bytes.baseAddress, bytes.count > 0 else { return nil }
            let buffer = device.makeBuffer(bytes: base, length: bytes.count, options: .storageModeShared)
            buffer?.label = "Snow flakes"
            return buffer
        }
    }

    func mtkView(_ view: MTKView, drawableSizeWillChange size: CGSize) {
        let points = view.bounds.size
        guard points != viewSize, points.width > 0, points.height > 0 else { return }
        viewSize = points
        let newField = SnowField.make(viewSize: SIMD2<Double>(Double(points.width), Double(points.height)), seed: UInt64.random(in: 0...UInt64.max))
        if let buffer = SnowRenderer.makeBuffer(device: pipeline.device, field: newField) {
            field = newField
            flakeBuffer = buffer
        }
    }

    func draw(in view: MTKView) {
        let now = CACurrentMediaTime()
        // Clamp so a pause (sleep, full-screen app) does not make the snow leap forward.
        let dt = min(now - (lastTimestamp ?? now), 1.0 / 15.0)
        lastTimestamp = now

        stepOpacity(dt: dt)
        let margin = SnowPreset.margin
        let wrapSize = SIMD2(Double(viewSize.width) + 2 * Double(margin.x),
                             Double(viewSize.height) + 2 * Double(margin.y))
        let raining = tuning.precipitation == .rain
        // In a gust the snow is driven down harder as well as sideways.
        let gustFall = 1 + 0.6 * tuning.storm * tuning.gustScale * wind.burst(at: motion.clock, storm: tuning.storm)
        motion.advance(dt: dt,
                       speedMultiplier: tuning.speedMultiplier * (raining ? 12 : 1) * gustFall,
                       windVelocity: wind.velocity(at: motion.clock, gustScale: tuning.gustScale, storm: tuning.storm),
                       layers: layers,
                       wrapSize: wrapSize)

        inFlight.wait()
        guard let pass = view.currentRenderPassDescriptor,
              let drawable = view.currentDrawable,
              let commands = pipeline.queue.makeCommandBuffer(),
              let encoder = commands.makeRenderCommandEncoder(descriptor: pass)
        else {
            inFlight.signal()
            return
        }
        let semaphore = inFlight
        commands.addCompletedHandler { _ in semaphore.signal() }
        var flakesDrawn = 0
        slotIndex = (slotIndex + 1) % SnowRenderer.framesInFlight

        if opacity > 0 {
            settled?.step(now: now)
            drawPiles(encoder: encoder)
            toys?.step(now: now)
            extras?.step(now: now)
            buildToySprites(now: now)
            extras?.appendSprites(into: sprites, screen: screenFrame, now: now, textures: pipeline.textures)
            play?.step(now: now)
            play?.appendSprites(into: sprites, screen: screenFrame, now: now, textures: pipeline.textures)
            companion?.step(now: now)
            companion?.appendSprites(into: sprites, screen: screenFrame, now: now, textures: pipeline.textures)
            drawSprites(encoder: encoder, time: now)
            drawChunks(encoder: encoder)
        }

        if opacity > 0 && tuning.precipitation != .none {
            var uniforms = motion.uniforms(viewSize: SIMD2(Float(viewSize.width), Float(viewSize.height)),
                                           opacity: Float(opacity),
                                           swayScale: Float(raining ? 0 : tuning.swayScale),
                                           rain: raining)
            encoder.setRenderPipelineState(raining ? pipeline.rainState : pipeline.renderState)
            encoder.setVertexBuffer(flakeBuffer, offset: 0, index: 0)
            encoder.setVertexBytes(&uniforms, length: MemoryLayout<SnowUniforms>.stride, index: 1)
            var cursor = raining ? SIMD4<Float>.zero : (extras?.cursorUniform(screen: screenFrame) ?? .zero)
            encoder.setVertexBytes(&cursor, length: MemoryLayout<SIMD4<Float>>.stride, index: 3)
            let stride = MemoryLayout<FlakeInstance>.stride
            for layer in field.layerRanges.indices {
                let count = field.drawCount(layer: layer, intensity: tuning.intensity)
                guard count > 0 else { continue }
                flakesDrawn += count
                var layerIndex = UInt32(layer)
                encoder.setVertexBufferOffset(field.layerRanges[layer].lowerBound * stride, index: 0)
                encoder.setVertexBytes(&layerIndex, length: MemoryLayout<UInt32>.stride, index: 2)
                encoder.drawPrimitives(type: .triangleStrip, vertexStart: 0, vertexCount: 4, instanceCount: count)
            }
        }
        if opacity > 0, let effects, effects.isActive {
            effects.step(now: now)
            buildEffectSprites(effects: effects, now: now)
            drawBatch(effectSprites, buffers: &effectBuffers, encoder: encoder, time: now)
        }
        encoder.endEncoding()
        commands.present(drawable)
        commands.commit()
        CostMonitor.shared.frameDrawn(by: self, flakes: flakesDrawn, at: now)

        if opacity == 0 && targetOpacity == 0 {
            onFadedOut?()
        }
    }

    private func drawPiles(encoder: MTLRenderCommandEncoder) {
        guard let settled else { return }
        var slot = pileSlots[slotIndex]
        if slot.version != settled.version {
            buildPileVertices(from: settled.drawables, into: &slot)
            slot.version = settled.version
            pileSlots[slotIndex] = slot
        }
        guard let buffer = slot.buffer, !slot.draws.isEmpty else { return }

        var uniforms = PileUniforms(viewSize: SIMD2(Float(viewSize.width), Float(viewSize.height)),
                                    opacity: Float(opacity))
        encoder.setRenderPipelineState(pipeline.pileState)
        encoder.setVertexBuffer(buffer, offset: 0, index: 0)
        encoder.setVertexBytes(&uniforms, length: MemoryLayout<PileUniforms>.stride, index: 1)
        encoder.setFragmentBytes(&uniforms, length: MemoryLayout<PileUniforms>.stride, index: 1)
        let now = CACurrentMediaTime()
        for draw in slot.draws {
            var offset = SIMD2<Float>.zero
            if draw.velocity != .zero {
                // Dead reckoning: where the window is now, plus about a frame the compositor adds.
                let age = now - draw.timestamp
                if age < SnowRenderer.maxExtrapolation {
                    offset = draw.velocity * Float(age + SnowRenderer.displayLead)
                }
            }
            encoder.setVertexBytes(&offset, length: MemoryLayout<SIMD2<Float>>.stride, index: 2)
            encoder.drawPrimitives(type: .triangleStrip, vertexStart: draw.start, vertexCount: draw.count)
        }
    }

    private func buildToySprites(now: CFTimeInterval) {
        sprites.reset()
        guard let toys else { return }
        let screen = screenFrame
        if !toys.lights.isEmpty, let bulb = pipeline.textures.texture(named: "bulb") ?? ProceduralArt.bulb(pipeline.textures) {
            for string in toys.lights {
                var origin = SIMD2(Float(string.origin.x - Double(screen.minX)), Float(string.origin.y - Double(screen.minY)))
                guard origin.y > -20, origin.y < Float(screen.height) + 20 else { continue }
                if string.velocity != .zero {
                    let age = now - string.timestamp
                    if age < SnowRenderer.maxExtrapolation { origin += string.velocity * Float(age + SnowRenderer.displayLead) }
                }
                ToySprites.appendLights(string, origin: origin, time: now, bulb: bulb, show: toys.lightShow, into: sprites)
            }
        }
        if !toys.snowballs.isEmpty {
            let snowmen = toys.snowballs.snowmen
            var parts: [Int: ToySprites.SnowmanPart] = [:]
            var appear: [Int: Float] = [:]
            for stack in snowmen {
                parts[stack[0]] = .bottom
                parts[stack[1]] = .middle
                parts[stack[2]] = .head
                let grown = toys.snowmanAppear(stack, now: now)
                for id in stack { appear[id] = grown }
            }
            let carrot = snowmen.isEmpty ? nil : ProceduralArt.carrot(pipeline.textures)
            let held = toys.snowballs.heldID
            for ball in toys.snowballs.balls {
                let centre = SIMD2(Float(ball.position.x - Double(screen.minX)), Float(ball.position.y - Double(screen.minY)))
                let r = Float(ball.radius) * 3
                guard centre.x > -r, centre.x < Float(screen.width) + r, centre.y > -r, centre.y < Float(screen.height) + r else { continue }
                var onSurface = false
                if case .surface? = ball.support { onSurface = true }
                let radius = Float(ball.radius)
                if ball.id == toys.dropTarget {
                    // Where a carried ball will go: a warm glow that pulses.
                    let pulse = Float(0.7 + 0.3 * sin(now * 7))
                    sprites.add(SpriteInstance(center: centre, size: SIMD2(repeating: radius * 3.4), mode: .glow,
                                               color: SIMD4(1, 0.88, 0.5, 0.9 * pulse)))
                } else if ball.id == toys.hoveredBall || ball.id == held {
                    // Under the pointer: it can be picked up.
                    sprites.add(SpriteInstance(center: centre, size: SIMD2(repeating: radius * 3.1), mode: .glow,
                                               color: SIMD4(0.78, 0.9, 1, ball.id == held ? 0.4 : 0.6)))
                }
                ToySprites.appendSnowball(ball, centre: centre, part: parts[ball.id] ?? .none, onSurface: onSurface,
                                          carrot: carrot, appear: appear[ball.id] ?? 1, into: sprites)
            }
            // Hat, scarf and whatever the snowman holds are drawn by PlaySystem, after every ball.
        }
        appendSanta(toys: toys, screen: screen, now: now)
        if let run = toys.plough, run.leafBlower {
            appendLeafBlower(run, screen: screen, now: now)
        } else if let run = toys.plough, let art = ploughArt {
            let size = SIMD2(Float(ToySystem.ploughSize.x), Float(ToySystem.ploughSize.y))
            let x = Float(run.x - Double(screen.minX)), y = Float(run.baseY - Double(screen.minY))
            let bounce = Float(sin(now * 19) * 0.6)
            let blade = x + size.x / 2 * Float(run.direction)
            // The mound of snow ahead of the blade: the top half of a snow ball, sunk into the ground.
            let mw = Float(toys.moundWidth(run.mound)), mh = Float(toys.moundHeight(run.mound))
            sprites.add(SpriteInstance(center: SIMD2(x, y + 3), size: SIMD2(size.x * 0.95, 12), mode: .shadow,
                                       color: SIMD4(0, 0, 0, 0.45)))
            sprites.add(SpriteInstance(center: SIMD2(x, y + size.y / 2 + bounce), size: size, mode: .texture), texture: art)
            sprites.add(SpriteInstance(center: SIMD2(blade + mw * 0.32 * Float(run.direction), y), size: SIMD2(mw, mh * 2),
                                       mode: .snowBall, p2: Float(run.x / 40), p3: 0.42))
            // Amber beacon on the cab roof.
            let flash = Float(max(0, sin(now * 6)))
            sprites.add(SpriteInstance(center: SIMD2(x - size.x * 0.31, y + size.y * 0.96 + bounce), size: SIMD2(repeating: 46),
                                       mode: .glow, color: SIMD4(1, 0.62, 0.1, 0.9 * flash)))
        }
        guard !toys.drawables.isEmpty else {
            appendOrnaments(toys: toys, screen: screen, now: now)
            return
        }
        let library = pipeline.textures
        var textures = ToySprites.Textures()
        for toy in toys.drawables {
            switch toy.kind {
            case .tree:
                textures.tree = library.texture(named: "tree")
                if toy.felled != 0 {
                    textures.felled = library.texture(named: "tree2_felled")
                    textures.stump = library.texture(named: "tree2_stump")
                }
            case .gift: textures.gift = library.texture(named: "gift")
            case .campfire:
                textures.logs = library.texture(named: "campfire_logs")
                textures.flame = toys.flameTexture(hostTime: now)
            }
        }
        for toy in toys.drawables {
            var base = SIMD2(Float(toy.base.x - Double(screen.minX)), Float(toy.base.y - Double(screen.minY)))
            let reach = Float(max(toy.size.x, toy.size.y)) * 2
            guard base.x > -reach, base.x < Float(screen.width) + reach,
                  base.y > -reach, base.y < Float(screen.height) + reach else { continue }
            if toy.velocity != .zero {
                let age = now - toy.timestamp
                if age < SnowRenderer.maxExtrapolation {
                    base += toy.velocity * Float(age + SnowRenderer.displayLead)
                }
            }
            ToySprites.append(toy, base: base, time: now, bulbs: toys.bulbs, textures: textures, into: sprites)
        }
        appendOrnaments(toys: toys, screen: screen, now: now)
    }

    /// The ornaments: on the tree they move with it (and its sway); anywhere else they hang where
    /// they were put. The one under the pointer glows.
    private func appendOrnaments(toys: ToySystem, screen: CGRect, now: CFTimeInterval) {
        guard !toys.ornaments.isEmpty else { return }
        let library = pipeline.textures
        let origin = SIMD2(Float(screen.minX), Float(screen.minY))
        var tree: (base: SIMD2<Float>, size: SIMD2<Float>, tilt: Float, alpha: Float)?
        if let t = toys.drawables.first(where: { $0.kind == .tree }), t.felled == 0 {
            var base = SIMD2(Float(t.base.x), Float(t.base.y)) - origin
            if t.velocity != .zero {
                let age = now - t.timestamp
                if age < SnowRenderer.maxExtrapolation { base += t.velocity * Float(age + SnowRenderer.displayLead) }
            }
            tree = (base, SIMD2(Float(t.size.x), Float(t.size.y)), Float(t.tilt) + ToySprites.treeSway(time: now, tilt: t.tilt),
                    Float(t.alpha))
        }
        for o in toys.ornaments.ornaments {
            guard let texture = library.texture(named: o.kind.file) else { continue }
            let hook: SIMD2<Float>, alpha: Float, tilt: Float
            if o.onTree {
                guard let tree else { continue }
                hook = ToySprites.treePoint(SIMD2(Float(o.hook.x), Float(o.hook.y)), base: tree.base, size: tree.size, tilt: tree.tilt)
                alpha = tree.alpha
                tilt = tree.tilt
            } else {
                hook = SIMD2(Float(o.hook.x), Float(o.hook.y)) - origin
                alpha = 1
                tilt = 0
            }
            guard hook.x > -80, hook.x < Float(screen.width) + 80, hook.y > -80, hook.y < Float(screen.height) + 80 else { continue }
            ToySprites.appendOrnament(o, hook: hook, scale: Float(toys.ornamentScale(o)), standTilt: tilt, alpha: alpha,
                                      glow: o.id == toys.hoveredOrnament || o.id == toys.heldOrnament,
                                      texture: texture, into: sprites)
        }
    }

    /// The snowcat picture, or the drawn stand-in if the picture is missing.
    /// Autumn's "plough": a gardener walking along the bottom with a leaf blower, two steps a second.
    private func appendLeafBlower(_ run: ToySystem.PloughRun, screen: CGRect, now: CFTimeInterval) {
        let library = pipeline.textures
        let step = Int(now * 3.4) % 2
        guard let art = library.texture(named: step == 0 ? "leafblower_walk1" : "leafblower_walk2")
                ?? library.texture(named: "leafblower_walk1") else { return }
        let size = SIMD2(Float(ToySystem.leafBlowerSize.x), Float(ToySystem.leafBlowerSize.y))
        let x = Float(run.x - Double(screen.minX)), y = Float(run.baseY - Double(screen.minY))
        let bob = Float(abs(sin(now * .pi * 3.4)) * 1.6)
        let facing = Float(run.direction)
        sprites.add(SpriteInstance(center: SIMD2(x, y + 2), size: SIMD2(size.x * 0.9, 9), mode: .shadow,
                                   color: SIMD4(0, 0, 0, 0.4)))
        sprites.add(SpriteInstance(center: SIMD2(x, y + size.y / 2 + bob), size: SIMD2(size.x * facing, size.y),
                                   mode: .texture), texture: art)
        // A faint rush of air from the nozzle, flickering.
        let nozzle = SIMD2(x + (Float(ToySystem.leafBlowerNozzle.x) - 0.5) * size.x * facing,
                           y + Float(ToySystem.leafBlowerNozzle.y) * size.y + bob)
        for i in 0..<5 {
            let t = Float((now * 2.6 + Double(i) * 0.2).truncatingRemainder(dividingBy: 1))
            let p = nozzle + SIMD2(facing * (8 + t * 70), -t * 26 + Float(sin(now * 9 + Double(i))) * 3)
            sprites.add(SpriteInstance(center: p, size: SIMD2(repeating: 10 + t * 26), mode: .glow,
                                       color: SIMD4(0.92, 0.95, 1, 0.16 * (1 - t))))
        }
    }

    private var ploughArt: MTLTexture? {
        pipeline.textures.texture(named: "plough") ?? ProceduralArt.plough(pipeline.textures)
    }

    /// Santa's sleigh crossing the top of the screen, and the presents it has dropped.
    private func appendSanta(toys: ToySystem, screen: CGRect, now: CFTimeInterval) {
        let library = pipeline.textures
        if let run = toys.sleigh, let art = library.texture(named: "sleigh") {
            let size = SIMD2(Float(ToySystem.sleighSize.x), Float(ToySystem.sleighSize.y))
            let bob = Float(sin(now * 2.1)) * 7
            let centre = SIMD2(Float(run.x - Double(screen.minX)), Float(run.y - Double(screen.minY)) + bob)
            if centre.x > -size.x, centre.x < Float(screen.width) + size.x {
                // A soft warm glow from the lantern and the sparkles behind.
                sprites.add(SpriteInstance(center: centre + SIMD2(-size.x * 0.3, -size.y * 0.1), size: SIMD2(size.x * 0.7, size.y),
                                           mode: .glow, color: SIMD4(1, 0.85, 0.5, 0.18)))
                sprites.add(SpriteInstance(center: centre, size: size, mode: .texture,
                                           rotation: Float(cos(now * 2.1)) * 0.025), texture: art)
            }
        }
        guard !toys.presents.isEmpty, let gift = library.texture(named: "gift") else { return }
        let h = Float(ToySystem.presentHeight), w = h * Float(ToySystem.giftAspect)
        for present in toys.presents {
            let alpha = toys.presentAlpha(present, now: now)
            guard alpha > 0 else { continue }
            var base = SIMD2(Float(present.position.x - Double(screen.minX)), Float(present.position.y - Double(screen.minY)))
            guard base.x > -w, base.x < Float(screen.width) + w, base.y > -h * 2, base.y < Float(screen.height) + h else { continue }
            if present.velocity != .zero {
                let age = now - toys.snapshotTime
                if age < SnowRenderer.maxExtrapolation { base += present.velocity * Float(age + SnowRenderer.displayLead) }
            }
            let landed = present.landedAt != nil
            if landed {
                sprites.add(SpriteInstance(center: SIMD2(base.x, base.y + 2), size: SIMD2(w * 1.1, 6), mode: .shadow,
                                           color: SIMD4(0, 0, 0, 0.4 * alpha)))
            }
            sprites.add(SpriteInstance(center: SIMD2(base.x, base.y + h / 2), size: SIMD2(w, h), mode: .texture,
                                       color: SIMD4(1, 1, 1, alpha), rotation: landed ? 0 : present.tilt), texture: gift)
        }
    }

    private func drawSprites(encoder: MTLRenderCommandEncoder, time: CFTimeInterval) {
        drawBatch(sprites, buffers: &spriteBuffers, encoder: encoder, time: time)
    }

    /// Draws everything in a batch, one call per run of sprites sharing a texture.
    private func drawBatch(_ sprites: SpriteBatch, buffers: inout [MTLBuffer?], encoder: MTLRenderCommandEncoder,
                           time: CFTimeInterval) {
        guard !sprites.isEmpty, let white = pipeline.textures.white else { return }
        let stride = MemoryLayout<SpriteInstance>.stride
        let length = sprites.instances.count * stride
        if buffers[slotIndex] == nil || buffers[slotIndex]!.length < length {
            buffers[slotIndex] = pipeline.device.makeBuffer(length: max(length * 2, 16 * 1024), options: .storageModeShared)
            buffers[slotIndex]?.label = "Sprites"
        }
        guard let buffer = buffers[slotIndex] else { return }
        sprites.instances.withUnsafeBytes { bytes in
            buffer.contents().copyMemory(from: bytes.baseAddress!, byteCount: length)
        }
        var uniforms = SpriteUniforms(viewSize: SIMD2(Float(viewSize.width), Float(viewSize.height)),
                                      time: Float(time.truncatingRemainder(dividingBy: 3600)),
                                      opacity: Float(opacity))
        encoder.setRenderPipelineState(pipeline.spriteState)
        encoder.setVertexBuffer(buffer, offset: 0, index: 0)
        encoder.setVertexBytes(&uniforms, length: MemoryLayout<SpriteUniforms>.stride, index: 1)
        encoder.setFragmentBytes(&uniforms, length: MemoryLayout<SpriteUniforms>.stride, index: 1)
        encoder.setFragmentSamplerState(pipeline.linearSampler, index: 0)
        for run in sprites.runs {
            encoder.setVertexBufferOffset(run.start * stride, index: 0)
            encoder.setFragmentTexture(run.texture ?? white, index: 0)
            encoder.drawPrimitives(type: .triangleStrip, vertexStart: 0, vertexCount: 4, instanceCount: run.count)
        }
    }

    // MARK: Effects

    /// Scrape frost along a drag, in view points.
    func scrape(from a: CGPoint, to b: CGPoint) {
        guard frostMask != nil else { return }
        frostMask?.scrape(from: SIMD2(Double(a.x), Double(a.y)), to: SIMD2(Double(b.x), Double(b.y)), radius: 30)
    }

    private func buildEffectSprites(effects: EffectsSystem, now: CFTimeInterval) {
        effectSprites.reset()
        let w = Float(viewSize.width), h = Float(viewSize.height)
        let fade = effects.cancelFade(now: now)
        switch effects.effect {
        case .bury(let start)?:
            buildBury(t: now - start, width: w, height: h, alpha: fade, timeline: effects.timeline, now: now)
        case .frost?:
            if frostSession != effects.session || frostMask == nil {
                frostSession = effects.session
                frostMask = FrostMask(screenSize: SIMD2(Double(w), Double(h)))
                if let mask = frostMask {
                    frostTexture = pipeline.textures.makeMask(width: mask.width, height: mask.height)
                }
            }
            if var mask = frostMask, let texture = frostTexture {
                if mask.dirty {
                    mask.values.withUnsafeBytes { bytes in
                        texture.replace(region: MTLRegionMake2D(0, 0, mask.width, mask.height), mipmapLevel: 0,
                                        withBytes: bytes.baseAddress!, bytesPerRow: mask.width)
                    }
                    mask.markClean()
                    frostMask = mask
                }
                let level = effects.frostLevel(now: now) * fade
                effectSprites.add(SpriteInstance(center: SIMD2(w / 2, h / 2), size: SIMD2(w, h), mode: .frost,
                                                 color: SIMD4(1, 1, 1, level)), texture: texture)
            }
        case nil:
            break
        }
    }

    private func buildBury(t: Double, width w: Float, height h: Float, alpha: Float, timeline: BuryTimeline, now: CFTimeInterval) {
        let white = SIMD4<Float>(1, 1, 1, alpha)
        let wavyTop = Float(SpriteInstance.WavyEdges.top.rawValue)
        switch timeline.phase(at: t) {
        case .rising(let progress):
            let eased = Float(progress * progress * (3 - 2 * progress))
            let top = (h + 40) * eased
            guard top > 1 else { return }
            effectSprites.add(SpriteInstance(center: SIMD2(w / 2, top / 2 - 10), size: SIMD2(w + 60, top + 20),
                                             mode: .snowSheet, color: white, p2: 0.37, p3: wavyTop))
        case .whiteout:
            effectSprites.add(SpriteInstance(center: SIMD2(w / 2, h / 2), size: SIMD2(w + 60, h + 60),
                                             mode: .snowSheet, color: white, p2: 0.37, p3: 0))
        case .clearing:
            let bandHeight = h / 3
            let plough = ploughArt
            for band in 0..<3 {
                let (progress, rightToLeft) = timeline.bandProgress(band, at: t)
                guard let range = BuryTimeline.coveredRange(width: Double(w), progress: progress, rightToLeft: rightToLeft) else { continue }
                let bottom = h - Float(band + 1) * bandHeight
                var x0 = Float(range.lowerBound), x1 = Float(range.upperBound)
                var flags = SpriteInstance.WavyEdges()
                if progress > 0 {
                    if rightToLeft { flags.insert(.right) } else { flags.insert(.left) }
                }
                if !flags.contains(.left) { x0 -= 30 }
                if !flags.contains(.right) { x1 += 30 }
                effectSprites.add(SpriteInstance(center: SIMD2((x0 + x1) / 2, bottom + bandHeight / 2),
                                                 size: SIMD2(x1 - x0, bandHeight + 24), mode: .snowSheet, color: white,
                                                 p2: 0.21 * Float(band + 1), p3: Float(flags.rawValue)))
                // The big plough at the cut edge while this band clears.
                if progress > 0, progress < 1, let plough {
                    let ph = bandHeight * 0.62, pw = ph * 480 / 259
                    let edge = rightToLeft ? x1 : x0
                    let centreX = rightToLeft ? edge + pw * 0.5 : edge - pw * 0.5
                    var sprite = SpriteInstance(center: SIMD2(centreX, bottom + 10 + ph / 2), size: SIMD2(pw, ph),
                                                mode: .texture, color: white)
                    if rightToLeft { sprite.flipX() }
                    effectSprites.add(SpriteInstance(center: SIMD2(centreX, bottom + 12), size: SIMD2(pw, 16),
                                                     mode: .shadow, color: SIMD4(0, 0, 0, 0.4 * alpha)))
                    effectSprites.add(sprite, texture: plough)
                    let flash = Float(max(0, sin(now * 6)))
                    let beaconX = centreX + (rightToLeft ? pw * 0.31 : -pw * 0.31)
                    effectSprites.add(SpriteInstance(center: SIMD2(beaconX, bottom + 10 + ph * 0.96), size: SIMD2(repeating: ph * 0.5),
                                                     mode: .glow, color: SIMD4(1, 0.62, 0.1, 0.9 * flash * alpha)))
                }
            }
        case .strips(let fade):
            let stripAlpha = Float(1 - fade) * alpha
            let flags = Float(SpriteInstance.WavyEdges([.top, .bottom]).rawValue)
            for i in 1...2 {
                effectSprites.add(SpriteInstance(center: SIMD2(w / 2, h * Float(i) / 3), size: SIMD2(w + 60, 34),
                                                 mode: .snowSheet, color: SIMD4(1, 1, 1, stripAlpha),
                                                 p2: 0.5 + Float(i) * 0.1, p3: flags))
            }
        case .done:
            break
        }
    }

    private func drawChunks(encoder: MTLRenderCommandEncoder) {
        guard let settled, !settled.chunks.isEmpty else { return }
        let screen = screenFrame
        scratchChunks.removeAll(keepingCapacity: true)
        for chunk in settled.chunks {
            let x = chunk.position.x - Double(screen.minX)
            let y = chunk.position.y - Double(screen.minY)
            let r = Double(chunk.radius) * 2
            guard x > -r, x < Double(screen.width) + r, y > -r, y < Double(screen.height) + r else { continue }
            scratchChunks.append(SIMD4(Float(x), Float(y), chunk.radius, chunk.seed))
        }
        guard !scratchChunks.isEmpty else { return }

        let length = scratchChunks.count * MemoryLayout<SIMD4<Float>>.stride
        if chunkBuffers[slotIndex] == nil || chunkBuffers[slotIndex]!.length < length {
            chunkBuffers[slotIndex] = pipeline.device.makeBuffer(length: max(length * 2, 16 * 1024), options: .storageModeShared)
            chunkBuffers[slotIndex]?.label = "Falling clumps"
        }
        guard let buffer = chunkBuffers[slotIndex] else { return }
        scratchChunks.withUnsafeBytes { bytes in
            buffer.contents().copyMemory(from: bytes.baseAddress!, byteCount: length)
        }
        var uniforms = PileUniforms(viewSize: SIMD2(Float(viewSize.width), Float(viewSize.height)),
                                    opacity: Float(opacity))
        encoder.setRenderPipelineState(pipeline.chunkState)
        encoder.setVertexBuffer(buffer, offset: 0, index: 0)
        encoder.setVertexBytes(&uniforms, length: MemoryLayout<PileUniforms>.stride, index: 1)
        encoder.drawPrimitives(type: .triangleStrip, vertexStart: 0, vertexCount: 4, instanceCount: scratchChunks.count)
    }

    /// Converts the piles that touch this screen into screen-local triangle strips.
    private func buildPileVertices(from drawables: [PileDrawable], into slot: inout PileSlot) {
        scratchVertices.removeAll(keepingCapacity: true)
        slot.draws.removeAll(keepingCapacity: true)
        let screen = screenFrame
        for pile in drawables {
            guard pile.maxX > Double(screen.minX), pile.originX < Double(screen.maxX),
                  pile.baselineY >= Double(screen.minY) - 2, pile.baselineY <= Double(screen.maxY) + 2
            else { continue }
            let originX = Float(pile.originX - Double(screen.minX))
            let baselineY = Float(pile.baselineY - Double(screen.minY))
            for segment in pile.segments {
                let start = scratchVertices.count
                let count = PileGeometry.appendStrip(heights: pile.heights, segment: segment, originX: originX,
                                                     baselineY: baselineY, cellWidth: Float(pile.cellWidth),
                                                     into: &scratchVertices)
                if count >= 4 { slot.draws.append((start, count, pile.velocity, pile.timestamp)) }
            }
        }
        guard !scratchVertices.isEmpty else { return }
        let length = scratchVertices.count * MemoryLayout<PileVertex>.stride
        if slot.buffer == nil || slot.buffer!.length < length {
            // Grow with headroom so dragging windows around does not reallocate every frame.
            slot.buffer = pipeline.device.makeBuffer(length: max(length * 3 / 2, 64 * 1024), options: .storageModeShared)
            slot.buffer?.label = "Settled snow"
        }
        guard let buffer = slot.buffer else { slot.draws.removeAll(); return }
        scratchVertices.withUnsafeBytes { bytes in
            buffer.contents().copyMemory(from: bytes.baseAddress!, byteCount: length)
        }
    }

    private func stepOpacity(dt: Double) {
        let step = dt / fadeDuration
        if opacity < targetOpacity {
            opacity = min(targetOpacity, opacity + step)
        } else if opacity > targetOpacity {
            opacity = max(targetOpacity, opacity - step)
        }
    }
}
