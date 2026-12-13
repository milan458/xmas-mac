import CozyKit
import Metal

/// Metal objects shared by every screen: device, queue and the compiled snow pipeline.
final class SnowPipeline {
    static let pixelFormat: MTLPixelFormat = .bgra8Unorm

    let device: MTLDevice
    let queue: MTLCommandQueue
    /// Falling flakes.
    let renderState: MTLRenderPipelineState
    /// Settled snow on edges.
    let pileState: MTLRenderPipelineState
    /// Clumps falling off windows.
    let chunkState: MTLRenderPipelineState
    /// Rain streaks: the flake vertex shader with a streak fragment.
    let rainState: MTLRenderPipelineState
    /// Toys, glows, shadows, snowballs and full-screen effects.
    let spriteState: MTLRenderPipelineState
    let linearSampler: MTLSamplerState
    let textures: TextureLibrary

    private init(device: MTLDevice, queue: MTLCommandQueue, renderState: MTLRenderPipelineState,
                 pileState: MTLRenderPipelineState, chunkState: MTLRenderPipelineState, rainState: MTLRenderPipelineState,
                 spriteState: MTLRenderPipelineState, linearSampler: MTLSamplerState) {
        self.device = device
        self.queue = queue
        self.renderState = renderState
        self.pileState = pileState
        self.chunkState = chunkState
        self.rainState = rainState
        self.spriteState = spriteState
        self.linearSampler = linearSampler
        self.textures = TextureLibrary(device: device)
    }

    static func make() -> SnowPipeline? {
        guard let device = MTLCreateSystemDefaultDevice(),
              let queue = device.makeCommandQueue() else { return nil }
        do {
            let library = try device.makeLibrary(source: SnowShaderSource.metal, options: nil)
            let flakes = try makeState(device: device, library: library, label: "Falling snow",
                                       vertex: SnowShaderSource.vertexFunction,
                                       fragment: SnowShaderSource.fragmentFunction)
            let piles = try makeState(device: device, library: library, label: "Settled snow",
                                      vertex: SnowShaderSource.pileVertexFunction,
                                      fragment: SnowShaderSource.pileFragmentFunction)
            let chunks = try makeState(device: device, library: library, label: "Falling clumps",
                                       vertex: SnowShaderSource.chunkVertexFunction,
                                       fragment: SnowShaderSource.chunkFragmentFunction)
            let rain = try makeState(device: device, library: library, label: "Rain",
                                     vertex: SnowShaderSource.vertexFunction,
                                     fragment: SnowShaderSource.rainFragmentFunction)
            let spriteLibrary = try device.makeLibrary(source: SpriteShaderSource.metal, options: nil)
            let sprites = try makeState(device: device, library: spriteLibrary, label: "Sprites",
                                        vertex: SpriteShaderSource.vertexFunction,
                                        fragment: SpriteShaderSource.fragmentFunction)
            let samplerDescriptor = MTLSamplerDescriptor()
            samplerDescriptor.minFilter = .linear
            samplerDescriptor.magFilter = .linear
            samplerDescriptor.mipFilter = .linear
            samplerDescriptor.sAddressMode = .clampToEdge
            samplerDescriptor.tAddressMode = .clampToEdge
            guard let sampler = device.makeSamplerState(descriptor: samplerDescriptor) else { return nil }
            return SnowPipeline(device: device, queue: queue, renderState: flakes, pileState: piles, chunkState: chunks,
                                rainState: rain, spriteState: sprites, linearSampler: sampler)
        } catch {
            NSLog("SkyDrift: failed to build the snow pipeline: \(error)")
            return nil
        }
    }

    private static func makeState(device: MTLDevice, library: MTLLibrary, label: String,
                                  vertex: String, fragment: String) throws -> MTLRenderPipelineState {
        let descriptor = MTLRenderPipelineDescriptor()
        descriptor.label = label
        descriptor.vertexFunction = library.makeFunction(name: vertex)
        descriptor.fragmentFunction = library.makeFunction(name: fragment)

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
        return try device.makeRenderPipelineState(descriptor: descriptor)
    }
}
