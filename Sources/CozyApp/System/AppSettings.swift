import Combine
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
        static let showGift = "showGift"
        static let showSanta = "showSanta"
        static let showCampfire = "showCampfire"
        static let showLights = "showLights"
        static let fadeDuringCalls = "fadeDuringCalls"
        static let weather = "weather"
        static let weatherCity = "weatherCity"
        static let excludedApps = "excludedApps"
        static let disabledDisplays = "disabledDisplays"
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
        case snow, rain, live
        var id: String { rawValue }
        var title: String {
            switch self {
            case .snow: return "Snow"
            case .rain: return "Rain"
            case .live: return "Live"
            }
        }
    }

    /// What falls: always snow, always rain, or the forecast where you are.
    @Published var weather: Weather {
        didSet { defaults.set(weather.rawValue, forKey: Key.weather) }
    }

    init(defaults: UserDefaults = .standard) {
        self.defaults = defaults
        defaults.register(defaults: [
            Key.snowEnabled: true,
            Key.intensity: 0.6,
            Key.behindWindows: false,
            Key.pileOnWindows: true,
            Key.showInScreenRecordings: true,
            Key.showTree: false,
            Key.showGift: false,
            Key.showSanta: false,
            Key.showCampfire: false,
            Key.showLights: false,
            Key.fadeDuringCalls: true,
            Key.weather: Weather.snow.rawValue,
        ])
        snowEnabled = defaults.bool(forKey: Key.snowEnabled)
        intensity = defaults.double(forKey: Key.intensity)
        behindWindows = defaults.bool(forKey: Key.behindWindows)
        pileOnWindows = defaults.bool(forKey: Key.pileOnWindows)
        showInScreenRecordings = defaults.bool(forKey: Key.showInScreenRecordings)
        showTree = defaults.bool(forKey: Key.showTree)
        showGift = defaults.bool(forKey: Key.showGift)
        showSanta = defaults.bool(forKey: Key.showSanta)
        showCampfire = defaults.bool(forKey: Key.showCampfire)
        showLights = defaults.bool(forKey: Key.showLights)
        fadeDuringCalls = defaults.bool(forKey: Key.fadeDuringCalls)
        weather = Weather(rawValue: defaults.string(forKey: Key.weather) ?? "") ?? .snow
        weatherCity = defaults.string(forKey: Key.weatherCity) ?? ""
        excludedApps = defaults.stringArray(forKey: Key.excludedApps) ?? []
        disabledDisplays = defaults.stringArray(forKey: Key.disabledDisplays) ?? []
    }
}
