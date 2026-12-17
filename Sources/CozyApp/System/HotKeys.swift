import AppKit
import Carbon.HIToolbox

/// Keyboard shortcuts that work from any app: Control-Option-Command plus a letter.
/// Registered with `RegisterEventHotKey`, which hears only these exact key combinations, so no
/// Accessibility or Input Monitoring permission is needed and no other keystroke is ever seen.
enum Shortcut: UInt32, CaseIterable {
    case santa = 1, fox, drive, plough, lights, snowman, gingerbread, fight, music, snow, focus

    /// Shown before every key.
    static let modifiersSymbol = "⌃⌥⌘"

    var key: String {
        switch self {
        case .santa: return "S"
        case .fox: return "F"
        case .drive: return "D"
        case .plough: return "P"
        case .lights: return "L"
        case .snowman: return "B"
        case .gingerbread: return "G"
        case .fight: return "T"
        case .music: return "M"
        case .snow: return "X"
        case .focus: return "O"
        }
    }

    var keyCode: Int {
        switch self {
        case .santa: return kVK_ANSI_S
        case .fox: return kVK_ANSI_F
        case .drive: return kVK_ANSI_D
        case .plough: return kVK_ANSI_P
        case .lights: return kVK_ANSI_L
        case .snowman: return kVK_ANSI_B
        case .gingerbread: return kVK_ANSI_G
        case .fight: return kVK_ANSI_T
        case .music: return kVK_ANSI_M
        case .snow: return kVK_ANSI_X
        case .focus: return kVK_ANSI_O
        }
    }

    var title: String {
        switch self {
        case .santa: return "Call Santa down his rope"
        case .fox: return "Send the fox for a scarf"
        case .drive: return "Drive the plough (again to park)"
        case .plough: return "Plough the bottom of the screen"
        case .lights: return "Lights on or off"
        case .snowman: return "Build a snowman"
        case .gingerbread: return "Send the gingerbread man"
        case .fight: return "Snowball fight"
        case .music: return "Christmas music on or off"
        case .snow: return "Snow on or off"
        case .focus: return "Focus timer on or off"
        }
    }

    /// "⌃⌥⌘S"
    var label: String { Shortcut.modifiersSymbol + key }
}

final class HotKeys {
    static let shared = HotKeys()

    var onShortcut: ((Shortcut) -> Void)?
    /// Shortcuts another app already holds; they are left to that app.
    private(set) var unavailable: Set<Shortcut> = []

    private var refs: [EventHotKeyRef] = []
    private var handler: EventHandlerRef?
    private static let signature: OSType = 0x534B_5944 // 'SKYD'

    func setEnabled(_ enabled: Bool) {
        if enabled, refs.isEmpty { register() } else if !enabled, !refs.isEmpty { unregister() }
    }

    private func register() {
        installHandler()
        unavailable = []
        let modifiers = UInt32(controlKey | optionKey | cmdKey)
        for shortcut in Shortcut.allCases {
            var ref: EventHotKeyRef?
            let id = EventHotKeyID(signature: HotKeys.signature, id: shortcut.rawValue)
            let status = RegisterEventHotKey(UInt32(shortcut.keyCode), modifiers, id, GetApplicationEventTarget(), 0, &ref)
            if status == noErr, let ref {
                refs.append(ref)
            } else {
                unavailable.insert(shortcut)
                NSLog("SkyDrift: \(shortcut.label) is taken by another app (\(status))")
            }
        }
    }

    private func unregister() {
        for ref in refs { UnregisterEventHotKey(ref) }
        refs = []
    }

    private func installHandler() {
        guard handler == nil else { return }
        var spec = EventTypeSpec(eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
        InstallEventHandler(GetApplicationEventTarget(), { _, event, _ -> OSStatus in
            var id = EventHotKeyID()
            let status = GetEventParameter(event, EventParamName(kEventParamDirectObject), EventParamType(typeEventHotKeyID),
                                           nil, MemoryLayout<EventHotKeyID>.size, nil, &id)
            guard status == noErr, id.signature == HotKeys.signature, let shortcut = Shortcut(rawValue: id.id) else {
                return OSStatus(eventNotHandledErr)
            }
            DispatchQueue.main.async { HotKeys.shared.onShortcut?(shortcut) }
            return noErr
        }, 1, &spec, nil, &handler)
    }
}
