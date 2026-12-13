import CozyKit
import MetalKit
import QuartzCore

/// Draws the falling snow for one screen. All flakes live in one static buffer; each frame the CPU
/// only advances a few offsets and uploads 64 bytes of uniforms.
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

    private let pipeline: SnowPipeline
    private let layers = SnowPreset.layers
    private let fadeDuration: Double = 1.5
    private let wind = WindModel()
    private var field: SnowField
    private var flakeBuffer: MTLBuffer
    private var viewSize: CGSize
    private var motion = SnowMotion()
    private var lastTimestamp: CFTimeInterval?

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

        guard let pass = view.currentRenderPassDescriptor,
              let drawable = view.currentDrawable,
              let commands = pipeline.queue.makeCommandBuffer(),
              let encoder = commands.makeRenderCommandEncoder(descriptor: pass)
        else { return }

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

    private func stepOpacity(dt: Double) {
        let step = dt / fadeDuration
        if opacity < targetOpacity {
            opacity = min(targetOpacity, opacity + step)
        } else if opacity > targetOpacity {
            opacity = max(targetOpacity, opacity - step)
        }
    }
}
