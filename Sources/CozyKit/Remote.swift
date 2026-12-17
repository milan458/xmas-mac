import Foundation

/// Something another app asks SkyDrift to do: a skydrift:// link (Shortcuts' Open URL, Raycast,
/// Alfred, a script) or a Shortcuts action. The app turns each into a setting or a toy.
public enum RemoteCommand: Equatable, Sendable {
    /// Snow on, off, or toggled (nil).
    case snow(Bool?)
    /// "snow", "rain", "live" or "seasons".
    case weather(String)
    /// The snowfall slider, 0...1.
    case intensity(Double)
    case toy(Toy)
    /// The focus timer on, off, or toggled (nil).
    case focus(Bool?)
    /// Open SkyDrift's window, at a page if one is named ("home", "toys", "scenes"...).
    case open(String?)
    /// A weather preset by id (WeatherPreset.all).
    case preset(String)

    public enum Toy: String, CaseIterable, Sendable {
        case santa, plough, bury, digout = "dig-out", fox, snowman, gingerbread, fight, frost, clear
    }

    public static let scheme = "skydrift"
    public static let weathers = ["snow", "rain", "live", "seasons"]

    /// The slider's named steps, as the panel names them.
    public static let intensities: [(name: String, value: Double)] = [
        ("light", 0.15), ("steady", 0.4), ("heavy", 0.7), ("blizzard", 1.0), ("whiteout", 1.5),
    ]

    /// skydrift://snow/on, skydrift://weather/rain, skydrift://intensity/heavy or /0.5,
    /// skydrift://toy/santa (or just skydrift://santa), skydrift://focus/start, skydrift://open/toys.
    public static func parse(_ url: URL) -> RemoteCommand? {
        guard url.scheme?.lowercased() == scheme else { return nil }
        var parts = [url.host ?? ""] + url.path.split(separator: "/").map(String.init)
        parts = parts.map { $0.lowercased() }.filter { !$0.isEmpty }
        guard let head = parts.first else { return .open(nil) }
        let arg = parts.count > 1 ? parts[1] : nil
        switch head {
        case "snow":
            guard let state = onOff(arg) else { return nil }
            return .snow(state)
        case "weather":
            guard let arg, weathers.contains(arg) else { return nil }
            return .weather(arg)
        case "intensity":
            guard let arg else { return nil }
            if let named = intensities.first(where: { $0.name == arg }) { return .intensity(named.value) }
            guard let value = Double(arg), value.isFinite else { return nil }
            // 0...1.5, or a percentage (100 is Blizzard).
            let max = SnowPreset.maxIntensity
            return .intensity(min(max, Swift.max(0, value > max ? value / 100 : value)))
        case "focus":
            guard let state = onOff(arg) else { return nil }
            return .focus(state)
        case "open":
            return .open(arg)
        case "preset":
            guard let arg, WeatherPreset.named(arg) != nil else { return nil }
            return .preset(arg)
        case "toy":
            guard let arg, let toy = Toy(rawValue: arg) else { return nil }
            return .toy(toy)
        default:
            if let toy = Toy(rawValue: head) { return .toy(toy) }
            return nil
        }
    }

    /// nil (no word, or "toggle") means toggle; .some(nil) is returned for that. Unknown words fail.
    private static func onOff(_ word: String?) -> Bool?? {
        switch word {
        case nil, "toggle": return .some(nil)
        case "on", "start", "true", "1": return .some(true)
        case "off", "stop", "false", "0": return .some(false)
        default: return nil
        }
    }

    /// The link that does this, for the help text and Copy Link buttons.
    public var url: URL {
        func state(_ value: Bool?) -> String { value.map { $0 ? "on" : "off" } ?? "toggle" }
        let path: String
        switch self {
        case .snow(let value): path = "snow/" + state(value)
        case .weather(let name): path = "weather/" + name
        case .intensity(let value):
            path = "intensity/" + (Self.intensities.first { $0.value == value }?.name ?? String(Int((value * 100).rounded())))
        case .toy(let toy): path = "toy/" + toy.rawValue
        case .focus(let value): path = "focus/" + (value.map { $0 ? "start" : "stop" } ?? "toggle")
        case .open(let page): path = "open" + (page.map { "/" + $0 } ?? "")
        case .preset(let id): path = "preset/" + id
        }
        return URL(string: "\(Self.scheme)://\(path)")!
    }
}

/// The letters and digits a Control-Option-Command shortcut can use, with their ANSI key codes
/// (the kVK_ANSI_ constants, which are the same on every Mac keyboard layout's physical keys).
public enum HotKeyLetters {
    public static let keyCodes: [String: Int] = [
        "A": 0, "S": 1, "D": 2, "F": 3, "H": 4, "G": 5, "Z": 6, "X": 7, "C": 8, "V": 9,
        "B": 11, "Q": 12, "W": 13, "E": 14, "R": 15, "Y": 16, "T": 17,
        "1": 18, "2": 19, "3": 20, "4": 21, "6": 22, "5": 23, "9": 25, "7": 26, "8": 28, "0": 29,
        "O": 31, "U": 32, "I": 34, "P": 35, "L": 37, "J": 38, "K": 40, "N": 45, "M": 46,
    ]

    /// A to Z, then 0 to 9.
    public static let all: [String] = keyCodes.keys.sorted { a, b in
        let aDigit = a.first!.isNumber, bDigit = b.first!.isNumber
        return aDigit == bDigit ? a < b : !aDigit
    }

    /// The keys after the user's changes: a chosen letter wins; a default letter someone else
    /// chose is dropped (that shortcut is off until given another). An empty string turns one off.
    public static func resolve(defaults: [String: String], chosen: [String: String]) -> [String: String] {
        var result: [String: String] = [:]
        let taken = Set(chosen.values.filter { !$0.isEmpty })
        for (name, letter) in defaults {
            if let mine = chosen[name] {
                if !mine.isEmpty, keyCodes[mine] != nil { result[name] = mine }
            } else if !taken.contains(letter) {
                result[name] = letter
            }
        }
        return result
    }
}
