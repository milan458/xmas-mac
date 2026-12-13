import SwiftUI

@main
struct CozyAppMain: App {
    @NSApplicationDelegateAdaptor(AppDelegate.self) private var appDelegate

    var body: some Scene {
        // The menu bar icon is an SF Symbol, which macOS treats as a single-colour template image.
        MenuBarExtra("SkyDrift", systemImage: "snowflake") {
            MenuPanel(settings: .shared, conditions: .shared)
        }
        .menuBarExtraStyle(.window)

        Settings {
            SettingsView(settings: .shared)
        }
    }
}
