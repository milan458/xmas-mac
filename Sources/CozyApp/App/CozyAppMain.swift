import AppKit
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
        .commands {
            CommandGroup(after: .appInfo) {
                if Updater.shared.isAvailable {
                    Button("Check for Updates…") { Updater.shared.checkForUpdates() }
                }
            }
            CommandGroup(replacing: .newItem) {}
            CommandGroup(before: .windowList) {
                Button("SkyDrift") { MainWindow.shared.show() }
                    .keyboardShortcut("0")
                Divider()
            }
            CommandGroup(replacing: .help) {
                Button("SkyDrift Help") { NSWorkspace.shared.open(URL(string: "https://skydriftmac.app/support")!) }
                Button("Gift SkyDrift to a Friend…") { NSWorkspace.shared.open(LicenceEntryView.giftURL) }
            }
        }
    }
}
