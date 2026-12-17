import Foundation

/// A ready-made mood: weather, snowfall, fog, thunder, sound and a desktop scene in one click
/// (docs/CHANGE_PLAN.md, 2.9).
public struct WeatherPreset: Identifiable, Equatable, Sendable {
    public let id: String
    public let title: String
    /// "snow", "rain" or "seasons" (AppSettings.Weather).
    public let weather: String
    /// For "seasons": the season to show.
    public let season: Season?
    public let intensity: Double
    public let fog: Bool
    public let thunder: Bool
    public let sound: Bool
    /// A desktop scene (Wallpapers.scenes), or nil to leave the desktop alone.
    public let scene: String?

    public static let all: [WeatherPreset] = [
        WeatherPreset(id: "quiet-night", title: "Quiet night", weather: "snow", season: nil, intensity: 0.2,
                      fog: false, thunder: false, sound: true, scene: "winter_lake"),
        WeatherPreset(id: "blizzard", title: "Blizzard", weather: "snow", season: nil, intensity: 1.3,
                      fog: true, thunder: false, sound: true, scene: "winter_valley"),
        WeatherPreset(id: "spring-rain", title: "Spring rain", weather: "rain", season: nil, intensity: 0.45,
                      fog: true, thunder: false, sound: true, scene: "spring_lake"),
        WeatherPreset(id: "summer-storm", title: "Summer storm", weather: "rain", season: nil, intensity: 0.9,
                      fog: false, thunder: true, sound: true, scene: "summer_meadow"),
        WeatherPreset(id: "golden-autumn", title: "Golden autumn", weather: "seasons", season: .autumn, intensity: 0.5,
                      fog: false, thunder: false, sound: false, scene: "autumn_lane"),
    ]

    public static func named(_ id: String) -> WeatherPreset? { all.first { $0.id == id } }
}

/// When lightning strikes and when its thunder is heard.
public enum Thunder {
    /// Seconds from one strike to the next: now and then, never a strobe.
    public static let interval: ClosedRange<Double> = 14...40
    /// Seconds from the flash to the sound: the storm is a few kilometres away.
    public static let soundDelay: ClosedRange<Double> = 0.8...3.5
    /// The flash's brightness over its 0.6 seconds: a bright stroke, a dip, a weaker return stroke.
    public static let flashKeyTimes: [Double] = [0, 0.08, 0.2, 0.32, 1]
    public static let flashOpacity: [Double] = [0, 0.32, 0.06, 0.2, 0]
    public static let flashDuration: Double = 0.6

    public static func nextStrike<G: RandomNumberGenerator>(after time: Double, using rng: inout G) -> Double {
        time + Double.random(in: interval, using: &rng)
    }
}

/// The slow, translucent banks of fog drifting across the bottom of the screen.
public struct FogBank: Equatable, Sendable {
    /// Centre height as a fraction of the screen height, from the bottom.
    public var height: Double
    /// Bank height as a fraction of the screen height.
    public var thickness: Double
    /// Peak opacity at full fog.
    public var opacity: Double
    /// Seconds for one drift across and back.
    public var period: Double
    /// How far it drifts, as a fraction of the screen width.
    public var drift: Double

    public static let banks: [FogBank] = [
        FogBank(height: 0.08, thickness: 0.35, opacity: 0.22, period: 140, drift: 0.25),
        FogBank(height: 0.22, thickness: 0.4, opacity: 0.14, period: 200, drift: 0.3),
        FogBank(height: 0.4, thickness: 0.45, opacity: 0.08, period: 260, drift: 0.35),
    ]
}
