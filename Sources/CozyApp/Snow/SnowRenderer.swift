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
        motion.advance(dt: dt,
                       speedMultiplier: tuning.speedMultiplier,
                       windVelocity: wind.velocity(at: motion.clock, gustScale: tuning.gustScale),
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
        slotIndex = (slotIndex + 1) % SnowRenderer.framesInFlight

        if opacity > 0 {
            settled?.step(now: now)
            drawPiles(encoder: encoder)
            toys?.step(now: now)
            buildToySprites(now: now)
            drawSprites(encoder: encoder, time: now)
            drawChunks(encoder: encoder)
        }

        if opacity > 0 {
            var uniforms = motion.uniforms(viewSize: SIMD2(Float(viewSize.width), Float(viewSize.height)),
                                           opacity: Float(opacity),
                                           swayScale: Float(tuning.swayScale))
            encoder.setRenderPipelineState(pipeline.renderState)
            encoder.setVertexBuffer(flakeBuffer, offset: 0, index: 0)
            encoder.setVertexBytes(&uniforms, length: MemoryLayout<SnowUniforms>.stride, index: 1)
            let stride = MemoryLayout<FlakeInstance>.stride
            for layer in field.layerRanges.indices {
                let count = field.drawCount(layer: layer, intensity: tuning.intensity)
                guard count > 0 else { continue }
                var layerIndex = UInt32(layer)
                encoder.setVertexBufferOffset(field.layerRanges[layer].lowerBound * stride, index: 0)
                encoder.setVertexBytes(&layerIndex, length: MemoryLayout<UInt32>.stride, index: 2)
                encoder.drawPrimitives(type: .triangleStrip, vertexStart: 0, vertexCount: 4, instanceCount: count)
            }
        }
        encoder.endEncoding()
        commands.present(drawable)
        commands.commit()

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
        if !toys.lights.isEmpty, let bulb = ProceduralArt.bulb(pipeline.textures) {
            for string in toys.lights {
                var origin = SIMD2(Float(string.origin.x - Double(screen.minX)), Float(string.origin.y - Double(screen.minY)))
                guard origin.y > -20, origin.y < Float(screen.height) + 20 else { continue }
                if string.velocity != .zero {
                    let age = now - string.timestamp
                    if age < SnowRenderer.maxExtrapolation { origin += string.velocity * Float(age + SnowRenderer.displayLead) }
                }
                ToySprites.appendLights(string, origin: origin, time: now, bulb: bulb, into: sprites)
            }
        }
        guard !toys.drawables.isEmpty else { return }
        let library = pipeline.textures
        var textures = ToySprites.Textures()
        for toy in toys.drawables {
            switch toy.kind {
            case .tree: textures.tree = library.texture(named: "tree")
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
    }

    /// Draws everything in `sprites`, one call per run of sprites sharing a texture.
    private func drawSprites(encoder: MTLRenderCommandEncoder, time: CFTimeInterval) {
        guard !sprites.isEmpty, let white = pipeline.textures.white else { return }
        let stride = MemoryLayout<SpriteInstance>.stride
        let length = sprites.instances.count * stride
        if spriteBuffers[slotIndex] == nil || spriteBuffers[slotIndex]!.length < length {
            spriteBuffers[slotIndex] = pipeline.device.makeBuffer(length: max(length * 2, 16 * 1024), options: .storageModeShared)
            spriteBuffers[slotIndex]?.label = "Sprites"
        }
        guard let buffer = spriteBuffers[slotIndex] else { return }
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
