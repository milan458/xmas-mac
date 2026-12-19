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
    var treeSize: Double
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
    /// Banks of fog across the bottom of the screen, and lightning now and then (2.9).
    var fog: Bool
    var thunder: Bool
    var reduceMotion: Bool
    var showStockings: Bool
    var showSeasonPictures: Bool
    /// Seasons mode: the season being shown (nil in the other modes).
    var season: Season?
    var cursorPlay: Bool
    /// Today's advent picture, 1 to 24 December.
    var advent: String?
    var christmasDay: Bool
    var fireworks: Bool

    init(settings: AppSettings, conditions: SystemConditions, screensAsleep: Bool,
         calls: CallMonitor = .shared, frontApp: FrontApp = .shared,
         now: Date = Date(), previewChristmas: Bool = false, previewFireworks: Bool = false) {
        if settings.fadeDuringCalls && calls.inCall {
            pausedReason = calls.cameraInUse ? "Camera in use" : "Microphone in use"
        } else if let front = frontApp.bundleID, settings.excludedApps.contains(front) {
            pausedReason = "Hidden for the app in front"
        } else if RemoteControl.shared.focusFilterPaused {
            pausedReason = "Resting for your Focus"
        } else {
            // The focus timer's clear stretch, or waiting for the user to step away.
            pausedReason = SnowScheduler.shared.quietReason
        }
        disabledDisplays = settings.disabledDisplays
        var userIntensity = settings.intensity
        var forecastStorm = 0.0
        var liveFog = false, liveThunder = false
        season = nil
        switch settings.weather {
        case .snow: precipitation = .snow
        case .rain: precipitation = .rain
        case .seasons:
            let current = settings.currentSeason(at: now)
            season = current
            // Snow only in winter; the other seasons bring their own (ExtrasSystem).
            precipitation = current == .winter ? .snow : .none
        case .live:
            if let live = WeatherService.shared.current {
                precipitation = live.precipitation
                // The slider scales the forecast: Light to Blizzard is a quarter to double.
                userIntensity = min(SnowPreset.maxIntensity, live.intensity * (0.25 + settings.intensity * 1.75))
                forecastStorm = WindModel.storm(windSpeed: live.windSpeed)
                liveFog = live.fog
                liveThunder = live.thunder
            } else {
                precipitation = .snow
            }
        }
        // The focus timer's break: a flurry.
        if SnowScheduler.shared.flurry { userIntensity = max(userIntensity, 1) }
        storm = max(forecastStorm, WindModel.storm(intensity: userIntensity))
        enabled = settings.snowEnabled && !screensAsleep && pausedReason == nil
        behindWindows = settings.behindWindows
        pileOnWindows = settings.pileOnWindows
        showInScreenRecordings = settings.showInScreenRecordings
        showTree = settings.showTree
        treeSize = settings.treeSize
        showGift = settings.showGift
        let calendar = SeasonCalendar()
        christmasDay = previewChristmas || (settings.holidayExtras && calendar.isChristmasDay(now))
        fireworks = previewFireworks || (settings.holidayExtras && calendar.secondsIntoNewYear(now) != nil)
        // On Christmas Day Santa comes whether or not he is switched on.
        showSanta = settings.showSanta || christmasDay
        showStockings = settings.showStockings
        showSeasonPictures = settings.showSeasonPictures
        cursorPlay = settings.cursorPlay
        advent = settings.showAdvent ? calendar.adventDay(now).flatMap { Advent.item(day: $0)?.file } : nil
        showCampfire = settings.showCampfire
        showLights = settings.showLights

        // Low Power Mode: fewer flakes. Low Power Mode or battery: 30 fps.
        intensity = conditions.lowPowerMode ? min(userIntensity, 0.5) : userIntensity
        framesPerSecond = (conditions.lowPowerMode || conditions.onBattery) ? 30 : 60

        // Reduce Motion: slower, steadier fall.
        fog = settings.fogEnabled || liveFog
        // Lightning is a flash of the whole screen: never under Reduce Motion.
        thunder = (settings.thunderEnabled || liveThunder) && !conditions.reduceMotion
        reduceMotion = conditions.reduceMotion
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
    private let extras: ExtrasSystem
    private let play: PlaySystem
    private let companion: CompanionSystem
    private var minuteTimer: Timer?
    private var soundTimer: Timer?
    private var thunderTimer: Timer?
    private var thunderRNG = SystemRandomNumberGenerator()
    private var lastAutoPlough = CACurrentMediaTime()
    private var previewChristmasUntil: Date?
    private var previewFireworksUntil: Date?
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
        self.extras = ExtrasSystem(settled: settled)
        self.play = PlaySystem(settled: settled, toys: toys)
        self.companion = CompanionSystem(settled: settled)
    }

    deinit {
        for (center, token) in observers { center.removeObserver(token) }
    }

    private var config: OverlayConfig {
        let now = Date()
        return OverlayConfig(settings: settings, conditions: conditions,
                             screensAsleep: screensAsleep || screenLocked || sessionInactive, now: now,
                             previewChristmas: (previewChristmasUntil ?? .distantPast) > now,
                             previewFireworks: (previewFireworksUntil ?? .distantPast) > now)
    }

    func start() {
        tracker.onSnapshot = { [weak self] snapshot in
            self?.settled.update(snapshot: snapshot)
            self?.toys.update(snapshot: snapshot)
            self?.extras.update(snapshot: snapshot)
            self?.play.update(snapshot: snapshot)
            self?.companion.update(snapshot: snapshot)
        }
        settled.start()
        rebuildOverlays()
        AppActions.shared.handler = { [weak self] action in self?.perform(action) }
        DecorationsToolbar.shared.onTake = { [weak self] kind, point in
            guard let self else { return }
            if !self.settings.snowEnabled { self.settings.snowEnabled = true }
            self.toys.takeOrnament(kind, at: point)
        }
        DecorationsToolbar.shared.onTakeWear = { [weak self] wear, point in
            guard let self else { return }
            if !self.settings.snowEnabled { self.settings.snowEnabled = true }
            self.toys.takeWear(wear, at: point)
        }
        DecorationsToolbar.shared.onFrame = { [weak self] frame in self?.toys.putAwayRect = frame }
        DecorationsToolbar.shared.onOpenChange = { [weak self] in self?.refreshRunning() }
        toys.onPloughFinished = { [weak self] in self?.refreshRunning() }
        toys.onBlowLeaves = { [weak self] nozzle, direction in self?.extras.blowLeaves(nozzle: nozzle, direction: direction) }
        play.onRunningChange = { [weak self] in
            self?.refreshRunning()
            // One fox at a time: the companion steps out while the scarf fox visits.
            if let self { self.companion.stepAside = self.play.foxVisiting }
        }
        toys.onCatchPointer = { [weak self] _ in self?.catchPointerChanged() }
        companion.onCatchPointer = { [weak self] _ in self?.catchPointerChanged() }
        companion.extras = extras
        companion.toys = toys
        companion.play = play
        // One fox: while the companion is about, he is the one who goes for the snowman's scarf.
        play.companionHit = { [weak self] p in self?.companion.hit(at: p) ?? false }
        toys.onSnowmanBuilt = { [weak self] head, radius in self?.play.celebrateSnowman(head: head, radius: radius) }
        HotKeys.shared.onShortcut = { [weak self] shortcut in self?.handle(shortcut) }
        scheduleFirstRunPlough()
        // Once a minute: the auto plough, and anything that depends on the date (advent, seasons,
        // Christmas Day, New Year).
        minuteTimer = Timer.scheduledTimer(withTimeInterval: 60, repeats: true) { [weak self] _ in
            self?.autoPloughIfDue()
            self?.applyConfig()
        }
        minuteTimer?.tolerance = 5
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
            self?.puffSoon()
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
            self?.puffSoon()
        }

        // objectWillChange fires before the new value is stored; hopping to the next run loop pass
        // means the config is read after the change.
        settings.objectWillChange
            .merge(with: conditions.objectWillChange, CallMonitor.shared.objectWillChange, FrontApp.shared.objectWillChange,
                   WeatherService.shared.objectWillChange, SnowScheduler.shared.objectWillChange,
                   RemoteControl.shared.objectWillChange)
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

    /// A puff of snow from the notch once the overlay is back after wake or unlock.
    private func puffSoon() {
        DispatchQueue.main.asyncAfter(deadline: .now() + 1.2) { [weak self] in
            guard let self, self.config.enabled, self.settings.showStockings else { return }
            self.extras.puffFromNotch()
        }
    }

    /// Settings > General: the plough clears the bottom every so many minutes, if there is snow to clear.
    private func autoPloughIfDue() {
        let minutes = settings.autoPloughMinutes
        let now = CACurrentMediaTime()
        guard minutes > 0, config.enabled, toys.plough == nil, effects.effect == nil,
              now - lastAutoPlough >= Double(minutes) * 60 - 5,
              let screen = NSScreen.screens.first else { return }
        let frame = screen.frame
        let deepest = (1...9).compactMap { settled.groundHeight(atGlobalX: Double(frame.minX + frame.width * CGFloat($0) / 10)) }.max() ?? 0
        guard deepest > 10 else { return }
        lastAutoPlough = now
        toys.startPlough()
        refreshRunning()
    }

    /// A Control-Option-Command shortcut, from any app.
    private func handle(_ shortcut: Shortcut) {
        switch shortcut {
        case .santa: perform(.callSanta)
        case .fox: perform(.sendFox)
        case .drive: perform(.drivePlough)
        case .plough: perform(.plough)
        case .snowman: perform(.snowman)
        case .gingerbread: perform(.gingerbread)
        case .fight: perform(.snowballFight)
        case .lights:
            if !settings.snowEnabled { settings.snowEnabled = true }
            settings.showLights.toggle()
        case .music:
            if !settings.snowEnabled { settings.snowEnabled = true }
            settings.musicEnabled.toggle()
        case .snow: settings.snowEnabled.toggle()
        case .focus: SnowScheduler.shared.toggleFocus()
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
        case .plough:
            toys.startPlough()
            lastAutoPlough = CACurrentMediaTime()
        case .bury:
            // Pressing Bury again while buried digs straight out.
            if case .bury? = effects.effect { effects.cancel() } else { effects.startBury() }
        case .frost: effects.startFrost()
        case .previewNewYear:
            previewFireworksUntil = Date().addingTimeInterval(25)
            DispatchQueue.main.asyncAfter(deadline: .now() + 26) { [weak self] in self?.applyConfig() }
        case .previewChristmas:
            previewChristmasUntil = Date().addingTimeInterval(10 * 60)
            applyConfig()
            toys.sendSantaSoon()
        case .previewNotchPuff:
            extras.puffFromNotch()
        case .drivePlough: play.toggleDrive()
        case .gingerbread: play.sendGingerbreadMan()
        case .snowballFight: play.startFight()
        case .previewIcicles: play.growIciclesNow()
        case .callSanta: play.callSanta()
        case .sendFox:
            if !settings.foxEnabled { settings.foxEnabled = true }
            play.foxEnabled = true
            play.sendFox()
        case .foxBall, .foxRoll, .foxNap, .foxWake, .foxFind:
            if !settings.foxCompanion { settings.foxCompanion = true }
            applyConfig()
            switch action {
            case .foxBall: companion.throwBall()
            case .foxRoll: companion.rollOver()
            case .foxNap: companion.nap()
            case .foxWake: companion.wake()
            default: companion.findAgain()
            }
        case .decorations: DecorationsToolbar.shared.toggle()
        case .yeti, .treeThief, .decorateTree:
            // They all want the tree out.
            if !settings.showTree {
                settings.showTree = true
                applyConfig()
            }
            switch action {
            case .yeti: play.sendYeti()
            case .treeThief: play.sendTreeThief()
            default: toys.decorateTree()
            }
        case .clearOrnaments: toys.clearOrnaments()
        case .undressSnowmen: toys.undressSnowmen()
        case .dressSnowmen: toys.dressSnowmenAsSettings()
        }
        refreshRunning()
    }

    /// Which lasting actions are under way, for the panel's buttons.
    /// Sound follows what is on screen; a quarter-second timer runs only while sound is on.
    private func updateSound() {
        let on = settings.soundEnabled && config.enabled
        if on && soundTimer == nil {
            soundTimer = Timer.scheduledTimer(withTimeInterval: 0.25, repeats: true) { [weak self] _ in self?.feedSound() }
        } else if !on {
            soundTimer?.invalidate()
            soundTimer = nil
        }
        feedSound()
    }

    private let soundWind = WindModel()

    private func feedSound() {
        let current = config
        let on = settings.soundEnabled && current.enabled
        SoundSystem.shared.volume = Float(settings.soundVolume)
        let snowing = current.precipitation == .snow
        let falling = current.precipitation != .none
        let burst = soundWind.burst(at: CACurrentMediaTime(), storm: current.storm)
        SoundSystem.shared.update(enabled: on,
                                  wind: falling ? Float(0.03 + 0.05 * current.intensity + 0.12 * current.storm) * (snowing ? 1 : 0.5) : 0,
                                  gust: Float(current.storm * burst),
                                  rain: current.precipitation == .rain ? Float(min(1, 0.4 + 0.6 * current.intensity)) : 0,
                                  fire: current.showCampfire ? 0.7 : 0,
                                  bells: toys.sleigh != nil ? 0.8 : 0)
    }

    private func refreshRunning() {
        var running: Set<AppAction> = []
        if toys.plough != nil { running.insert(.plough) }
        if play.drive != nil { running.insert(.drivePlough) }
        if play.hasGingerbreadMan { running.insert(.gingerbread) }
        if play.isFighting { running.insert(.snowballFight) }
        if play.santaOnRope { running.insert(.callSanta) }
        if play.foxVisiting { running.insert(.sendFox) }
        if play.yetiVisiting { running.insert(.yeti) }
        if play.thiefVisiting { running.insert(.treeThief) }
        if DecorationsToolbar.shared.isOpen { running.insert(.decorations) }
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

    /// Takes everything off the screen and stops all work: the licence was removed while running.
    func shutDown() {
        minuteTimer?.invalidate()
        minuteTimer = nil
        thunderTimer?.invalidate()
        thunderTimer = nil
        soundTimer?.invalidate()
        soundTimer = nil
        for (center, token) in observers { center.removeObserver(token) }
        observers = []
        cancellables = []
        overlays.forEach { $0.tearDown() }
        overlays = []
        if trackerRunning { tracker.stop() }
        trackerRunning = false
        settled.stop()
        AppActions.shared.handler = nil
        DecorationsToolbar.shared.onTake = nil
        DecorationsToolbar.shared.onTakeWear = nil
        DecorationsToolbar.shared.onFrame = nil
        HotKeys.shared.onShortcut = nil
        HotKeys.shared.setEnabled(false)
        MusicPlayer.shared.setPlaying(false)
        WeatherService.shared.active = false
        SoundSystem.shared.update(enabled: false, wind: 0, gust: 0, rain: 0, fire: 0, bells: 0)
    }

    private func rebuildOverlays() {
        overlays.forEach { $0.tearDown() }
        overlays = NSScreen.screens.compactMap {
            ScreenOverlay(screen: $0, pipeline: pipeline, settled: settled, toys: toys, effects: effects, extras: extras,
                          play: play, companion: companion)
        }
        settled.updateScreens()
        toys.updateScreens()
        extras.updateScreens()
        play.updateScreens()
        companion.updateScreens()
        applyConfig()
    }

    private func applyConfig() {
        // Starts or stops the once-a-second check as step-away snow is switched on or off.
        SnowScheduler.shared.update()
        let current = config
        settled.intensity = current.intensity
        settled.behindWindows = current.behindWindows
        settled.pileOnWindows = current.pileOnWindows
        settled.keepFrontWindowClear = settings.keepFrontWindowClear
        settled.snowing = current.enabled
        settled.precipitation = current.precipitation
        WeatherService.shared.city = settings.weatherCity
        WeatherService.shared.active = settings.snowEnabled && settings.weather == .live
        toys.showTree = current.showTree
        toys.treeScale = current.treeSize
        play.yetiSpeed = settings.yetiSpeed
        play.thiefSpeed = settings.thiefSpeed
        toys.showGift = current.showGift
        // Santa drops by only while it snows (owner, 17 Dec 2026); Call Santa still brings him any time.
        let snowing = current.enabled && current.precipitation == .snow
        toys.showSanta = current.showSanta && snowing
        toys.frequentSanta = current.christmasDay
        extras.showStockings = current.showStockings
        extras.showSeasonPictures = current.showSeasonPictures
        if current.season != extras.season, let season = current.season, season != .winter {
            // Out of winter: the snow lying about melts away so the leaves or petals land on clear ground.
            settled.meltAll(1000)
        }
        extras.season = current.season
        toys.autumn = current.season == .autumn
        extras.intensity = current.intensity
        extras.cursorPlay = current.cursorPlay
        extras.snowing = current.enabled && current.precipitation == .snow
        extras.raining = current.enabled && current.precipitation == .rain
        extras.fireworksOn = current.fireworks && current.enabled
        extras.advent = current.advent.flatMap { file in Advent.items.first { $0.file == file } }
        updateSound()
        // Music stops with the snow: in calls, full-screen video, asleep or locked.
        MusicPlayer.shared.volume = Float(settings.soundVolume)
        MusicPlayer.shared.setPlaying(settings.musicEnabled && current.enabled)
        HotKeys.shared.setEnabled(settings.shortcutsEnabled)
        toys.showCampfire = current.showCampfire
        toys.campfireOnDock = settings.campfireOnDock
        toys.showLights = current.showLights
        toys.behindWindows = current.behindWindows
        toys.lightShow = settings.lightShow
        play.foxEnabled = settings.foxEnabled
        play.santaVisits = current.showSanta && snowing
        play.throwEnabled = settings.throwEnabled
        play.snowblowerEnabled = settings.snowblowerEnabled
        play.iciclesEnabled = settings.iciclesEnabled && current.precipitation == .snow
        play.iceRinkEnabled = settings.iceRink
        play.behindWindows = current.behindWindows
        play.scarf = settings.snowmanScarf
        play.hat = settings.snowmanHat
        play.holding = settings.snowmanHolding
        toys.snowmanDefaults = SnowmanWardrobe.defaults(hat: settings.snowmanHat, scarf: settings.snowmanScarf,
                                                        holding: settings.snowmanHolding)
        companion.behindWindows = current.behindWindows
        companion.enabled = settings.foxCompanion && current.enabled
        companion.liveliness = settings.foxLiveliness
        companion.skin = settings.foxSkin
        companion.scarfFile = settings.snowmanScarf.file
        play.companionHeist = companion.enabled ? { [weak self] id in self?.companion.stealScarf(from: id) ?? false } : nil
        companion.snowing = extras.snowing
        companion.raining = extras.raining
        // Outside Seasons mode, snow means winter to him.
        companion.season = current.season ?? (current.precipitation == .snow ? .winter : nil)

        // Window positions are only needed while it snows.
        if current.enabled != trackerRunning {
            trackerRunning = current.enabled
            if current.enabled { tracker.start() } else { tracker.stop() }
        }
        CallMonitor.shared.watching = settings.snowEnabled && settings.fadeDuringCalls
        overlays.forEach { $0.apply(current) }
        overlays.forEach { $0.setCatchesPointer(toys.catchesPointer || companion.catchesPointer) }
        updateThunder(current)
        updateChristmasDrift(current)
    }

    /// The overlays take the pointer while it is over a snowball or the fox (or one is held).
    private func catchPointerChanged() {
        let catches = toys.catchesPointer || companion.catchesPointer
        overlays.forEach { $0.setCatchesPointer(catches) }
    }

    /// "Drift until Christmas": the drift's ceiling for today, and the marker counting the days.
    private func updateChristmasDrift(_ current: OverlayConfig) {
        let now = Date()
        let ceiling = settings.driftUntilChristmas ? ChristmasDrift.ceiling(on: now) : nil
        settled.groundCeiling = Float(ceiling ?? 1)
        let text = ceiling == nil ? nil : ChristmasDrift.markerText(on: now)
        let height = CGFloat(SettledSnow.groundFullDepth) * CGFloat(ceiling ?? 1)
        for (index, overlay) in overlays.enumerated() {
            overlay.setDriftMarker(index == 0 ? text : nil, height: height)
        }
    }

    /// Lightning every half minute or so while there is thunder, and its sound a moment later.
    private func updateThunder(_ current: OverlayConfig) {
        let on = current.thunder && current.enabled
        if !on {
            thunderTimer?.invalidate()
            thunderTimer = nil
            return
        }
        guard thunderTimer == nil else { return }
        let now = CACurrentMediaTime()
        let delay = Thunder.nextStrike(after: now, using: &thunderRNG) - now
        thunderTimer = Timer.scheduledTimer(withTimeInterval: delay, repeats: false) { [weak self] _ in
            guard let self else { return }
            self.thunderTimer = nil
            let latest = self.config
            guard latest.thunder, latest.enabled else { return }
            self.overlays.forEach { $0.flash() }
            self.companion.thunder += 1
            if self.settings.soundEnabled {
                let soundDelay = Double.random(in: Thunder.soundDelay, using: &self.thunderRNG)
                DispatchQueue.main.asyncAfter(deadline: .now() + soundDelay) { SoundSystem.shared.thunder() }
            }
            self.updateThunder(latest)
        }
    }
}
