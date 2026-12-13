import AppKit
import CozyKit
import ImageIO

/// The painted scenes (the same ones the screen saver shows) as desktop pictures.
///
/// The scenes ship inside the screen saver, at SkyDrift.saver/Contents/Resources/Scenes. A chosen one is
/// copied to Application Support first, so the desktop keeps it when the app is moved or updated. The
/// user's own desktop picture on each display is remembered the first time, and "Your own wallpaper"
/// puts it back. macOS applies a desktop picture to the current Space of each display.
final class Wallpapers: ObservableObject {
    static let shared = Wallpapers()

    struct Scene: Identifiable {
        let id: String
        let title: String
        var season: Season { Season(rawValue: String(id.prefix { $0 != "_" })) ?? .winter }
    }

    static let scenes: [Scene] = [
        Scene(id: "winter_village", title: "Snowy village"),
        Scene(id: "winter_cabin", title: "Cabin under the northern lights"),
        Scene(id: "winter_lake", title: "Frozen lake by moonlight"),
        Scene(id: "winter_square", title: "Christmas tree in the square"),
        Scene(id: "winter_valley", title: "Mountain valley at dusk"),
        Scene(id: "winter_lanterns", title: "Lantern path in the forest"),
        Scene(id: "spring_cottage", title: "Spring cottage and orchard"),
        Scene(id: "spring_lake", title: "Blossom lake at dawn"),
        Scene(id: "summer_meadow", title: "Summer meadow at dusk"),
        Scene(id: "summer_beach", title: "Beach at sunset"),
        Scene(id: "autumn_lane", title: "Autumn lane"),
        Scene(id: "autumn_farm", title: "Farmhouse under a harvest moon"),
    ]

    /// The scene on the desktop, if this app put it there.
    @Published private(set) var current: String?
    @Published private(set) var lastError: String?

    private let defaults = UserDefaults.standard
    private enum Key {
        static let current = "wallpaperScene"
        static let originals = "wallpaperOriginals"
    }
    private var thumbnails: [String: NSImage] = [:]

    private init() {
        current = defaults.string(forKey: Key.current)
    }

    /// Whether the scenes are in this build (they are not when running from `swift run`).
    var available: Bool { sourceURL(for: Wallpapers.scenes[0].id) != nil }

    var hasOriginals: Bool { !(originals.isEmpty) }

    func title(for id: String?) -> String {
        guard let id, let scene = Wallpapers.scenes.first(where: { $0.id == id }) else { return "Your own" }
        return scene.title
    }

    /// Puts `id` on the desktop of every display, remembering each display's own picture first.
    func apply(_ id: String) {
        lastError = nil
        guard let source = sourceURL(for: id) else {
            lastError = "That scene is missing from this build."
            return
        }
        let target: URL
        do {
            target = try installedCopy(of: source, id: id)
        } catch {
            lastError = "Could not copy the scene: \(error.localizedDescription)"
            return
        }
        var saved = originals
        for screen in NSScreen.screens {
            let key = screen.stableID
            if saved[key] == nil, let mine = NSWorkspace.shared.desktopImageURL(for: screen),
               !mine.path.hasPrefix(Wallpapers.folder.path) {
                saved[key] = mine.path
            }
            do {
                try NSWorkspace.shared.setDesktopImageURL(target, for: screen, options: [
                    .imageScaling: NSImageScaling.scaleProportionallyUpOrDown.rawValue,
                    .allowClipping: true,
                ])
            } catch {
                lastError = "macOS refused the desktop picture: \(error.localizedDescription)"
            }
        }
        originals = saved
        current = id
        defaults.set(id, forKey: Key.current)
    }

    /// Puts back the desktop picture each display had before the first scene.
    func restore() {
        lastError = nil
        let saved = originals
        for screen in NSScreen.screens {
            guard let path = saved[screen.stableID], FileManager.default.fileExists(atPath: path) else { continue }
            do {
                try NSWorkspace.shared.setDesktopImageURL(URL(fileURLWithPath: path), for: screen, options: [
                    .imageScaling: NSImageScaling.scaleProportionallyUpOrDown.rawValue,
                    .allowClipping: true,
                ])
            } catch {
                lastError = "macOS refused the desktop picture: \(error.localizedDescription)"
            }
        }
        originals = [:]
        current = nil
        defaults.removeObject(forKey: Key.current)
    }

    /// A small picture of the scene for the menu.
    func thumbnail(for id: String) -> NSImage? {
        if let cached = thumbnails[id] { return cached }
        guard let url = sourceURL(for: id), let source = CGImageSourceCreateWithURL(url as CFURL, nil) else { return nil }
        let options: [CFString: Any] = [
            kCGImageSourceCreateThumbnailFromImageAlways: true,
            kCGImageSourceThumbnailMaxPixelSize: 96,
        ]
        guard let cg = CGImageSourceCreateThumbnailAtIndex(source, 0, options as CFDictionary) else { return nil }
        let image = NSImage(cgImage: cg, size: NSSize(width: 48, height: 27))
        thumbnails[id] = image
        return image
    }

    // MARK: Files

    private static var folder: URL {
        let base = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        return base.appendingPathComponent("SkyDrift/Wallpapers", isDirectory: true)
    }

    private func sourceURL(for id: String) -> URL? {
        let url = Bundle.main.resourceURL?
            .appendingPathComponent("SkyDrift.saver/Contents/Resources/Scenes/\(id).jpg")
        return url.flatMap { FileManager.default.fileExists(atPath: $0.path) ? $0 : nil }
    }

    private func installedCopy(of source: URL, id: String) throws -> URL {
        let manager = FileManager.default
        try manager.createDirectory(at: Wallpapers.folder, withIntermediateDirectories: true)
        let target = Wallpapers.folder.appendingPathComponent("\(id).jpg")
        if !manager.fileExists(atPath: target.path) {
            try manager.copyItem(at: source, to: target)
        }
        return target
    }

    /// Display id to the path of that display's own desktop picture.
    private var originals: [String: String] {
        get { defaults.dictionary(forKey: Key.originals) as? [String: String] ?? [:] }
        set { defaults.set(newValue, forKey: Key.originals) }
    }
}
