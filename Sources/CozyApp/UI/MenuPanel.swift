import CozyKit
import AppKit
import SwiftUI

/// The menu bar panel. System font, system switches and slider, system material (from MenuBarExtra).
struct MenuPanel: View {
    @ObservedObject var settings: AppSettings
    @ObservedObject var conditions: SystemConditions
    @ObservedObject var calls = CallMonitor.shared
    @ObservedObject var weather = WeatherService.shared
    @ObservedObject var actions = AppActions.shared
    @State private var cityDraft = ""

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            HStack {
                Label("Snow", systemImage: "snowflake")
                    .font(.headline)
                Spacer()
                Toggle("Snow", isOn: $settings.snowEnabled)
                    .toggleStyle(.switch)
                    .labelsHidden()
            }
            if let countdown = holidayLine {
                Text(countdown)
                    .font(.caption)
                    .foregroundStyle(.secondary)
                    .padding(.top, -8)
            }

            Picker("Weather", selection: $settings.weather) {
                ForEach(AppSettings.Weather.allCases) { weather in
                    Text(weather.title).tag(weather)
                }
            }
            .pickerStyle(.segmented)
            .labelsHidden()
            .disabled(!settings.snowEnabled)
            if settings.weather == .live {
                VStack(alignment: .leading, spacing: 6) {
                    Text(liveStatus)
                        .font(.caption)
                        .foregroundStyle(.secondary)
                        .fixedSize(horizontal: false, vertical: true)
                    HStack(spacing: 6) {
                        TextField("City", text: $cityDraft, prompt: Text("City, or leave empty for your location"))
                            .textFieldStyle(.roundedBorder)
                            .controlSize(.small)
                            .onSubmit { settings.weatherCity = cityDraft }
                        Button("Retry") {
                            if settings.weatherCity != cityDraft {
                                settings.weatherCity = cityDraft
                            } else {
                                weather.retry()
                            }
                        }
                        .controlSize(.small)
                    }
                }
                .onAppear { cityDraft = settings.weatherCity }
            }
            if settings.weather == .seasons {
                VStack(alignment: .leading, spacing: 6) {
                    Picker("Season", selection: $settings.seasonChoice) {
                        ForEach(AppSettings.SeasonChoice.allCases) { Text($0.title).tag($0) }
                    }
                    .pickerStyle(.segmented)
                    .labelsHidden()
                    .controlSize(.small)
                    Text(seasonStatus)
                        .font(.caption)
                        .foregroundStyle(.secondary)
                    if nonWinterSeason != nil {
                        Toggle("Season pictures", isOn: $settings.showSeasonPictures)
                            .toggleStyle(.switch)
                            .controlSize(.small)
                            .help("A picture on the front window and one on the ground, changing every day.")
                    }
                }
                .disabled(!settings.snowEnabled)
            }

            VStack(alignment: .leading, spacing: 6) {
                HStack {
                    Text(fallTitle)
                    Spacer()
                    Text(intensityName)
                        .foregroundStyle(.secondary)
                        .monospacedDigit()
                }
                Slider(value: $settings.intensity, in: 0.05...1) {
                    Text(fallTitle)
                } minimumValueLabel: {
                    Image(systemName: "cloud.snow")
                } maximumValueLabel: {
                    Image(systemName: "cloud.snow.fill")
                }
                .labelsHidden()
            }
            .disabled(!settings.snowEnabled)

            Divider()

            Toggle(isOn: Binding(get: { settings.pileOnWindows && !settings.behindWindows },
                                 set: { settings.pileOnWindows = $0 })) {
                VStack(alignment: .leading, spacing: 2) {
                    Text("Pile on windows")
                    if settings.behindWindows {
                        Text("Off while snow is behind windows.")
                            .font(.caption)
                            .foregroundStyle(.secondary)
                    }
                }
            }
            .toggleStyle(.switch)
            .disabled(settings.behindWindows)

            Toggle(isOn: $settings.behindWindows) {
                Text("Snow behind windows")
            }
            .toggleStyle(.switch)

            Toggle(isOn: $settings.showInScreenRecordings) {
                VStack(alignment: .leading, spacing: 2) {
                    Text("Show in screen recordings")
                    Text("Turn off to keep snow out of screenshots and screen sharing.")
                        .font(.caption)
                        .foregroundStyle(.secondary)
                }
            }
            .toggleStyle(.switch)

            Divider()

            VStack(alignment: .leading, spacing: 8) {
                Text("Decorations")
                    .font(.subheadline.weight(.semibold))
                    .foregroundStyle(.secondary)
                HStack(spacing: 8) {
                    ToyToggle(title: "Tree", systemImage: "tree", isOn: $settings.showTree)
                    ToyToggle(title: "Gift", systemImage: "gift", isOn: $settings.showGift)
                    ToyToggle(title: "Campfire", systemImage: "flame", isOn: $settings.showCampfire)
                    ToyToggle(title: "Lights", systemImage: "lightbulb", isOn: $settings.showLights)
                    ToyToggle(title: "Santa", systemImage: "moon.stars", isOn: $settings.showSanta)
                }
                HStack(spacing: 8) {
                    ToyToggle(title: "Stockings", systemImage: "sparkles", isOn: $settings.showStockings)
                        .help("Stockings hang from a snowy notch (or the middle of the menu bar).")
                    ToyToggle(title: "Surprise", systemImage: "calendar", isOn: $settings.showAdvent)
                        .help("A new little picture every day from 1 to 24 December.")
                    ToyToggle(title: "Sound", systemImage: "speaker.wave.2", isOn: $settings.soundEnabled)
                        .help("Quiet wind, fire crackle and sleigh bells. Volume is in Settings.")
                }
                HStack(spacing: 8) {
                    ActionButton(title: "Snowball", systemImage: "circle") { AppActions.shared.perform(.snowball) }
                        .help("Drops a snowball on the front window. Push it with the pointer; it grows as it rolls.")
                    ActionButton(title: "Snowman", systemImage: "figure.stand") { AppActions.shared.perform(.snowman) }
                        .help("Builds a snowman on the ground. Three snowballs stacked make one too.")
                    ActionButton(title: "Clear", systemImage: "xmark.circle") { AppActions.shared.perform(.clearSnowballs) }
                        .help("Removes snowballs and snowmen.")
                }
                HStack(spacing: 8) {
                    ActionButton(title: "Plough", systemImage: "truck.box",
                                 isOn: actions.running.contains(.plough)) { AppActions.shared.perform(.plough) }
                        .help("Clears the snow along the bottom of the screen.")
                    ActionButton(title: "Bury", systemImage: "square.stack.3d.down.forward",
                                 isOn: actions.running.contains(.bury)) { performClosingPanel(.bury) }
                        .help(actions.running.contains(.bury) ? "Dig out now." : "Snow buries the screen, then a plough digs you out. Click or press Esc to stop.")
                    ActionButton(title: "Frost", systemImage: "snowflake.circle",
                                 isOn: actions.running.contains(.frost)) { performClosingPanel(.frost) }
                        .help(actions.running.contains(.frost) ? "Thaw now." : "Frost covers the screen. Drag to scrape it off; it thaws by itself.")
                }
            }
            .disabled(!settings.snowEnabled)

            if let note = conditionsNote {
                Label(note, systemImage: "leaf")
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }

            Divider()

            HStack {
                SettingsLink {
                    Text("Settings…")
                }
                .keyboardShortcut(",")
                Button("Copy Diagnostics") { Diagnostics.copyToPasteboard() }
                    .help("Copies screen, Dock and window-position details (no window titles or contents) for bug reports.")
                Spacer()
                Button("Quit") { NSApp.terminate(nil) }
                    .keyboardShortcut("q")
            }
        }
        .padding(14)
        .frame(width: 320)
    }

    /// Bury and frost take over the screen and stop at a click, so the panel gets out of the way
    /// first; otherwise the click that closes the panel would land on the snow and stop it.
    private func performClosingPanel(_ action: AppAction) {
        let mouse = NSEvent.mouseLocation
        let panel = NSApp.windows.first { $0.isVisible && String(describing: type(of: $0)).contains("MenuBarExtra") }
            ?? NSApp.keyWindow.flatMap { !($0 is OverlayWindow) && $0.frame.contains(mouse) ? $0 : nil }
        panel?.close()
        DispatchQueue.main.async { AppActions.shared.perform(action) }
    }

    private var liveStatus: String {
        switch weather.status {
        case .idle, .locating: return "Finding your approximate location…"
        case .denied: return "Location is off for this app. Type a city, or allow it in System Settings > Privacy & Security > Location Services."
        case .loading: return "Getting the forecast…"
        case .ready(let state):
            let place = weather.place.map { " in \($0)" } ?? ""
            return "Now\(place): \(state.summary). Forecast from \(weather.source)."
        case .failed(let message): return "\(message). Showing snow. Type a city or retry."
        }
    }

    /// "12 sleeps until Christmas · Today: a robin", in December (or always, if it is close).
    private var holidayLine: String? {
        guard settings.holidayExtras else { return nil }
        let calendar = SeasonCalendar()
        let now = Date()
        let days = calendar.daysUntilChristmas(from: now)
        guard days <= 40 else { return nil }
        var line = calendar.countdownText(from: now)
        if settings.showAdvent, let day = calendar.adventDay(now), let item = Advent.item(day: day) {
            line += " · Today: \(item.title)"
        }
        return line
    }

    private var seasonStatus: String {
        let prefix = settings.seasonChoice == .auto ? "By the calendar: " : ""
        switch settings.currentSeason() {
        case .winter: return prefix + "winter snow."
        case .spring: return prefix + "spring blossom petals."
        case .summer: return prefix + "summer fireflies."
        case .autumn: return prefix + "autumn leaves."
        }
    }

    /// The season falling instead of snow, when Seasons is picked and it is not winter.
    private var nonWinterSeason: Season? {
        guard settings.weather == .seasons else { return nil }
        let season = settings.currentSeason()
        return season == .winter ? nil : season
    }

    private var fallTitle: String {
        switch nonWinterSeason {
        case .spring: return "Petals"
        case .summer: return "Fireflies"
        case .autumn: return "Leaves"
        default: return settings.weather == .rain ? "Rainfall" : "Snowfall"
        }
    }

    private var intensityName: String {
        if nonWinterSeason != nil {
            switch settings.intensity {
            case ..<0.25: return "A few"
            case ..<0.55: return "Some"
            case ..<0.85: return "Many"
            default: return "Lots"
            }
        }
        switch settings.intensity {
        case ..<0.25: return "Light"
        case ..<0.55: return "Steady"
        case ..<0.85: return "Heavy"
        default: return "Blizzard"
        }
    }

    private var conditionsNote: String? {
        var notes: [String] = []
        if settings.fadeDuringCalls && calls.inCall {
            notes.append(calls.cameraInUse ? "Paused: camera in use" : "Paused: microphone in use")
        }
        if conditions.lowPowerMode {
            notes.append("Low Power Mode: lighter snow at 30 fps")
        } else if conditions.onBattery {
            notes.append("On battery: 30 fps")
        }
        if conditions.reduceMotion {
            notes.append("Reduce Motion: gentler snow")
        }
        return notes.isEmpty ? nil : notes.joined(separator: " · ")
    }
}

/// A square button that is filled with the accent colour while its decoration is out.
struct ToyToggle: View {
    let title: String
    let systemImage: String
    @Binding var isOn: Bool

    var body: some View {
        Tile(title: title, systemImage: systemImage, isOn: isOn) { isOn.toggle() }
            .help(isOn ? "Put away the \(title.lowercased())" : "Put out the \(title.lowercased())")
    }
}

/// A square button for a one-off action, matching `ToyToggle`. Lit while the action is running.
struct ActionButton: View {
    let title: String
    let systemImage: String
    var isOn = false
    let action: () -> Void

    var body: some View {
        Tile(title: title, systemImage: systemImage, isOn: isOn, action: action)
    }
}

/// The square used by both: icon over a caption. On is a solid accent fill with white text, so the
/// state reads at a glance on any wallpaper behind the panel's material.
private struct Tile: View {
    let title: String
    let systemImage: String
    let isOn: Bool
    let action: () -> Void
    @Environment(\.isEnabled) private var isEnabled

    var body: some View {
        Button(action: action) {
            VStack(spacing: 4) {
                Image(systemName: systemImage)
                    .symbolVariant(isOn ? .fill : .none)
                    .font(.title3)
                Text(title)
                    .font(.caption.weight(isOn ? .semibold : .regular))
            }
            .frame(maxWidth: .infinity, minHeight: 48)
            .foregroundStyle(isOn ? Color.white : Color.primary)
            .background(
                RoundedRectangle(cornerRadius: 8, style: .continuous)
                    .fill(isOn ? Color.accentColor : Color.primary.opacity(0.06))
            )
            .overlay(
                RoundedRectangle(cornerRadius: 8, style: .continuous)
                    .strokeBorder(Color.primary.opacity(isOn ? 0 : 0.12))
            )
            .contentShape(RoundedRectangle(cornerRadius: 8, style: .continuous))
        }
        .buttonStyle(.plain)
        .opacity(isEnabled ? 1 : 0.45)
        .accessibilityAddTraits(isOn ? .isSelected : [])
        .animation(.easeOut(duration: 0.15), value: isOn)
    }
}
