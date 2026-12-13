import Foundation

/// One-off things the panel asks for, as opposed to settings that stay on.
enum AppAction {
    case snowball
    case snowman
    case clearSnowballs
    case plough
    case bury
    case frost
    case clearSnow
}

/// The panel calls `perform`; the overlay manager handles it.
final class AppActions {
    static let shared = AppActions()
    var handler: ((AppAction) -> Void)?

    func perform(_ action: AppAction) {
        handler?(action)
    }
}
