import CozyKit
import AppKit
import MetalKit

/// The overlay window, Metal view and renderer for one screen.
final class ScreenOverlay {
    private let window: OverlayWindow
    private let view: OverlayView
    private let renderer: SnowRenderer
    private var weather: WeatherLayers?
    private var occlusionObserver: NSObjectProtocol?
    private var config: OverlayConfig?
    private let screenID: String

    init?(screen: NSScreen, pipeline: SnowPipeline, settled: SettledSnow, toys: ToySystem, effects: EffectsSystem,
          extras: ExtrasSystem, play: PlaySystem, companion: CompanionSystem) {
        let window = OverlayWindow(screen: screen)
        screenID = screen.stableID
        let view = OverlayView(frame: NSRect(origin: .zero, size: screen.frame.size), device: pipeline.device)
        view.colorPixelFormat = SnowPipeline.pixelFormat
        view.clearColor = MTLClearColor(red: 0, green: 0, blue: 0, alpha: 0)
        view.framebufferOnly = true
        view.layer?.isOpaque = false
        view.isPaused = true
        view.enableSetNeedsDisplay = false

        guard let renderer = SnowRenderer(pipeline: pipeline, viewSize: screen.frame.size) else { return nil }
        renderer.settled = settled
        renderer.toys = toys
        renderer.effects = effects
        renderer.extras = extras
        renderer.play = play
        renderer.companion = companion
        view.onDrag = { [weak renderer] from, to in renderer?.scrape(from: from, to: to) }
        view.onClick = { [weak effects] in
            // A click stops the bury; during frost a click is a scrape.
            if case .bury(let start)? = effects?.effect, CACurrentMediaTime() - start > 1 { effects?.cancel() }
        }
        view.onEscape = { [weak effects] in effects?.cancel() }
        view.onDoubleClick = { [weak effects] in
            // Double-click thaws the frost; for the bury it is just a click.
            effects?.cancel()
        }
        view.onPress = { [weak toys, weak companion] point in
            if toys?.grabSnowball(at: SIMD2(Double(point.x), Double(point.y))) == true { return true }
            return companion?.press(at: point) ?? false
        }
        view.onRelease = { [weak toys, weak companion] in
            toys?.releaseSnowball()
            companion?.release()
        }
        renderer.screenFrame = screen.frame
        view.delegate = renderer
        window.contentView = view

        self.window = window
        self.view = view
        self.renderer = renderer
        if let layer = view.layer { weather = WeatherLayers(host: layer) }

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
        var config = config
        if config.disabledDisplays.contains(screenID) { config.enabled = false }
        self.config = config
        window.level = OverlayWindow.level(behindWindows: config.behindWindows)
        window.sharingType = config.showInScreenRecordings ? .readOnly : .none
        view.preferredFramesPerSecond = config.framesPerSecond
        renderer.tuning = SnowRenderer.Tuning(intensity: config.intensity,
                                              speedMultiplier: config.speedMultiplier,
                                              swayScale: config.swayScale,
                                              gustScale: config.gustScale,
                                              storm: config.storm,
                                              precipitation: config.precipitation)
        renderer.targetOpacity = config.enabled ? 1 : 0
        weather?.setFog(config.enabled && config.fog, drift: !config.reduceMotion)
        // Nothing to pick up while the snow is going away.
        if !config.enabled { window.catchesPointer = false }
        if config.enabled && !window.isVisible {
            window.orderFrontRegardless()
        }
        updatePaused()
    }

    /// The "days to Christmas" marker; only the main screen shows it.
    func setDriftMarker(_ text: String?, height: CGFloat) {
        let shown = config?.enabled == true && config?.precipitation == .snow ? text : nil
        weather?.setDriftMarker(shown, height: height, scale: window.backingScaleFactor)
    }

    /// A lightning flash over this screen.
    func flash() {
        guard config?.enabled == true, config?.thunder == true, window.isVisible else { return }
        weather?.flash()
    }

    /// Render only while the window is on screen and something is visible or fading.
    private func updatePaused() {
        let onScreen = window.isVisible && window.occlusionState.contains(.visible)
        let hasSomethingToDraw = (config?.enabled ?? false) || renderer.opacity > 0
        view.isPaused = !(onScreen && hasSomethingToDraw)
    }

    private func hideIfStillDisabled() {
        guard config?.enabled != true else { return }
        window.catchesPointer = false
        view.isPaused = true
        window.orderOut(nil)
    }

    /// Take clicks where a snowball is under the pointer (or one is carried), or let them through.
    func setCatchesPointer(_ catches: Bool) {
        window.catchesPointer = catches && config?.enabled == true && window.isVisible
    }

    /// Take clicks and keys (effects) or let everything through.
    func setInteractive(_ interactive: Bool, takeKeys: Bool) {
        window.interactive = interactive
        if interactive {
            if !window.isVisible { window.orderFrontRegardless() }
            if takeKeys {
                NSApp.activate()
                window.makeKey()
                window.makeFirstResponder(view)
            }
        } else if window.isKeyWindow {
            window.resignKey()
        }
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
