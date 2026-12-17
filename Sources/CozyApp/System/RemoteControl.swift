import AppKit
import Combine
import CozyKit

/// Carries out what other apps ask for: skydrift:// links (Shortcuts' Open URL, Raycast, Alfred,
/// a script) and the Shortcuts actions in Intents.swift. Everything goes through the same settings
/// and toy actions the panel uses (docs/CHANGE_PLAN.md, 2.8).
final class RemoteControl: ObservableObject {
    static let shared = RemoteControl()

    /// Set by a Focus filter: the snow rests while that Focus is on.
    @Published private(set) var focusFilterPaused = false

    func open(_ urls: [URL]) {
        for url in urls {
            guard let command = RemoteCommand.parse(url) else {
                NSLog("SkyDrift: ignored link \(url.absoluteString)")
                continue
            }
            run(command)
        }
    }

    func run(_ command: RemoteCommand) {
        let licence = LicenceManager.shared
        guard licence.runs else {
            LicenceWindow.shared.show()
            return
        }
        let settings = AppSettings.shared
        switch command {
        case .snow(let on):
            settings.snowEnabled = on ?? !settings.snowEnabled
        case .weather(let name):
            if let weather = AppSettings.Weather(rawValue: name) { settings.weather = weather }
            settings.snowEnabled = true
        case .intensity(let value):
            settings.intensity = value
            settings.snowEnabled = true
        case .toy(let toy):
            play(toy)
        case .focus(let on):
            let scheduler = SnowScheduler.shared
            if (on ?? !scheduler.focusRunning) != scheduler.focusRunning { scheduler.toggleFocus() }
        case .preset(let id):
            if let preset = WeatherPreset.named(id) { settings.apply(preset) }
        case .open(let page):
            MainWindow.shared.show(page.flatMap(MainPage.init(rawValue:)) ?? .home)
        }
    }

    func setFocusFilter(paused: Bool) {
        if focusFilterPaused != paused { focusFilterPaused = paused }
    }

    private func play(_ toy: RemoteCommand.Toy) {
        let actions = AppActions.shared
        switch toy {
        case .santa: actions.perform(.callSanta)
        case .plough: actions.perform(.plough)
        case .bury: if !actions.running.contains(.bury) { actions.perform(.bury) }
        case .digout: if actions.running.contains(.bury) { actions.perform(.bury) }
        case .fox: actions.perform(.sendFox)
        case .snowman: actions.perform(.snowman)
        case .gingerbread: actions.perform(.gingerbread)
        case .fight: actions.perform(.snowballFight)
        case .frost: actions.perform(.frost)
        case .clear: actions.perform(.clearSnow)
        }
    }
}
