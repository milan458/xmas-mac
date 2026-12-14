import SwiftUI

@main
struct CozyAppMain: App {
    @NSApplicationDelegateAdaptor(AppDelegate.self) private var appDelegate

    var body: some Scene {
        // The menu bar icon is the SkyDrift mark, a template image that macOS tints for the menu bar.
        MenuBarExtra {
            MenuPanel(settings: .shared, conditions: .shared)
        } label: {
            Image(nsImage: MenuBarIcon.image)
                .accessibilityLabel("SkyDrift")
        }
        .menuBarExtraStyle(.window)

        Settings {
            SettingsView(settings: .shared)
        }
    }
}
