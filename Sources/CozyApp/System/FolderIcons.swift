import AppKit
import CozyKit

/// Christmas icons for folders the user picks, and a way to put the standard icon back.
/// Uses `NSWorkspace.setIcon`, which stores the icon with the folder. Only folders the user chose,
/// or the folders directly inside Desktop, Documents and Downloads when asked, are touched. Code
/// projects (a `.git` inside), packages, links and hidden folders are always left alone.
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

    private enum Key {
        static let dressed = "dressedFolders"
        static let autoDress = "folderAutoDressDesktop"
        static let autoStyle = "folderAutoStyle"
        static let autoRestore = "folderRestoreAfterHolidays"
        static let restoreDate = "folderRestoreDate"
    }

    /// Folder path to the style it was given, so it can be listed and restored.
    @Published private(set) var dressed: [String: FolderStyle]

    /// Give new folders on the Desktop the `autoStyle` icon as they appear.
    @Published var autoDressDesktop: Bool {
        didSet { defaults.set(autoDressDesktop, forKey: Key.autoDress); updateWatcher() }
    }

    @Published var autoStyle: FolderStyle {
        didSet { defaults.set(autoStyle.rawValue, forKey: Key.autoStyle) }
    }

    /// Put every dressed folder back to normal on `restoreDate`.
    @Published var restoreAfterHolidays: Bool {
        didSet { defaults.set(restoreAfterHolidays, forKey: Key.autoRestore); checkRestoreDate() }
    }

    @Published var restoreDate: Date {
        didSet { defaults.set(restoreDate, forKey: Key.restoreDate); checkRestoreDate() }
    }

    private let defaults = UserDefaults.standard
    private let seasons = SeasonCalendar()
    private var watcher: DispatchSourceFileSystemObject?
    private var dailyTimer: Timer?
    /// Folders on the Desktop when watching started or last looked, by file identity, so a rename
    /// is not taken for a new folder.
    private var knownDesktop: [String: NSObject] = [:]

    private init() {
        let stored = defaults.dictionary(forKey: Key.dressed) as? [String: String] ?? [:]
        dressed = stored.compactMapValues(FolderStyle.init(rawValue:))
        autoDressDesktop = defaults.bool(forKey: Key.autoDress)
        autoStyle = defaults.string(forKey: Key.autoStyle).flatMap(FolderStyle.init(rawValue:)) ?? .snowy
        restoreAfterHolidays = defaults.object(forKey: Key.autoRestore) as? Bool ?? true
        restoreDate = defaults.object(forKey: Key.restoreDate) as? Date
            ?? SeasonCalendar().next(month: 1, day: 6, onOrAfter: Date())
    }

    /// Called once at launch: puts icons back if the date has passed, and starts the Desktop
    /// watcher if it is on. Nothing here touches the Desktop unless the user turned that on.
    func start() {
        checkRestoreDate()
        updateWatcher()
        dailyTimer?.invalidate()
        dailyTimer = Timer.scheduledTimer(withTimeInterval: 60 * 60, repeats: true) { [weak self] _ in
            self?.checkRestoreDate()
        }
    }

    // MARK: Dressing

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

    /// The folders directly inside the user's Desktop, Documents and Downloads.
    static var homeLocations: [URL] {
        [FileManager.SearchPathDirectory.desktopDirectory, .documentDirectory, .downloadsDirectory]
            .compactMap { FileManager.default.urls(for: $0, in: .userDomainMask).first }
    }

    /// Dresses every suitable folder directly inside Desktop, Documents and Downloads.
    /// Returns how many were dressed and how many could not be.
    func dressHomeFolders(style: FolderStyle) -> (done: Int, failed: Int) {
        let folders = FolderIcons.homeLocations.flatMap { FolderIcons.candidateFolders(in: $0) }
        let failed = dress(folders, style: style)
        return (folders.count - failed.count, failed.count)
    }

    /// Plain folders directly inside `directory`: no hidden folders, packages or apps, links, or
    /// code projects (a `.git` inside, where an extra icon file would show up as a change).
    static func candidateFolders(in directory: URL, limit: Int = 300) -> [URL] {
        let keys: [URLResourceKey] = [.isDirectoryKey, .isPackageKey, .isSymbolicLinkKey]
        guard let items = try? FileManager.default.contentsOfDirectory(
            at: directory, includingPropertiesForKeys: keys, options: [.skipsHiddenFiles]) else { return [] }
        let folders = items.filter { url in
            guard let values = try? url.resourceValues(forKeys: Set(keys)),
                  values.isDirectory == true, values.isPackage != true, values.isSymbolicLink != true else { return false }
            return !FileManager.default.fileExists(atPath: url.appendingPathComponent(".git").path)
        }
        return Array(folders.sorted { $0.path < $1.path }.prefix(limit))
    }

    // MARK: Restoring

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

    /// After the holidays, put everything back and move the date on a year, so next season starts
    /// clean without the user having to remember.
    private func checkRestoreDate(now: Date = Date()) {
        guard restoreAfterHolidays, now >= restoreDate else { return }
        if !dressed.isEmpty { restoreAll() }
        let nextYear = seasons.calendar.date(byAdding: .day, value: 1, to: restoreDate) ?? now
        let parts = seasons.calendar.dateComponents([.month, .day], from: restoreDate)
        restoreDate = seasons.next(month: parts.month ?? 1, day: parts.day ?? 6, onOrAfter: max(nextYear, now))
    }

    // MARK: Watching the Desktop

    private var desktopURL: URL? { FileManager.default.urls(for: .desktopDirectory, in: .userDomainMask).first }

    private func updateWatcher() {
        watcher?.cancel()
        watcher = nil
        guard autoDressDesktop, let desktop = desktopURL else { return }
        knownDesktop = identities(in: desktop)
        let descriptor = open(desktop.path, O_EVTONLY)
        guard descriptor >= 0 else { return }
        let source = DispatchSource.makeFileSystemObjectSource(fileDescriptor: descriptor, eventMask: [.write, .rename],
                                                               queue: .main)
        source.setEventHandler { [weak self] in
            // Finder creates "untitled folder" and renames it a moment later; let that settle.
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.6) { self?.desktopChanged() }
        }
        source.setCancelHandler { close(descriptor) }
        source.resume()
        watcher = source
    }

    private func identities(in directory: URL) -> [String: NSObject] {
        var result: [String: NSObject] = [:]
        for url in FolderIcons.candidateFolders(in: directory, limit: 1000) {
            if let id = (try? url.resourceValues(forKeys: [.fileResourceIdentifierKey]))?.fileResourceIdentifier as? NSObject {
                result[url.path] = id
            }
        }
        return result
    }

    private func desktopChanged() {
        guard autoDressDesktop, let desktop = desktopURL else { return }
        let now = identities(in: desktop)
        var fresh: [URL] = []
        for (path, id) in now where knownDesktop[path] == nil {
            if let old = knownDesktop.first(where: { $0.value.isEqual(id) && now[$0.key] == nil }) {
                // Renamed: the icon travels with the folder; keep the record in step.
                if let style = dressed.removeValue(forKey: old.key) { dressed[path] = style; save() }
            } else {
                fresh.append(URL(fileURLWithPath: path))
            }
        }
        knownDesktop = now
        if !fresh.isEmpty { dress(fresh, style: autoStyle) }
    }

    private func save() {
        defaults.set(dressed.mapValues(\.rawValue), forKey: Key.dressed)
    }
}
