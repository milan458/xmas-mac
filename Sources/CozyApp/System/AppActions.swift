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

/// The panel calls `perform`; the overlay manager handles it and reports which actions are
/// still going (the plough driving, the screen buried or frosted), so their buttons stay lit.
final class AppActions: ObservableObject {
    static let shared = AppActions()
    var handler: ((AppAction) -> Void)?
    @Published var running: Set<AppAction> = []

    func perform(_ action: AppAction) {
        handler?(action)
    }
}
