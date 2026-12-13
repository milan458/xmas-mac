import AppKit
import MetalKit

/// The overlay window, Metal view and renderer for one screen.
final class ScreenOverlay {
    private let window: OverlayWindow
    private let view: MTKView
    private let renderer: SnowRenderer
    private var occlusionObserver: NSObjectProtocol?
    private var config: OverlayConfig?

    init?(screen: NSScreen, pipeline: SnowPipeline, settled: SettledSnow, toys: ToySystem) {
        let window = OverlayWindow(screen: screen)
        let view = MTKView(frame: NSRect(origin: .zero, size: screen.frame.size), device: pipeline.device)
        view.colorPixelFormat = SnowPipeline.pixelFormat
        view.clearColor = MTLClearColor(red: 0, green: 0, blue: 0, alpha: 0)
        view.framebufferOnly = true
        view.layer?.isOpaque = false
        view.isPaused = true
        view.enableSetNeedsDisplay = false

        guard let renderer = SnowRenderer(pipeline: pipeline, viewSize: screen.frame.size) else { return nil }
        renderer.settled = settled
        renderer.toys = toys
        renderer.screenFrame = screen.frame
        view.delegate = renderer
        window.contentView = view

        self.window = window
        self.view = view
        self.renderer = renderer

        renderer.onFadedOut = { [weak self] in
            // Fully faded: take the window off screen and stop the display link.
            DispatchQueue.main.async { self?.hideIfStillDisabled() }
        }
        occlusionObserver = NotificationCenter.default.addObserver(
            forName: NSWindow.didChangeOcclusionStateNotification, object: window, queue: .main
        ) { [weak self] _ in
            self?.updatePaused()
        }
    }

    func apply(_ config: OverlayConfig) {
        self.config = config
        window.level = OverlayWindow.level(behindWindows: config.behindWindows)
        window.sharingType = config.showInScreenRecordings ? .readOnly : .none
        view.preferredFramesPerSecond = config.framesPerSecond
        renderer.tuning = SnowRenderer.Tuning(intensity: config.intensity,
                                              speedMultiplier: config.speedMultiplier,
                                              swayScale: config.swayScale,
                                              gustScale: config.gustScale)
        renderer.targetOpacity = config.enabled ? 1 : 0
        if config.enabled && !window.isVisible {
            window.orderFrontRegardless()
        }
        updatePaused()
    }

    /// Render only while the window is on screen and something is visible or fading.
    private func updatePaused() {
        let onScreen = window.isVisible && window.occlusionState.contains(.visible)
        let hasSomethingToDraw = (config?.enabled ?? false) || renderer.opacity > 0
        view.isPaused = !(onScreen && hasSomethingToDraw)
    }

    private func hideIfStillDisabled() {
        guard config?.enabled != true else { return }
        view.isPaused = true
        window.orderOut(nil)
    }

    func tearDown() {
        if let occlusionObserver { NotificationCenter.default.removeObserver(occlusionObserver) }
        occlusionObserver = nil
        view.isPaused = true
        view.delegate = nil
        window.orderOut(nil)
        window.close()
    }
}
