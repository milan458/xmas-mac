import AppIntents
import CozyKit

// Shortcuts and Siri actions, and a Focus filter (docs/CHANGE_PLAN.md, 2.8). Each runs inside
// SkyDrift without bringing it forward, and goes through RemoteControl like a skydrift:// link.

@MainActor
private func run(_ command: RemoteCommand) {
    RemoteControl.shared.run(command)
}

struct SnowOnOffIntent: AppIntent {
    static var title: LocalizedStringResource = "Turn Snow On or Off"
    static var description = IntentDescription("Starts or stops SkyDrift's snow.")
    static var openAppWhenRun = false

    @Parameter(title: "Snow", default: true)
    var on: Bool

    static var parameterSummary: some ParameterSummary {
        Summary("Turn snow \(\.$on)")
    }

    @MainActor
    func perform() async throws -> some IntentResult {
        run(.snow(on))
        return .result()
    }
}

enum WeatherChoice: String, AppEnum {
    case snow, rain, live, seasons

    static var typeDisplayRepresentation: TypeDisplayRepresentation = "Weather"
    static var caseDisplayRepresentations: [WeatherChoice: DisplayRepresentation] = [
        .snow: "Snow",
        .rain: "Rain",
        .live: "Live forecast",
        .seasons: "Seasons",
    ]
}

struct SetWeatherIntent: AppIntent {
    static var title: LocalizedStringResource = "Set SkyDrift's Weather"
    static var description = IntentDescription("Snow, rain, the forecast where you are, or the season's weather.")
    static var openAppWhenRun = false

    @Parameter(title: "Weather", default: .snow)
    var weather: WeatherChoice

    static var parameterSummary: some ParameterSummary {
        Summary("Set weather to \(\.$weather)")
    }

    @MainActor
    func perform() async throws -> some IntentResult {
        run(.weather(weather.rawValue))
        return .result()
    }
}

enum IntensityChoice: String, AppEnum {
    case light, steady, heavy, blizzard, whiteout

    static var typeDisplayRepresentation: TypeDisplayRepresentation = "Snowfall"
    static var caseDisplayRepresentations: [IntensityChoice: DisplayRepresentation] = [
        .light: "Light",
        .steady: "Steady",
        .heavy: "Heavy",
        .blizzard: "Blizzard",
        .whiteout: "Whiteout",
    ]
}

struct SetIntensityIntent: AppIntent {
    static var title: LocalizedStringResource = "Set Snowfall"
    static var description = IntentDescription("How hard it snows: Light, Steady, Heavy, Blizzard or Whiteout.")
    static var openAppWhenRun = false

    @Parameter(title: "Snowfall", default: .steady)
    var intensity: IntensityChoice

    static var parameterSummary: some ParameterSummary {
        Summary("Set snowfall to \(\.$intensity)")
    }

    @MainActor
    func perform() async throws -> some IntentResult {
        let value = RemoteCommand.intensities.first { $0.name == intensity.rawValue }?.value ?? 0.4
        run(.intensity(value))
        return .result()
    }
}

enum ToyChoice: String, AppEnum {
    case santa, plough, bury, digout, fox, snowman, gingerbread, fight, frost, clear

    static var typeDisplayRepresentation: TypeDisplayRepresentation = "Toy"
    static var caseDisplayRepresentations: [ToyChoice: DisplayRepresentation] = [
        .santa: "Call Santa",
        .plough: "Run the plough",
        .bury: "Bury the screen",
        .digout: "Dig out",
        .fox: "Send the fox",
        .snowman: "Build a snowman",
        .gingerbread: "Send the gingerbread man",
        .fight: "Snowball fight",
        .frost: "Frost the screen",
        .clear: "Clear the settled snow",
    ]

    var toy: RemoteCommand.Toy {
        self == .digout ? .digout : RemoteCommand.Toy(rawValue: rawValue) ?? .santa
    }
}

struct PlayToyIntent: AppIntent {
    static var title: LocalizedStringResource = "Play with SkyDrift"
    static var description = IntentDescription("Call Santa, run the plough, bury the screen and more.")
    static var openAppWhenRun = false

    @Parameter(title: "Toy", default: .santa)
    var toy: ToyChoice

    static var parameterSummary: some ParameterSummary {
        Summary("\(\.$toy)")
    }

    @MainActor
    func perform() async throws -> some IntentResult {
        run(.toy(toy.toy))
        return .result()
    }
}

struct FocusTimerIntent: AppIntent {
    static var title: LocalizedStringResource = "Start or Stop the Focus Timer"
    static var description = IntentDescription("25 minutes with the screen clear, then a 5-minute flurry for your break.")
    static var openAppWhenRun = false

    @Parameter(title: "Focus timer", default: true)
    var on: Bool

    static var parameterSummary: some ParameterSummary {
        Summary("Focus timer \(\.$on)")
    }

    @MainActor
    func perform() async throws -> some IntentResult {
        run(.focus(on))
        return .result()
    }
}

/// System Settings > Focus > a Focus > Focus Filters > SkyDrift: let the snow rest while that Focus
/// is on. When the Focus ends, the system runs the filter again with its default (snow as usual).
struct SkyDriftFocusFilter: SetFocusFilterIntent {
    static var title: LocalizedStringResource = "SkyDrift"
    static var description: IntentDescription? = IntentDescription("Let the snow rest while this Focus is on.")

    @Parameter(title: "Rest the snow", default: false)
    var rest: Bool

    var displayRepresentation: DisplayRepresentation {
        DisplayRepresentation(title: rest ? "Snow rests" : "Snow as usual")
    }

    @MainActor
    func perform() async throws -> some IntentResult {
        RemoteControl.shared.setFocusFilter(paused: rest)
        return .result()
    }
}

enum PresetChoice: String, AppEnum {
    case quietNight = "quiet-night", blizzard, springRain = "spring-rain", summerStorm = "summer-storm",
         goldenAutumn = "golden-autumn"

    static var typeDisplayRepresentation: TypeDisplayRepresentation = "Weather preset"
    static var caseDisplayRepresentations: [PresetChoice: DisplayRepresentation] = [
        .quietNight: "Quiet night",
        .blizzard: "Blizzard",
        .springRain: "Spring rain",
        .summerStorm: "Summer storm",
        .goldenAutumn: "Golden autumn",
    ]
}

struct ApplyPresetIntent: AppIntent {
    static var title: LocalizedStringResource = "Set a SkyDrift Weather Preset"
    static var description = IntentDescription("Weather, snowfall, fog, thunder, sound and a desktop scene in one go.")
    static var openAppWhenRun = false

    @Parameter(title: "Preset", default: .quietNight)
    var preset: PresetChoice

    static var parameterSummary: some ParameterSummary {
        Summary("Set the weather preset to \(\.$preset)")
    }

    @MainActor
    func perform() async throws -> some IntentResult {
        run(.preset(preset.rawValue))
        return .result()
    }
}

struct SkyDriftShortcuts: AppShortcutsProvider {
    static var appShortcuts: [AppShortcut] {
        AppShortcut(intent: SnowOnOffIntent(), phrases: ["Turn snow on in \(.applicationName)",
                                                          "Let it snow with \(.applicationName)"],
                    shortTitle: "Snow On or Off", systemImageName: "snowflake")
        AppShortcut(intent: PlayToyIntent(), phrases: ["Call Santa in \(.applicationName)",
                                                        "Play with \(.applicationName)"],
                    shortTitle: "Play", systemImageName: "gift")
        AppShortcut(intent: FocusTimerIntent(), phrases: ["Start the focus timer in \(.applicationName)"],
                    shortTitle: "Focus Timer", systemImageName: "timer")
    }
}
