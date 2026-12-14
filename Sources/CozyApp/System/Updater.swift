import AppKit
import Combine
import Sparkle

/// Updates through Sparkle 2 (docs/RELEASE_PLAN.md, section 3). The feed is SUFeedURL in Info.plist and
/// every update must be signed with the EdDSA key whose public half is SUPublicEDKey, so a hacked website
/// cannot ship a fake update. Builds without that key (debug runs, CI test builds) have no updater.
final class Updater: NSObject, ObservableObject {
    static let shared = Updater()

    @Published private(set) var canCheck = false
    private var controller: SPUStandardUpdaterController?
    private var watch: AnyCancellable?

    /// True when this build can update itself: a bundled app with a feed and a public key.
    static var isConfigured: Bool {
        let info = Bundle.main.infoDictionary ?? [:]
        let feed = (info["SUFeedURL"] as? String) ?? ""
        let key = (info["SUPublicEDKey"] as? String) ?? ""
        return Bundle.main.bundleURL.pathExtension == "app" && feed.hasPrefix("https://") && key.count >= 40
    }

    var isAvailable: Bool { controller != nil }

    /// Starts the updater; it checks in the background once a day (SUScheduledCheckInterval).
    func start() {
        guard controller == nil, Updater.isConfigured else { return }
        let controller = SPUStandardUpdaterController(startingUpdater: true, updaterDelegate: nil,
                                                      userDriverDelegate: self)
        self.controller = controller
        watch = controller.updater.publisher(for: \.canCheckForUpdates)
            .receive(on: RunLoop.main)
            .sink { [weak self] in self?.canCheck = $0 }
    }

    /// "Check for Updates…": shows Sparkle's window with the result, even when up to date.
    func checkForUpdates() {
        guard let controller else { return }
        NSApp.activate(ignoringOtherApps: true)
        controller.checkForUpdates(nil)
    }

    var automaticallyChecks: Bool {
        get { controller?.updater.automaticallyChecksForUpdates ?? false }
        set {
            objectWillChange.send()
            controller?.updater.automaticallyChecksForUpdates = newValue
        }
    }

    var automaticallyDownloads: Bool {
        get { controller?.updater.automaticallyDownloadsUpdates ?? false }
        set {
            objectWillChange.send()
            controller?.updater.automaticallyDownloadsUpdates = newValue
        }
    }

    var lastChecked: Date? { controller?.updater.lastUpdateCheckDate }

    var currentVersion: String {
        let info = Bundle.main.infoDictionary ?? [:]
        let short = (info["CFBundleShortVersionString"] as? String) ?? "?"
        let build = (info["CFBundleVersion"] as? String) ?? "?"
        return "\(short) (\(build))"
    }
}

extension Updater: SPUStandardUserDriverDelegate {
    /// SkyDrift lives in the menu bar and has no Dock icon, so a background check that finds an update
    /// brings its window forward instead of leaving it behind other apps.
    var supportsGentleScheduledUpdateReminders: Bool { true }

    func standardUserDriverShouldHandleShowingScheduledUpdate(_ update: SUAppcastItem,
                                                              andInImmediateFocus immediateFocus: Bool) -> Bool {
        true
    }

    func standardUserDriverWillHandleShowingUpdate(_ handleShowingUpdate: Bool, forUpdate update: SUAppcastItem,
                                                   state: SPUUserUpdateState) {
        if handleShowingUpdate {
            NSApp.activate(ignoringOtherApps: true)
        }
    }
}
