import AppKit
import CozyKit
import SwiftUI

/// The pages of the main window (docs/CHANGE_PLAN.md, 2.3). Built from the views the panel and
/// Settings already use, so nothing is duplicated.
enum MainPage: String, CaseIterable, Identifiable, Hashable {
    case home, toys, scenes, holidays, displays, apps, folders, general, licence

    var id: String { rawValue }

    var title: String {
        switch self {
        case .home: return "Home"
        case .toys: return "Toys"
        case .scenes: return "Scenes"
        case .holidays: return "Seasons and holidays"
        case .displays: return "Displays"
        case .apps: return "Apps"
        case .folders: return "Folders"
        case .general: return "General"
        case .licence: return "Licence"
        }
    }

    var symbol: String {
        switch self {
        case .home: return "house"
        case .toys: return "snowflake"
        case .scenes: return "photo.on.rectangle"
        case .holidays: return "star"
        case .displays: return "display.2"
        case .apps: return "app.badge.checkmark"
        case .folders: return "folder"
        case .general: return "gearshape"
        case .licence: return "key"
        }
    }

    static let play: [MainPage] = [.home, .toys, .scenes]
    static let setup: [MainPage] = [.holidays, .displays, .apps, .folders, .general, .licence]
}

struct MainWindowView: View {
    @ObservedObject var settings: AppSettings
    @ObservedObject var conditions: SystemConditions
    @State var page: MainPage = .home
    let firstLaunch: Bool

    var body: some View {
        NavigationSplitView {
            List(selection: $page) {
                Section {
                    ForEach(MainPage.play) { item in
                        Label(item.title, systemImage: item.symbol).tag(item)
                    }
                }
                Section("Settings") {
                    ForEach(MainPage.setup) { item in
                        Label(item.title, systemImage: item.symbol).tag(item)
                    }
                }
            }
            .navigationSplitViewColumnWidth(min: 180, ideal: 200)
        } detail: {
            detail
                .navigationTitle(page.title)
        }
        .frame(minWidth: 720, minHeight: 540)
    }

    @ViewBuilder private var detail: some View {
        switch page {
        case .home:
            ScrollView {
                VStack(alignment: .leading, spacing: 12) {
                    if firstLaunch {
                        Label("Snow is on. It settles on this window too.", systemImage: "snowflake")
                            .font(.callout)
                            .foregroundStyle(.secondary)
                            .padding(.horizontal, 20)
                            .padding(.top, 16)
                    }
                    MenuPanel(settings: settings, conditions: conditions, embedded: true)
                }
                .frame(maxWidth: .infinity, alignment: .leading)
            }
        case .toys: ToySettings(settings: settings)
        case .scenes: SceneSettings()
        case .holidays: HolidaySettings(settings: settings)
        case .displays: DisplaySettings(settings: settings)
        case .apps: AppExclusionSettings(settings: settings)
        case .folders: FolderIconSettings()
        case .general: GeneralSettings(settings: settings)
        case .licence: LicenceSettings()
        }
    }
}

/// The main window: opened on first launch, by clicking the Dock icon, and from "Open SkyDrift" in the
/// menu bar panel. Closing it doesn't quit; the snow runs with no window open.
final class MainWindow: NSObject, NSWindowDelegate {
    static let shared = MainWindow()
    private static let shownKey = "mainWindowShown"
    private var window: NSWindow?

    /// True until the window has been shown once on this Mac.
    static var neverShown: Bool { !UserDefaults.standard.bool(forKey: shownKey) }

    func show(_ page: MainPage = .home) {
        if window == nil {
            let view = MainWindowView(settings: .shared, conditions: .shared, page: page,
                                      firstLaunch: Self.neverShown)
            let hosting = NSHostingController(rootView: view)
            hosting.sizingOptions = [.minSize]
            let window = NSWindow(contentViewController: hosting)
            window.title = "SkyDrift"
            window.styleMask = [.titled, .closable, .miniaturizable, .resizable, .fullSizeContentView]
            window.isReleasedWhenClosed = false
            window.delegate = self
            window.setContentSize(NSSize(width: 820, height: 600))
            if !window.setFrameUsingName("SkyDriftMain") {
                window.center()
            }
            window.setFrameAutosaveName("SkyDriftMain")
            self.window = window
        }
        UserDefaults.standard.set(true, forKey: Self.shownKey)
        NSApp.activate(ignoringOtherApps: true)
        window?.makeKeyAndOrderFront(nil)
    }

    func windowDidMiniaturize(_ notification: Notification) {
        // A minimised window takes a tile in the Dock, which the Dock snow allows for.
        WindowTracker.ownMinimised = 1
    }

    func windowDidDeminiaturize(_ notification: Notification) {
        WindowTracker.ownMinimised = 0
    }

    func windowWillClose(_ notification: Notification) {
        WindowTracker.ownMinimised = 0
    }
}
