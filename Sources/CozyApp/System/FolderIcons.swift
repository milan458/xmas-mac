import AppKit

/// Christmas icons for folders the user picks, and a way to put the standard icon back.
/// Uses `NSWorkspace.setIcon`, which stores the icon with the folder; only folders chosen in an
/// open panel are touched.
enum FolderStyle: String, CaseIterable, Identifiable {
    case snowy, gift, ginger, ice, sweater, cabin

    var id: String { rawValue }

    var title: String {
        switch self {
        case .snowy: return "Snowy"
        case .gift: return "Gift-wrapped"
        case .ginger: return "Gingerbread"
        case .ice: return "Frosted ice"
        case .sweater: return "Christmas jumper"
        case .cabin: return "Snowy cabin"
        }
    }

    var image: NSImage? {
        TextureLibrary.resourceURL("folder_\(rawValue)", ext: "png").flatMap(NSImage.init(contentsOf:))
    }
}

final class FolderIcons: ObservableObject {
    static let shared = FolderIcons()
    private static let key = "dressedFolders"

    /// Folder path to the style it was given, so it can be listed and restored.
    @Published private(set) var dressed: [String: FolderStyle]

    private init() {
        let stored = UserDefaults.standard.dictionary(forKey: FolderIcons.key) as? [String: String] ?? [:]
        dressed = stored.compactMapValues(FolderStyle.init(rawValue:))
    }

    /// Gives each folder the style's icon. Returns the folders that could not be changed.
    @discardableResult
    func dress(_ urls: [URL], style: FolderStyle) -> [URL] {
        guard let image = style.image else { return urls }
        var failed: [URL] = []
        for url in urls {
            if NSWorkspace.shared.setIcon(image, forFile: url.path, options: []) {
                dressed[url.path] = style
            } else {
                failed.append(url)
            }
        }
        save()
        return failed
    }

    func restore(_ path: String) {
        if FileManager.default.fileExists(atPath: path) {
            NSWorkspace.shared.setIcon(nil, forFile: path, options: [])
        }
        dressed.removeValue(forKey: path)
        save()
    }

    func restoreAll() {
        for path in dressed.keys { restore(path) }
    }

    private func save() {
        UserDefaults.standard.set(dressed.mapValues(\.rawValue), forKey: FolderIcons.key)
    }
}
