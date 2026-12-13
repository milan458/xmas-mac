import AppKit
import SwiftUI

/// The menu bar panel. System font, system switches and slider, system material (from MenuBarExtra).
struct MenuPanel: View {
    @ObservedObject var settings: AppSettings
    @ObservedObject var conditions: SystemConditions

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

            VStack(alignment: .leading, spacing: 6) {
                HStack {
                    Text("Snowfall")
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
            }
            .disabled(!settings.snowEnabled)

            if let note = conditionsNote {
                Label(note, systemImage: "leaf")
                    .font(.caption)
                    .foregroundStyle(.secondary)
            }

            Divider()

            HStack {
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
