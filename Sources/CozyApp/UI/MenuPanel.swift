import CozyKit
import AppKit
import SwiftUI

/// The menu bar panel. System font, system switches and slider, system material (from MenuBarExtra).
struct MenuPanel: View {
    @ObservedObject var settings: AppSettings
    @ObservedObject var conditions: SystemConditions
    @ObservedObject var calls = CallMonitor.shared
    @ObservedObject var weather = WeatherService.shared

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

            Picker("Weather", selection: $settings.weather) {
                ForEach(AppSettings.Weather.allCases) { weather in
                    Text(weather.title).tag(weather)
                }
            }
            .pickerStyle(.segmented)
            .labelsHidden()
            .disabled(!settings.snowEnabled)
            if settings.weather == .live {
                Text(liveStatus)
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }

            VStack(alignment: .leading, spacing: 6) {
                HStack {
                    Text(settings.weather == .rain ? "Rainfall" : "Snowfall")
                    Spacer()
                    Text(intensityName)
                        .foregroundStyle(.secondary)
                        .monospacedDigit()
                }
                Slider(value: $settings.intensity, in: 0.05...1) {
                    Text("Snowfall")
                } minimumValueLabel: {
                    Image(systemName: "cloud.snow")
                } maximumValueLabel: {
                    Image(systemName: "cloud.snow.fill")
                }
                .labelsHidden()
            }
            .disabled(!settings.snowEnabled)

            Divider()

            Toggle(isOn: $settings.pileOnWindows) {
                Text("Pile on windows")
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
                }
                HStack(spacing: 8) {
                    ActionButton(title: "Snowball", systemImage: "circle.fill") { AppActions.shared.perform(.snowball) }
                        .help("Drops a snowball on the front window. Push it with the pointer; it grows as it rolls.")
                    ActionButton(title: "Snowman", systemImage: "figure.stand") { AppActions.shared.perform(.snowman) }
                        .help("Builds a snowman on the ground. Three snowballs stacked make one too.")
                    ActionButton(title: "Clear", systemImage: "xmark.circle") { AppActions.shared.perform(.clearSnowballs) }
                        .help("Removes snowballs and snowmen.")
                }
                HStack(spacing: 8) {
                    ActionButton(title: "Plough", systemImage: "truck.box") { AppActions.shared.perform(.plough) }
                        .help("Clears the snow along the bottom of the screen.")
                    ActionButton(title: "Bury", systemImage: "square.stack.3d.down.forward") { AppActions.shared.perform(.bury) }
                        .help("Snow buries the screen, then a plough digs you out. Click or press Esc to stop.")
                    ActionButton(title: "Frost", systemImage: "snowflake.circle") { AppActions.shared.perform(.frost) }
                        .help("Frost covers the screen. Drag to scrape it off; it thaws by itself.")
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

    private var liveStatus: String {
        switch weather.status {
        case .idle, .locating: return "Finding your approximate location…"
        case .denied: return "Location is off for this app. Allow it in System Settings > Privacy & Security > Location Services."
        case .loading: return "Getting the forecast…"
        case .ready(let state): return "Now: \(state.summary). Forecast from MET Norway."
        case .failed(let message): return "\(message). Showing snow."
        }
    }

    private var intensityName: String {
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

/// A square button that stays highlighted while its decoration is out.
struct ToyToggle: View {
    let title: String
    let systemImage: String
    @Binding var isOn: Bool

    var body: some View {
        Toggle(isOn: $isOn) {
            VStack(spacing: 4) {
                Image(systemName: systemImage)
                    .font(.title3)
                Text(title)
                    .font(.caption)
            }
            .frame(maxWidth: .infinity, minHeight: 44)
        }
        .toggleStyle(.button)
        .help(isOn ? "Put away the \(title.lowercased())" : "Put out the \(title.lowercased())")
    }
}

/// A square button for a one-off action, matching `ToyToggle`.
struct ActionButton: View {
    let title: String
    let systemImage: String
    let action: () -> Void

    var body: some View {
        Button(action: action) {
            VStack(spacing: 4) {
                Image(systemName: systemImage)
                    .font(.title3)
                Text(title)
                    .font(.caption)
            }
            .frame(maxWidth: .infinity, minHeight: 44)
        }
    }
}
