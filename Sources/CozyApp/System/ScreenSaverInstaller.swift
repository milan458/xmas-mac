import AppKit

/// Puts SkyDrift's screen saver in ~/Library/Screen Savers straight from the app (no installer prompt),
/// keeps it up to date when the app is updated, and opens the places macOS keeps for the rest.
///
/// macOS has no supported way for an app to choose the active screen saver, so the last step, picking
/// SkyDrift in System Settings > Screen Saver, stays with the user; `openSystemSettings` takes them there.
final class ScreenSaverInstaller: ObservableObject {
    static let shared = ScreenSaverInstaller()

    enum State: Equatable {
        /// Running from `swift run`: there is no saver bundle to install.
        case unavailable
        case notInstalled
        /// Installed from an older SkyDrift.
        case outdated
        case installed
    }

    @Published private(set) var state: State = .unavailable
    @Published private(set) var message: String?

    private static let name = "SkyDrift.saver"

    var bundled: URL? { Bundle.main.url(forResource: "SkyDrift", withExtension: "saver") }

    private var userFolder: URL {
        FileManager.default.urls(for: .libraryDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("Screen Savers", isDirectory: true)
    }

    var installedURL: URL { userFolder.appendingPathComponent(ScreenSaverInstaller.name) }

    private init() {
        refresh()
    }

    func refresh() {
        guard let bundled else {
            state = .unavailable
            return
        }
        let manager = FileManager.default
        guard manager.fileExists(atPath: installedURL.path) else {
            state = .notInstalled
            return
        }
        state = fingerprint(of: installedURL) == fingerprint(of: bundled) ? .installed : .outdated
    }

    /// Copies the saver into ~/Library/Screen Savers, replacing an older copy.
    @discardableResult
    func install() -> Bool {
        message = nil
        guard let bundled else {
            message = "The screen saver is only in the packaged app."
            return false
        }
        let manager = FileManager.default
        do {
            try manager.createDirectory(at: userFolder, withIntermediateDirectories: true)
            // Copy beside the old one first, so a failed copy never leaves no saver at all.
            let staging = userFolder.appendingPathComponent(".SkyDrift-\(UUID().uuidString).saver")
            try manager.copyItem(at: bundled, to: staging)
            if manager.fileExists(atPath: installedURL.path) {
                _ = try manager.replaceItemAt(installedURL, withItemAt: staging)
            } else {
                try manager.moveItem(at: staging, to: installedURL)
            }
            refresh()
            return true
        } catch {
            message = "Could not install the screen saver: \(error.localizedDescription)"
            refresh()
            return false
        }
    }

    /// On launch: an installed saver from an older version is replaced, so its scenes and fixes
    /// arrive with the app update. Nothing is installed that was not there before.
    func updateIfInstalled() {
        refresh()
        if state == .outdated { install() }
    }

    func uninstall() {
        message = nil
        do {
            try FileManager.default.trashItem(at: installedURL, resultingItemURL: nil)
        } catch {
            message = "Could not remove the screen saver: \(error.localizedDescription)"
        }
        refresh()
    }

    /// System Settings > Screen Saver, where SkyDrift is picked and its Options… are.
    func openSystemSettings() {
        let panes = ["x-apple.systempreferences:com.apple.ScreenSaver-Settings.extension",
                     "x-apple.systempreferences:com.apple.preference.desktopscreeneffect"]
        for pane in panes {
            if let url = URL(string: pane), NSWorkspace.shared.open(url) { return }
        }
    }

    /// Starts the chosen screen saver now (SkyDrift once it is picked in System Settings).
    func startNow() {
        let engine = URL(fileURLWithPath: "/System/Library/CoreServices/ScreenSaverEngine.app")
        NSWorkspace.shared.openApplication(at: engine, configuration: NSWorkspace.OpenConfiguration()) { _, error in
            if let error {
                DispatchQueue.main.async { self.message = "Could not start the screen saver: \(error.localizedDescription)" }
            }
        }
    }

    /// Every file in the bundle with its size: changes whenever the saver's code or scenes do.
    private func fingerprint(of bundle: URL) -> [String: Int] {
        var result: [String: Int] = [:]
        let keys: [URLResourceKey] = [.isRegularFileKey, .fileSizeKey]
        guard let walker = FileManager.default.enumerator(at: bundle, includingPropertiesForKeys: keys) else { return result }
        let base = bundle.standardizedFileURL.path
        for case let url as URL in walker {
            guard let values = try? url.resourceValues(forKeys: Set(keys)), values.isRegularFile == true else { continue }
            let path = String(url.standardizedFileURL.path.dropFirst(base.count))
            result[path] = values.fileSize ?? 0
        }
        return result
    }
}
