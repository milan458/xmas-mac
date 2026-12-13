import AppKit
import SwiftUI
import UniformTypeIdentifiers

/// The Settings window (Cmd-, from the panel). Standard SwiftUI form, system controls only.
struct SettingsView: View {
    @ObservedObject var settings: AppSettings

    var body: some View {
        TabView {
            GeneralSettings(settings: settings)
                .tabItem { Label("General", systemImage: "gearshape") }
            DisplaySettings(settings: settings)
                .tabItem { Label("Displays", systemImage: "display.2") }
            AppExclusionSettings(settings: settings)
                .tabItem { Label("Apps", systemImage: "app.badge.checkmark") }
        }
        .frame(width: 460)
        .onAppear { NSApp.activate() }
    }
}

private struct GeneralSettings: View {
    @ObservedObject var settings: AppSettings
    @State private var openAtLogin = LoginItem.isEnabled
    @State private var loginError: String?

    var body: some View {
        Form {
            Section {
                Toggle("Open at login", isOn: $openAtLogin)
                    .onChange(of: openAtLogin) { _, enabled in
                        loginError = LoginItem.set(enabled)
                        openAtLogin = LoginItem.isEnabled
                    }
                if let loginError {
                    Text(loginError).font(.caption).foregroundStyle(.red)
                } else if LoginItem.needsApproval {
                    Text("Allow it in System Settings > General > Login Items.")
                        .font(.caption).foregroundStyle(.secondary)
                }
            }
            Section {
                Toggle(isOn: $settings.fadeDuringCalls) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text("Fade out during calls")
                        Text("While a camera or microphone is in use. Only device status is read; no permission is needed.")
                            .font(.caption).foregroundStyle(.secondary)
                    }
                }
                Toggle(isOn: $settings.showInScreenRecordings) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text("Show in screen recordings")
                        Text("Turn off to keep snow out of screenshots and screen sharing.")
                            .font(.caption).foregroundStyle(.secondary)
                    }
                }
            }
        }
        .formStyle(.grouped)
        .frame(minHeight: 260)
    }
}

private struct DisplaySettings: View {
    @ObservedObject var settings: AppSettings
    private struct Screen: Identifiable {
        var id: String
        var name: String
    }

    @State private var screens: [Screen] = []

    var body: some View {
        Form {
            Section("Snow on") {
                ForEach(screens) { screen in
                    Toggle(screen.name, isOn: Binding(
                        get: { !settings.disabledDisplays.contains(screen.id) },
                        set: { on in
                            if on { settings.disabledDisplays.removeAll { $0 == screen.id } }
                            else if !settings.disabledDisplays.contains(screen.id) { settings.disabledDisplays.append(screen.id) }
                        }))
                }
            }
        }
        .formStyle(.grouped)
        .frame(minHeight: 260)
        .onAppear(perform: reload)
        .onReceive(NotificationCenter.default.publisher(for: NSApplication.didChangeScreenParametersNotification)) { _ in reload() }
    }

    private func reload() {
        screens = NSScreen.screens.map { Screen(id: $0.stableID, name: $0.localizedName) }
    }
}

private struct AppExclusionSettings: View {
    @ObservedObject var settings: AppSettings
    @State private var selection: String?

    var body: some View {
        Form {
            Section {
                if settings.excludedApps.isEmpty {
                    Text("No apps. Snow shows over every app.")
                        .foregroundStyle(.secondary)
                }
                ForEach(settings.excludedApps, id: \.self) { bundleID in
                    HStack {
                        AppIcon(bundleID: bundleID)
                        Text(AppIcon.name(for: bundleID))
                        Spacer()
                        Button {
                            settings.excludedApps.removeAll { $0 == bundleID }
                        } label: {
                            Image(systemName: "minus.circle")
                        }
                        .buttonStyle(.borderless)
                        .help("Show snow over this app again")
                    }
                }
            } header: {
                Text("Hide snow while these apps are in front")
            } footer: {
                HStack {
                    Spacer()
                    Button("Add App…", action: addApp)
                }
            }
        }
        .formStyle(.grouped)
        .frame(minHeight: 260)
    }

    private func addApp() {
        let panel = NSOpenPanel()
        panel.allowedContentTypes = [.application]
        panel.directoryURL = URL(fileURLWithPath: "/Applications")
        panel.allowsMultipleSelection = true
        guard panel.runModal() == .OK else { return }
        for url in panel.urls {
            guard let id = Bundle(url: url)?.bundleIdentifier, !settings.excludedApps.contains(id) else { continue }
            settings.excludedApps.append(id)
        }
    }
}

private struct AppIcon: View {
    let bundleID: String

    var body: some View {
        if let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundleID) {
            Image(nsImage: NSWorkspace.shared.icon(forFile: url.path))
                .resizable()
                .frame(width: 20, height: 20)
        } else {
            Image(systemName: "app")
                .frame(width: 20, height: 20)
        }
    }

    static func name(for bundleID: String) -> String {
        guard let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundleID) else { return bundleID }
        return FileManager.default.displayName(atPath: url.path).replacingOccurrences(of: ".app", with: "")
    }
}
