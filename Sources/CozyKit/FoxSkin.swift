/// The fox companion's coats (docs/COMPANION.md): his own orange one, and eight colours from the owner's
/// sheets, each with one more tail than the last, up to nine. Each coat is a recoloured copy of the same
/// atlas (`fox_atlas_<id>.png`), so the rig fits them all.
public enum FoxSkin: String, CaseIterable, Identifiable, Sendable {
    case ember, gold, scarlet, sky, leaf, plum, coral, teal, frost

    public var id: String { rawValue }

    public var title: String {
        switch self {
        case .ember: return "Ember"
        case .gold: return "Gold"
        case .scarlet: return "Scarlet"
        case .sky: return "Sky"
        case .leaf: return "Leaf"
        case .plum: return "Plum"
        case .coral: return "Coral"
        case .teal: return "Lagoon"
        case .frost: return "Frost"
        }
    }

    /// One to nine.
    public var tails: Int { FoxSkin.allCases.firstIndex(of: self)! + 1 }

    /// The texture the rig's pieces come from.
    public var atlas: String { self == .ember ? "fox_atlas" : "fox_atlas_\(rawValue)" }

    /// The picture for the Fox page.
    public var picture: String { self == .ember ? "fox_companion" : "fox_skin_\(rawValue)" }
}
