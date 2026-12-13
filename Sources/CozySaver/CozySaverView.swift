import CozyKit
import MetalKit
import ScreenSaver

/// The screen saver: the app's falling snow over a night sky, with a drift building up along the
/// bottom. Uses the same flake shader and snow model as the app (CozyKit), so it looks the same.
/// Built as a dynamic library and wrapped in CozyApp.saver by scripts/bundle.sh.
@objc(CozySaverView)
final class CozySaverView: ScreenSaverView {
    private var metalView: MTKView?
    private var renderer: SaverRenderer?
    private var stopObserver: NSObjectProtocol?

    override init?(frame: NSRect, isPreview: Bool) {
        super.init(frame: frame, isPreview: isPreview)
        setUp()
    }

    required init?(coder: NSCoder) {
        super.init(coder: coder)
        setUp()
    }

    deinit {
        if let stopObserver { DistributedNotificationCenter.default().removeObserver(stopObserver) }
    }

    private func setUp() {
        animationTimeInterval = 1.0 / 30
        wantsLayer = true
        guard let device = MTLCreateSystemDefaultDevice() else { return }
        let view = MTKView(frame: bounds, device: device)
        view.autoresizingMask = [.width, .height]
        view.colorPixelFormat = .bgra8Unorm
        view.isPaused = true
        view.enableSetNeedsDisplay = false
        view.framebufferOnly = true
        guard let renderer = SaverRenderer(device: device, size: bounds.size, preview: isPreview) else { return }
        view.delegate = renderer
        addSubview(view)
        metalView = view
        self.renderer = renderer
        // Since macOS 14 the screen saver host keeps savers alive after they are dismissed; stop
        // drawing when it says the saver is going away.
        stopObserver = DistributedNotificationCenter.default().addObserver(
            forName: Notification.Name("com.apple.screensaver.willstop"), object: nil, queue: .main
        ) { [weak self] _ in
            self?.stopAnimation()
        }
    }

    override func startAnimation() {
        super.startAnimation()
        renderer?.resetClock()
    }

    override func animateOneFrame() {
        metalView?.draw()
    }

    override var hasConfigureSheet: Bool { false }
    override var configureSheet: NSWindow? { nil }
}

/// Night sky, falling flakes, and a drift along the bottom.
private final class SaverRenderer: NSObject, MTKViewDelegate {
    private let queue: MTLCommandQueue
    private let flakeState: MTLRenderPipelineState
    private let pileState: MTLRenderPipelineState
    private var field: SnowField
    private var flakes: MTLBuffer
    private var size: CGSize
    private var motion = SnowMotion()
    private let wind = WindModel()
    private var pile: SnowPile
    private var pileVertices: [PileVertex] = []
    private var last: CFTimeInterval?
    private let device: MTLDevice
    private let intensity: Double

    init?(device: MTLDevice, size: CGSize, preview: Bool) {
        guard let queue = device.makeCommandQueue(),
              let library = try? device.makeLibrary(source: SnowShaderSource.metal, options: nil),
              let flakeState = SaverRenderer.state(device, library, SnowShaderSource.vertexFunction, SnowShaderSource.fragmentFunction),
              let pileState = SaverRenderer.state(device, library, SnowShaderSource.pileVertexFunction, SnowShaderSource.pileFragmentFunction)
        else { return nil }
        self.device = device
        self.queue = queue
        self.flakeState = flakeState
        self.pileState = pileState
        self.size = size
        intensity = preview ? 0.5 : 0.75
        field = SnowField.make(viewSize: SIMD2(Double(size.width), Double(size.height)), seed: UInt64.random(in: 0...UInt64.max))
        guard let buffer = SaverRenderer.buffer(device, field) else { return nil }
        flakes = buffer
        pile = SnowPile(width: Double(size.width), maxHeight: Float(max(30, size.height * 0.09)), cornerRadius: 0,
                        seed: UInt64.random(in: 0...UInt64.max))
        super.init()
    }

    func resetClock() { last = nil }

    private static func state(_ device: MTLDevice, _ library: MTLLibrary, _ vertex: String, _ fragment: String) -> MTLRenderPipelineState? {
        let descriptor = MTLRenderPipelineDescriptor()
        descriptor.vertexFunction = library.makeFunction(name: vertex)
        descriptor.fragmentFunction = library.makeFunction(name: fragment)
        let color = descriptor.colorAttachments[0]!
        color.pixelFormat = .bgra8Unorm
        color.isBlendingEnabled = true
        color.sourceRGBBlendFactor = .one
        color.sourceAlphaBlendFactor = .one
        color.destinationRGBBlendFactor = .oneMinusSourceAlpha
        color.destinationAlphaBlendFactor = .oneMinusSourceAlpha
        return try? device.makeRenderPipelineState(descriptor: descriptor)
    }

    private static func buffer(_ device: MTLDevice, _ field: SnowField) -> MTLBuffer? {
        field.instances.withUnsafeBytes { bytes in
            bytes.baseAddress.flatMap { device.makeBuffer(bytes: $0, length: bytes.count, options: .storageModeShared) }
        }
    }

    func mtkView(_ view: MTKView, drawableSizeWillChange newSize: CGSize) {
        let points = view.bounds.size
        guard points != size, points.width > 0, points.height > 0 else { return }
        size = points
        field = SnowField.make(viewSize: SIMD2(Double(points.width), Double(points.height)), seed: UInt64.random(in: 0...UInt64.max))
        if let buffer = SaverRenderer.buffer(device, field) { flakes = buffer }
        pile = SnowPile(width: Double(points.width), maxHeight: Float(max(30, points.height * 0.09)), cornerRadius: 0,
                        seed: UInt64.random(in: 0...UInt64.max))
    }

    func draw(in view: MTKView) {
        let now = CACurrentMediaTime()
        let dt = min(now - (last ?? now), 1.0 / 15)
        last = now
        let margin = SnowPreset.margin
        motion.advance(dt: dt, speedMultiplier: 1,
                       windVelocity: wind.velocity(at: motion.clock, gustScale: 1, storm: 0),
                       layers: SnowPreset.layers,
                       wrapSize: SIMD2(Double(size.width) + 2 * Double(margin.x), Double(size.height) + 2 * Double(margin.y)))
        pile.accumulate(dt: Float(dt), rate: 0.9, visible: [0..<pile.heights.count])

        // A deep blue night, a little lighter towards the horizon.
        view.clearColor = MTLClearColor(red: 0.03, green: 0.06, blue: 0.14, alpha: 1)
        guard let pass = view.currentRenderPassDescriptor, let drawable = view.currentDrawable,
              let commands = queue.makeCommandBuffer(),
              let encoder = commands.makeRenderCommandEncoder(descriptor: pass) else { return }
        let viewSize = SIMD2(Float(size.width), Float(size.height))

        pileVertices.removeAll(keepingCapacity: true)
        let count = PileGeometry.appendStrip(heights: pile.heights, segment: 0..<pile.heights.count, originX: 0,
                                             baselineY: 0, cellWidth: pile.cellWidth, into: &pileVertices)
        if count >= 4 {
            var uniforms = PileUniforms(viewSize: viewSize, opacity: 1)
            var offset = SIMD2<Float>.zero
            encoder.setRenderPipelineState(pileState)
            // Too big for setVertexBytes (4 KB); a fresh small buffer each frame is fine at 30 fps.
            let buffer = pileVertices.withUnsafeBytes { bytes in
                device.makeBuffer(bytes: bytes.baseAddress!, length: bytes.count, options: .storageModeShared)
            }
            encoder.setVertexBuffer(buffer, offset: 0, index: 0)
            encoder.setVertexBytes(&uniforms, length: MemoryLayout<PileUniforms>.stride, index: 1)
            encoder.setFragmentBytes(&uniforms, length: MemoryLayout<PileUniforms>.stride, index: 1)
            encoder.setVertexBytes(&offset, length: MemoryLayout<SIMD2<Float>>.stride, index: 2)
            encoder.drawPrimitives(type: .triangleStrip, vertexStart: 0, vertexCount: count)
        }

        var uniforms = motion.uniforms(viewSize: viewSize, opacity: 1, swayScale: 1)
        var cursor = SIMD4<Float>.zero
        encoder.setRenderPipelineState(flakeState)
        encoder.setVertexBuffer(flakes, offset: 0, index: 0)
        encoder.setVertexBytes(&uniforms, length: MemoryLayout<SnowUniforms>.stride, index: 1)
        encoder.setVertexBytes(&cursor, length: MemoryLayout<SIMD4<Float>>.stride, index: 3)
        let stride = MemoryLayout<FlakeInstance>.stride
        for layer in field.layerRanges.indices {
            let n = field.drawCount(layer: layer, intensity: intensity)
            guard n > 0 else { continue }
            var index = UInt32(layer)
            encoder.setVertexBufferOffset(field.layerRanges[layer].lowerBound * stride, index: 0)
            encoder.setVertexBytes(&index, length: MemoryLayout<UInt32>.stride, index: 2)
            encoder.drawPrimitives(type: .triangleStrip, vertexStart: 0, vertexCount: 4, instanceCount: n)
        }
        encoder.endEncoding()
        commands.present(drawable)
        commands.commit()
    }
}
