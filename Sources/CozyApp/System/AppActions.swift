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
    /// Settings > Holidays: see the New Year fireworks, the Christmas Day Santa or the wake puff now.
    case previewNewYear
    case previewChristmas
    case previewNotchPuff
    /// Winter toys: the plough follows the pointer; the gingerbread man runs along the drift; two
    /// snowmen have a snowball fight.
    case drivePlough
    case gingerbread
    case snowballFight
    /// Settings > Toys: the icicles that grow while you are away, now.
    case previewIcicles
    /// Santa comes down a rope from the menu bar with a present.
    case callSanta
    /// The fox comes for a snowman's scarf now.
    case sendFox
    /// The Fox page: throw the companion a snowball, have him roll over, nap, wake, or come back
    /// to the bottom of the main screen.
    case foxBall
    case foxRoll
    case foxNap
    case foxWake
    case foxFind
    /// The tree's visitors: the yeti (breaks the snowmen, chops the tree down) and the raccoon (makes
    /// off with the tree until two snowmen see him off).
    case yeti
    case treeThief
    /// Ornaments: open or close the decorations toolbar (drag them from it), hang one of each on the
    /// tree, or put them all away.
    case decorations
    case decorateTree
    case clearOrnaments
    /// Snowmen: take everything off them, or dress them all as Settings > Toys picks.
    case undressSnowmen
    case dressSnowmen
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
