import AppKit
import Combine
import CozyKit
import Foundation

/// User settings, persisted in UserDefaults.
final class AppSettings: ObservableObject {
    static let shared = AppSettings()

    private enum Key {
        static let snowEnabled = "snowEnabled"
        static let intensity = "intensity"
        static let behindWindows = "behindWindows"
        static let pileOnWindows = "pileOnWindows"
        static let showInScreenRecordings = "showInScreenRecordings"
        static let showTree = "showTree"
        static let treeSize = "treeSize"
        static let yetiSpeed = "yetiSpeed"
        static let thiefSpeed = "thiefSpeed"
        static let showGift = "showGift"
        static let showSanta = "showSanta"
        static let showCampfire = "showCampfire"
        static let showLights = "showLights"
        static let fadeDuringCalls = "fadeDuringCalls"
        static let weather = "weather"
        static let weatherCity = "weatherCity"
        static let excludedApps = "excludedApps"
        static let disabledDisplays = "disabledDisplays"
        static let showStockings = "showStockings"
        static let showSeasonPictures = "showSeasonPictures"
        static let showAdvent = "showAdvent"
        static let soundEnabled = "soundEnabled"
        static let soundVolume = "soundVolume"
        static let autoPloughMinutes = "autoPloughMinutes"
        static let cursorPlay = "cursorPlay"
        static let holidayExtras = "holidayExtras"
        static let southernHemisphere = "southernHemisphere"
        static let seasonChoice = "seasonChoice"
        static let foxEnabled = "foxEnabled"
        static let foxCompanion = "foxCompanion"
        static let foxLiveliness = "foxLiveliness"
        static let foxSkin = "foxSkin"
        static let throwEnabled = "throwEnabled"
        static let snowblowerEnabled = "snowblowerEnabled"
        static let iciclesEnabled = "iciclesEnabled"
        static let lightShow = "lightShow"
        static let iceRink = "iceRink"
        static let musicEnabled = "musicEnabled"
        static let shortcutsEnabled = "shortcutsEnabled"
        static let hotKeyLetters = "hotKeyLetters"
        static let snowmanScarf = "snowmanScarf"
        static let snowmanHat = "snowmanHat"
        static let snowmanHolding = "snowmanHolding"
        static let showInDock = "showInDock"
        static let snowOnlyWhenAway = "snowOnlyWhenAway"
        static let awayMinutes = "awayMinutes"
        static let keepFrontWindowClear = "keepFrontWindowClear"
        static let fogEnabled = "fogEnabled"
        static let campfireOnDock = "campfireOnDock"
        static let driftUntilChristmas = "driftUntilChristmas"
        static let surpriseSeenDay = "surpriseSeenDay"
        static let thunderEnabled = "thunderEnabled"
    }

    private let defaults: UserDefaults

    @Published var snowEnabled: Bool {
        didSet { defaults.set(snowEnabled, forKey: Key.snowEnabled) }
    }

    /// 0.05...1. Fraction of the preset's flakes that are drawn.
    @Published var intensity: Double {
        didSet { defaults.set(intensity, forKey: Key.intensity) }
    }

    /// Draw snow just above the desktop icons instead of above every window.
    @Published var behindWindows: Bool {
        didSet { defaults.set(behindWindows, forKey: Key.behindWindows) }
    }

    /// Let snow settle on window tops.
    @Published var pileOnWindows: Bool {
        didSet { defaults.set(pileOnWindows, forKey: Key.pileOnWindows) }
    }

    /// On by default: buyers film the app for Reels and TikTok.
    @Published var showInScreenRecordings: Bool {
        didSet { defaults.set(showInScreenRecordings, forKey: Key.showInScreenRecordings) }
    }

    // Toys. Off until the user picks them in the panel.
    @Published var showTree: Bool {
        didSet { defaults.set(showTree, forKey: Key.showTree) }
    }
    @Published var showGift: Bool {
        didSet { defaults.set(showGift, forKey: Key.showGift) }
    }
    /// The tree's size, from the decorations toolbar: 1 is the usual size (0.6 to 2).
    @Published var treeSize: Double {
        didSet { defaults.set(treeSize, forKey: Key.treeSize) }
    }
    static let treeSizes: ClosedRange<Double> = 0.6...2
    /// How fast the yeti and the raccoon move against their usual pace (the toolbar's sliders).
    @Published var yetiSpeed: Double {
        didSet { defaults.set(yetiSpeed, forKey: Key.yetiSpeed) }
    }
    @Published var thiefSpeed: Double {
        didSet { defaults.set(thiefSpeed, forKey: Key.thiefSpeed) }
    }
    static let visitorSpeeds: ClosedRange<Double> = 0.5...3

    /// Santa flies across now and then and drops a present on a window.
    @Published var showSanta: Bool {
        didSet { defaults.set(showSanta, forKey: Key.showSanta) }
    }
    @Published var showCampfire: Bool {
        didSet { defaults.set(showCampfire, forKey: Key.showCampfire) }
    }

    @Published var showLights: Bool {
        didSet { defaults.set(showLights, forKey: Key.showLights) }
    }

    /// Fade the snow away while a camera or microphone is in use.
    @Published var fadeDuringCalls: Bool {
        didSet { defaults.set(fadeDuringCalls, forKey: Key.fadeDuringCalls) }
    }

    /// Bundle identifiers of apps that hide the snow while they are in front.
    /// For Live weather: a place typed by the user, used instead of Location Services when set.
    @Published var weatherCity: String {
        didSet { defaults.set(weatherCity, forKey: Key.weatherCity) }
    }

    @Published var excludedApps: [String] {
        didSet { defaults.set(excludedApps, forKey: Key.excludedApps) }
    }

    /// `NSScreen.stableID`s of displays without snow.
    @Published var disabledDisplays: [String] {
        didSet { defaults.set(disabledDisplays, forKey: Key.disabledDisplays) }
    }

    enum Weather: String, CaseIterable, Identifiable {
        case snow, rain, live, seasons
        var id: String { rawValue }
        var title: String {
            switch self {
            case .snow: return "Snow"
            case .rain: return "Rain"
            case .live: return "Live"
            case .seasons: return "Seasons"
            }
        }
    }

    /// Seasons mode: the season's pictures (one on the front window, one on the ground).
    @Published var showSeasonPictures: Bool {
        didSet { defaults.set(showSeasonPictures, forKey: Key.showSeasonPictures) }
    }

    /// Stockings hanging from a snowy notch (or the middle of the menu bar without one).
    @Published var showStockings: Bool {
        didSet { defaults.set(showStockings, forKey: Key.showStockings) }
    }

    /// A small new picture each day from 1 to 24 December.
    @Published var showAdvent: Bool {
        didSet { defaults.set(showAdvent, forKey: Key.showAdvent) }
    }

    /// Quiet wind, fire crackle and sleigh bells. Off by default.
    @Published var soundEnabled: Bool {
        didSet { defaults.set(soundEnabled, forKey: Key.soundEnabled) }
    }

    @Published var soundVolume: Double {
        didSet { defaults.set(soundVolume, forKey: Key.soundVolume) }
    }

    /// Send the plough along the bottom every so many minutes (0 = never).
    @Published var autoPloughMinutes: Int {
        didSet { defaults.set(autoPloughMinutes, forKey: Key.autoPloughMinutes) }
    }

    /// A quick pointer parts the falling snow; a resting one slowly melts the drift under it.
    @Published var cursorPlay: Bool {
        didSet { defaults.set(cursorPlay, forKey: Key.cursorPlay) }
    }

    /// Countdown, Santa all day on Christmas Day, fireworks at New Year.
    @Published var holidayExtras: Bool {
        didSet { defaults.set(holidayExtras, forKey: Key.holidayExtras) }
    }

    /// For Seasons: spring comes in September.
    @Published var southernHemisphere: Bool {
        didSet { defaults.set(southernHemisphere, forKey: Key.southernHemisphere) }
    }

    /// For Seasons: which season to show. Auto follows the calendar.
    enum SeasonChoice: String, CaseIterable, Identifiable {
        case auto, winter, spring, summer, autumn
        var id: String { rawValue }
        var title: String { rawValue.capitalized }
        var season: Season? { Season(rawValue: rawValue) }
    }

    @Published var seasonChoice: SeasonChoice {
        didSet { defaults.set(seasonChoice.rawValue, forKey: Key.seasonChoice) }
    }

    // Winter toys (Settings > Toys).

    /// A fox comes now and then for a snowman's scarf.
    @Published var foxEnabled: Bool {
        didSet { defaults.set(foxEnabled, forKey: Key.foxEnabled) }
    }

    /// The fox companion lives on the desktop: on the ground, the Dock and window tops (docs/COMPANION.md).
    @Published var foxCompanion: Bool {
        didSet { defaults.set(foxCompanion, forKey: Key.foxCompanion) }
    }

    /// How busy the fox companion is: 0.6 calm, 1 normal, 1.5 playful (the Fox page).
    @Published var foxLiveliness: Double {
        didSet { defaults.set(foxLiveliness, forKey: Key.foxLiveliness) }
    }

    /// The fox companion's coat and how many tails he has (the Fox page).
    @Published var foxSkin: FoxSkin {
        didSet { defaults.set(foxSkin.rawValue, forKey: Key.foxSkin) }
    }

    /// Control + a flick of the pointer throws a snowball.
    @Published var throwEnabled: Bool {
        didSet { defaults.set(throwEnabled, forKey: Key.throwEnabled) }
    }

    /// Shift + moving the pointer over snow runs the snowblower.
    @Published var snowblowerEnabled: Bool {
        didSet { defaults.set(snowblowerEnabled, forKey: Key.snowblowerEnabled) }
    }

    /// Icicles grow while the Mac is left alone.
    @Published var iciclesEnabled: Bool {
        didSet { defaults.set(iciclesEnabled, forKey: Key.iciclesEnabled) }
    }

    /// The lights run their show instead of twinkling.
    @Published var lightShow: Bool {
        didSet { defaults.set(lightShow, forKey: Key.lightShow) }
    }

    /// Spotify and Music freeze over, with skaters.
    @Published var iceRink: Bool {
        didSet { defaults.set(iceRink, forKey: Key.iceRink) }
    }
    /// Christmas carols on a music box (public-domain tunes, sound made in code).
    @Published var musicEnabled: Bool {
        didSet { defaults.set(musicEnabled, forKey: Key.musicEnabled) }
    }
    /// The Control-Option-Command shortcuts (Santa, fox, plough, lights…) work from any app.
    @Published var shortcutsEnabled: Bool {
        didSet { defaults.set(shortcutsEnabled, forKey: Key.shortcutsEnabled) }
    }
    /// The keys the user gave the shortcuts, by name ("santa": "K"); "" turns one off. Shortcuts not
    /// listed keep their own key (HotKeys.swift).
    @Published var hotKeyLetters: [String: String] {
        didSet { defaults.set(hotKeyLetters, forKey: Key.hotKeyLetters) }
    }

    @Published var snowmanScarf: SnowmanScarf {
        didSet { defaults.set(snowmanScarf.rawValue, forKey: Key.snowmanScarf) }
    }

    @Published var snowmanHat: Bool {
        didSet { defaults.set(snowmanHat, forKey: Key.snowmanHat) }
    }

    /// A Dock icon and an app menu (docs/CHANGE_PLAN.md, 2.3). Off, SkyDrift lives only in the menu bar.
    @Published var showInDock: Bool {
        didSet {
            defaults.set(showInDock, forKey: Key.showInDock)
            NSApp?.setActivationPolicy(showInDock ? .regular : .accessory)
        }
    }

    /// "Snow only when I step away": snow starts after `awayMinutes` with no input, clears on return.
    @Published var snowOnlyWhenAway: Bool {
        didSet { defaults.set(snowOnlyWhenAway, forKey: Key.snowOnlyWhenAway) }
    }
    @Published var awayMinutes: Int {
        didSet { defaults.set(awayMinutes, forKey: Key.awayMinutes) }
    }
    /// No snow settles on the frontmost window.
    @Published var keepFrontWindowClear: Bool {
        didSet { defaults.set(keepFrontWindowClear, forKey: Key.keepFrontWindowClear) }
    }

    /// The drift along the bottom grows a little deeper each day from 1 to 25 December, with a
    /// marker counting the days (docs/CHANGE_PLAN.md, 2.10). No effect the rest of the year.
    @Published var driftUntilChristmas: Bool {
        didSet { defaults.set(driftUntilChristmas, forKey: Key.driftUntilChristmas) }
    }
    /// The day the panel was last opened ("2026-12-17"), for the menu bar icon's surprise dot.
    @Published var surpriseSeenDay: String? {
        didSet { defaults.set(surpriseSeenDay, forKey: Key.surpriseSeenDay) }
    }

    /// The campfire sits on the Dock (when the Dock is at the bottom) rather than on the ground.
    @Published var campfireOnDock: Bool {
        didSet { defaults.set(campfireOnDock, forKey: Key.campfireOnDock) }
    }

    /// Fog banks and thunderstorms, whatever the weather setting (Live adds them from the forecast).
    @Published var fogEnabled: Bool {
        didSet { defaults.set(fogEnabled, forKey: Key.fogEnabled) }
    }
    @Published var thunderEnabled: Bool {
        didSet { defaults.set(thunderEnabled, forKey: Key.thunderEnabled) }
    }

    /// Weather, snowfall, fog, thunder, sound and a desktop scene in one go.
    func apply(_ preset: WeatherPreset) {
        if let weather = Weather(rawValue: preset.weather) { self.weather = weather }
        if let season = preset.season, let choice = SeasonChoice(rawValue: season.rawValue) { seasonChoice = choice }
        intensity = preset.intensity
        fogEnabled = preset.fog
        thunderEnabled = preset.thunder
        soundEnabled = preset.sound
        snowEnabled = true
        if let scene = preset.scene, Wallpapers.shared.available { Wallpapers.shared.apply(scene) }
    }

    @Published var snowmanHolding: SnowmanHolding {
        didSet { defaults.set(snowmanHolding.rawValue, forKey: Key.snowmanHolding) }
    }

    /// The season Seasons mode shows now.
    func currentSeason(at date: Date = Date()) -> Season {
        if let chosen = seasonChoice.season { return chosen }
        return Season.of(month: Calendar.current.component(.month, from: date), southernHemisphere: southernHemisphere)
    }

    /// A guess from the time zone, used until the user says otherwise.
    /// Builds made before the rename saved settings under the placeholder bundle id. Bring them across
    /// once, so the owner's setup survives the rename.
    private static func moveFromPlaceholderID(_ defaults: UserDefaults) {
        let placeholder = "com.example.cozyapp"
        guard defaults === UserDefaults.standard, let id = Bundle.main.bundleIdentifier, id != placeholder,
              (defaults.persistentDomain(forName: id) ?? [:]).isEmpty,
              let old = defaults.persistentDomain(forName: placeholder), !old.isEmpty else { return }
        defaults.setPersistentDomain(old, forName: id)
    }

    static var guessSouthernHemisphere: Bool {
        Season.guessSouthernHemisphere(timeZoneID: TimeZone.current.identifier)
    }

    /// What falls: always snow, always rain, or the forecast where you are.
    @Published var weather: Weather {
        didSet { defaults.set(weather.rawValue, forKey: Key.weather) }
    }

    init(defaults: UserDefaults = .standard) {
        self.defaults = defaults
        AppSettings.moveFromPlaceholderID(defaults)
        defaults.register(defaults: [
            Key.snowEnabled: true,
            Key.intensity: 0.6,
            Key.behindWindows: false,
            Key.pileOnWindows: true,
            Key.showInScreenRecordings: true,
            Key.showTree: false,
            Key.treeSize: 1.0,
            Key.yetiSpeed: 1.0,
            // The owner found him slow at 1 (19 Dec 2026).
            Key.thiefSpeed: 1.8,
            Key.showGift: false,
            Key.showSanta: false,
            Key.showCampfire: false,
            Key.showLights: false,
            Key.fadeDuringCalls: true,
            Key.weather: Weather.snow.rawValue,
            Key.showStockings: false,
            Key.showSeasonPictures: true,
            Key.showAdvent: true,
            Key.soundEnabled: false,
            Key.soundVolume: 0.5,
            Key.autoPloughMinutes: 15,
            Key.cursorPlay: true,
            Key.holidayExtras: true,
            Key.southernHemisphere: AppSettings.guessSouthernHemisphere,
            Key.foxEnabled: true,
            Key.foxCompanion: true,
            Key.foxLiveliness: 1.0,
            Key.throwEnabled: true,
            Key.snowblowerEnabled: true,
            Key.iciclesEnabled: true,
            Key.lightShow: false,
            Key.iceRink: false,
            Key.musicEnabled: false,
            Key.shortcutsEnabled: true,
            Key.snowmanHat: true,
            Key.showInDock: true,
            Key.snowOnlyWhenAway: false,
            Key.awayMinutes: 5,
            Key.keepFrontWindowClear: false,
            Key.fogEnabled: false,
            Key.campfireOnDock: true,
            Key.driftUntilChristmas: true,
            Key.thunderEnabled: false,
        ])
        snowEnabled = defaults.bool(forKey: Key.snowEnabled)
        intensity = defaults.double(forKey: Key.intensity)
        behindWindows = defaults.bool(forKey: Key.behindWindows)
        pileOnWindows = defaults.bool(forKey: Key.pileOnWindows)
        showInScreenRecordings = defaults.bool(forKey: Key.showInScreenRecordings)
        showTree = defaults.bool(forKey: Key.showTree)
        yetiSpeed = min(max(defaults.double(forKey: Key.yetiSpeed), AppSettings.visitorSpeeds.lowerBound), AppSettings.visitorSpeeds.upperBound)
        thiefSpeed = min(max(defaults.double(forKey: Key.thiefSpeed), AppSettings.visitorSpeeds.lowerBound), AppSettings.visitorSpeeds.upperBound)
        treeSize = min(max(defaults.double(forKey: Key.treeSize), AppSettings.treeSizes.lowerBound), AppSettings.treeSizes.upperBound)
        showGift = defaults.bool(forKey: Key.showGift)
        showSanta = defaults.bool(forKey: Key.showSanta)
        showCampfire = defaults.bool(forKey: Key.showCampfire)
        showLights = defaults.bool(forKey: Key.showLights)
        fadeDuringCalls = defaults.bool(forKey: Key.fadeDuringCalls)
        weather = Weather(rawValue: defaults.string(forKey: Key.weather) ?? "") ?? .snow
        weatherCity = defaults.string(forKey: Key.weatherCity) ?? ""
        excludedApps = defaults.stringArray(forKey: Key.excludedApps) ?? []
        disabledDisplays = defaults.stringArray(forKey: Key.disabledDisplays) ?? []
        showStockings = defaults.bool(forKey: Key.showStockings)
        showSeasonPictures = defaults.bool(forKey: Key.showSeasonPictures)
        showAdvent = defaults.bool(forKey: Key.showAdvent)
        soundEnabled = defaults.bool(forKey: Key.soundEnabled)
        soundVolume = defaults.double(forKey: Key.soundVolume)
        autoPloughMinutes = defaults.integer(forKey: Key.autoPloughMinutes)
        cursorPlay = defaults.bool(forKey: Key.cursorPlay)
        holidayExtras = defaults.bool(forKey: Key.holidayExtras)
        southernHemisphere = defaults.bool(forKey: Key.southernHemisphere)
        seasonChoice = SeasonChoice(rawValue: defaults.string(forKey: Key.seasonChoice) ?? "") ?? .auto
        foxEnabled = defaults.bool(forKey: Key.foxEnabled)
        foxCompanion = defaults.bool(forKey: Key.foxCompanion)
        foxLiveliness = defaults.double(forKey: Key.foxLiveliness)
        foxSkin = FoxSkin(rawValue: defaults.string(forKey: Key.foxSkin) ?? "") ?? .ember
        throwEnabled = defaults.bool(forKey: Key.throwEnabled)
        snowblowerEnabled = defaults.bool(forKey: Key.snowblowerEnabled)
        iciclesEnabled = defaults.bool(forKey: Key.iciclesEnabled)
        lightShow = defaults.bool(forKey: Key.lightShow)
        iceRink = defaults.bool(forKey: Key.iceRink)
        musicEnabled = defaults.bool(forKey: Key.musicEnabled)
        shortcutsEnabled = defaults.bool(forKey: Key.shortcutsEnabled)
        hotKeyLetters = defaults.dictionary(forKey: Key.hotKeyLetters) as? [String: String] ?? [:]
        snowmanScarf = SnowmanScarf(rawValue: defaults.string(forKey: Key.snowmanScarf) ?? "") ?? .red
        snowmanHat = defaults.bool(forKey: Key.snowmanHat)
        showInDock = defaults.bool(forKey: Key.showInDock)
        snowOnlyWhenAway = defaults.bool(forKey: Key.snowOnlyWhenAway)
        awayMinutes = defaults.integer(forKey: Key.awayMinutes)
        keepFrontWindowClear = defaults.bool(forKey: Key.keepFrontWindowClear)
        fogEnabled = defaults.bool(forKey: Key.fogEnabled)
        campfireOnDock = defaults.bool(forKey: Key.campfireOnDock)
        driftUntilChristmas = defaults.bool(forKey: Key.driftUntilChristmas)
        surpriseSeenDay = defaults.string(forKey: Key.surpriseSeenDay)
        thunderEnabled = defaults.bool(forKey: Key.thunderEnabled)
        snowmanHolding = SnowmanHolding(rawValue: defaults.string(forKey: Key.snowmanHolding) ?? "") ?? .nothing
    }
}
