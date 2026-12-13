import CozyKit
import AppKit
import Combine
import MetalKit

/// What every screen's overlay should do right now, derived from settings and system conditions.
struct OverlayConfig: Equatable {
    var enabled: Bool
    var intensity: Double
    var behindWindows: Bool
    var pileOnWindows: Bool
    var showInScreenRecordings: Bool
    var showTree: Bool
    var showGift: Bool
    var showSanta: Bool
    var showCampfire: Bool
    var showLights: Bool
    /// Why the snow is hidden for now (a call, an excluded app), if it is.
    var pausedReason: String?
    var disabledDisplays: [String]
    var precipitation: Precipitation
    var framesPerSecond: Int
    var speedMultiplier: Double
    var swayScale: Double
    var gustScale: Double
    /// 0 calm to 1 blizzard: brings in strong gusts.
    var storm: Double

    init(settings: AppSettings, conditions: SystemConditions, screensAsleep: Bool,
         calls: CallMonitor = .shared, frontApp: FrontApp = .shared) {
        if settings.fadeDuringCalls && calls.inCall {
            pausedReason = calls.cameraInUse ? "Camera in use" : "Microphone in use"
        } else if let front = frontApp.bundleID, settings.excludedApps.contains(front) {
            pausedReason = "Hidden for the app in front"
        } else {
            pausedReason = nil
        }
        disabledDisplays = settings.disabledDisplays
        var userIntensity = settings.intensity
        var forecastStorm = 0.0
        switch settings.weather {
        case .snow: precipitation = .snow
        case .rain: precipitation = .rain
        case .live:
            if let live = WeatherService.shared.current {
                precipitation = live.precipitation
                // The slider scales the forecast: Light to Blizzard is a quarter to double.
                userIntensity = min(1, live.intensity * (0.25 + settings.intensity * 1.75))
                forecastStorm = WindModel.storm(windSpeed: live.windSpeed)
            } else {
                precipitation = .snow
            }
        }
        storm = max(forecastStorm, WindModel.storm(intensity: userIntensity))
        enabled = settings.snowEnabled && !screensAsleep && pausedReason == nil
        behindWindows = settings.behindWindows
        pileOnWindows = settings.pileOnWindows
        showInScreenRecordings = settings.showInScreenRecordings
        showTree = settings.showTree
        showGift = settings.showGift
        showSanta = settings.showSanta
        showCampfire = settings.showCampfire
        showLights = settings.showLights

        // Low Power Mode: fewer flakes. Low Power Mode or battery: 30 fps.
        intensity = conditions.lowPowerMode ? min(userIntensity, 0.5) : userIntensity
        framesPerSecond = (conditions.lowPowerMode || conditions.onBattery) ? 30 : 60

        // Reduce Motion: slower, steadier fall.
        speedMultiplier = conditions.reduceMotion ? 0.55 : 1
        swayScale = conditions.reduceMotion ? 0.35 : 1
        gustScale = conditions.reduceMotion ? 0.3 : 1
    }
}

/// Owns one overlay per screen, the window tracker and the settled snow, and keeps them in step
/// with settings, screens and sleep.
final class OverlayManager {
    private let settings: AppSettings
    private let conditions: SystemConditions
    private let pipeline: SnowPipeline
    private let tracker = WindowTracker()
    private let settled = SettledSnow()
    private let toys: ToySystem
    private let effects = EffectsSystem()
    private var appBeforeEffect: NSRunningApplication?
    private var trackerRunning = false
    private var overlays: [ScreenOverlay] = []
    private var observers: [(NotificationCenter, NSObjectProtocol)] = []
    private var cancellables = Set<AnyCancellable>()
    private var screensAsleep = false
    /// Locked screen or another user's session in front: nothing of ours is visible, so draw nothing.
    private var screenLocked = false
    private var sessionInactive = false

    init?(settings: AppSettings, conditions: SystemConditions) {
        guard let pipeline = SnowPipeline.make() else { return nil }
        self.settings = settings
        self.conditions = conditions
        self.pipeline = pipeline
        self.toys = ToySystem(settled: settled, device: pipeline.device)
    }

    deinit {
        for (center, token) in observers { center.removeObserver(token) }
    }

    private var config: OverlayConfig {
        OverlayConfig(settings: settings, conditions: conditions,
                      screensAsleep: screensAsleep || screenLocked || sessionInactive)
    }

    func start() {
        tracker.onSnapshot = { [weak self] snapshot in
            self?.settled.update(snapshot: snapshot)
            self?.toys.update(snapshot: snapshot)
        }
        settled.start()
        rebuildOverlays()
        AppActions.shared.handler = { [weak self] action in self?.perform(action) }
        toys.onPloughFinished = { [weak self] in self?.refreshRunning() }
        scheduleFirstRunPlough()
        effects.onInteractiveChange = { [weak self] interactive in
            guard let self else { return }
            // Hand focus back to whatever the user was in once the effect is over.
            if interactive {
                let front = NSWorkspace.shared.frontmostApplication
                if front?.processIdentifier != ProcessInfo.processInfo.processIdentifier { self.appBeforeEffect = front }
            } else {
                self.appBeforeEffect?.activate()
                self.appBeforeEffect = nil
            }
            for (index, overlay) in self.overlays.enumerated() {
                overlay.setInteractive(interactive, takeKeys: index == 0)
            }
            self.refreshRunning()
        }
        effects.onDugOut = { [weak self] in
            self?.settled.clearAll()
            self?.toys.clearSnowballs()
        }

        observe(NotificationCenter.default, NSApplication.didChangeScreenParametersNotification) { [weak self] in
            self?.rebuildOverlays()
        }
        let workspace = NSWorkspace.shared.notificationCenter
        observe(workspace, NSWorkspace.screensDidSleepNotification) { [weak self] in
            self?.screensAsleep = true
            self?.applyConfig()
        }
        observe(workspace, NSWorkspace.screensDidWakeNotification) { [weak self] in
            self?.screensAsleep = false
            self?.applyConfig()
        }
        observe(workspace, NSWorkspace.sessionDidResignActiveNotification) { [weak self] in
            self?.sessionInactive = true
            self?.applyConfig()
        }
        observe(workspace, NSWorkspace.sessionDidBecomeActiveNotification) { [weak self] in
            self?.sessionInactive = false
            self?.applyConfig()
        }
        // The lock screen posts these system-wide; they carry no data.
        let distributed = DistributedNotificationCenter.default()
        observe(distributed, Notification.Name("com.apple.screenIsLocked")) { [weak self] in
            self?.screenLocked = true
            self?.applyConfig()
        }
        observe(distributed, Notification.Name("com.apple.screenIsUnlocked")) { [weak self] in
            self?.screenLocked = false
            self?.applyConfig()
        }

        // objectWillChange fires before the new value is stored; hopping to the next run loop pass
        // means the config is read after the change.
        settings.objectWillChange
            .merge(with: conditions.objectWillChange, CallMonitor.shared.objectWillChange, FrontApp.shared.objectWillChange,
                   WeatherService.shared.objectWillChange)
            .receive(on: RunLoop.main)
            .sink { [weak self] in self?.applyConfig() }
            .store(in: &cancellables)
    }

    /// On the very first launch, once a little snow has settled, the plough drives across the bottom
    /// of the screen: the first thing a new user sees the app do by itself.
    private func scheduleFirstRunPlough() {
        let key = "firstRunPloughDone"
        guard !UserDefaults.standard.bool(forKey: key) else { return }
        DispatchQueue.main.asyncAfter(deadline: .now() + 25) { [weak self] in
            guard let self, self.settings.snowEnabled, self.config.enabled else { return }
            UserDefaults.standard.set(true, forKey: key)
            self.toys.startPlough()
            self.refreshRunning()
        }
    }

    private func perform(_ action: AppAction) {
        // Every action needs the overlay on screen.
        if !settings.snowEnabled { settings.snowEnabled = true }
        switch action {
        case .snowball: toys.addSnowball()
        case .snowman: toys.buildSnowman()
        case .clearSnowballs: toys.clearSnowballs()
        case .clearSnow: settled.clearAll()
        case .plough: toys.startPlough()
        case .bury:
            // Pressing Bury again while buried digs straight out.
            if case .bury? = effects.effect { effects.cancel() } else { effects.startBury() }
        case .frost: effects.startFrost()
        }
        refreshRunning()
    }

    /// Which lasting actions are under way, for the panel's buttons.
    private func refreshRunning() {
        var running: Set<AppAction> = []
        if toys.plough != nil { running.insert(.plough) }
        switch effects.effect {
        case .bury?:
            if effects.cancelledAt == nil { running.insert(.bury) }
        case .frost(_, let thawAt)?:
            if thawAt > CACurrentMediaTime() { running.insert(.frost) }
        case nil:
            break
        }
        if AppActions.shared.running != running { AppActions.shared.running = running }
    }

    private func observe(_ center: NotificationCenter, _ name: Notification.Name, _ handler: @escaping () -> Void) {
        let token = center.addObserver(forName: name, object: nil, queue: .main) { _ in handler() }
        observers.append((center, token))
    }

    private func rebuildOverlays() {
        overlays.forEach { $0.tearDown() }
        overlays = NSScreen.screens.compactMap { ScreenOverlay(screen: $0, pipeline: pipeline, settled: settled, toys: toys, effects: effects) }
        settled.updateScreens()
        toys.updateScreens()
        applyConfig()
    }

    private func applyConfig() {
        let current = config
        settled.intensity = current.intensity
        settled.behindWindows = current.behindWindows
        settled.pileOnWindows = current.pileOnWindows
        settled.snowing = current.enabled
        settled.precipitation = current.precipitation
        WeatherService.shared.city = settings.weatherCity
        WeatherService.shared.active = settings.snowEnabled && settings.weather == .live
        toys.showTree = current.showTree
        toys.showGift = current.showGift
        toys.showSanta = current.showSanta && current.enabled
        toys.showCampfire = current.showCampfire
        toys.showLights = current.showLights
        toys.behindWindows = current.behindWindows

        // Window positions are only needed while it snows.
        if current.enabled != trackerRunning {
            trackerRunning = current.enabled
            if current.enabled { tracker.start() } else { tracker.stop() }
        }
        CallMonitor.shared.watching = settings.snowEnabled && settings.fadeDuringCalls
        overlays.forEach { $0.apply(current) }
    }
}
