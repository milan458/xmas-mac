import CozyKit
import Metal

/// Metal objects shared by every screen: device, queue and the compiled snow pipeline.
final class SnowPipeline {
    static let pixelFormat: MTLPixelFormat = .bgra8Unorm

    let device: MTLDevice
    let queue: MTLCommandQueue
    let renderState: MTLRenderPipelineState

    private init(device: MTLDevice, queue: MTLCommandQueue, renderState: MTLRenderPipelineState) {
        self.device = device
        self.queue = queue
        self.renderState = renderState
    }

    static func make() -> SnowPipeline? {
        guard let device = MTLCreateSystemDefaultDevice(),
              let queue = device.makeCommandQueue() else { return nil }
        do {
            let library = try device.makeLibrary(source: SnowShaderSource.metal, options: nil)
            let descriptor = MTLRenderPipelineDescriptor()
            descriptor.label = "Falling snow"
            descriptor.vertexFunction = library.makeFunction(name: SnowShaderSource.vertexFunction)
            descriptor.fragmentFunction = library.makeFunction(name: SnowShaderSource.fragmentFunction)

            // Premultiplied alpha "over" blending onto a transparent layer.
            let color = descriptor.colorAttachments[0]!
            color.pixelFormat = pixelFormat
            color.isBlendingEnabled = true
            color.rgbBlendOperation = .add
            color.alphaBlendOperation = .add
            color.sourceRGBBlendFactor = .one
            color.sourceAlphaBlendFactor = .one
            color.destinationRGBBlendFactor = .oneMinusSourceAlpha
            color.destinationAlphaBlendFactor = .oneMinusSourceAlpha

            let state = try device.makeRenderPipelineState(descriptor: descriptor)
            return SnowPipeline(device: device, queue: queue, renderState: state)
        } catch {
            NSLog("CozyApp: failed to build the snow pipeline: \(error)")
            return nil
        }
    }
}
