// Twin of Sources/CozyKit/FoxSkin.swift

namespace CozyKit;

/// The fox companion's coats (docs/COMPANION.md): his own orange one, and eight colours from the owner's
/// sheets, each with one more tail than the last, up to nine. Each coat is a recoloured copy of the same
/// atlas (`fox_atlas_<id>.png`), so the rig fits them all.
public enum FoxSkin
{
    ember, gold, scarlet, sky, leaf, plum, coral, teal, frost,
}

public static class FoxSkinExtensions
{
    private static readonly FoxSkin[] cases =
    [
        FoxSkin.ember, FoxSkin.gold, FoxSkin.scarlet, FoxSkin.sky, FoxSkin.leaf,
        FoxSkin.plum, FoxSkin.coral, FoxSkin.teal, FoxSkin.frost,
    ];

    /// The skin with this raw value, or null.
    public static FoxSkin? from(string raw)
    {
        foreach (var s in cases) if (s.rawValue == raw) return s;
        return null;
    }

    extension(FoxSkin)
    {
        public static IReadOnlyList<FoxSkin> allCases => cases;
    }

    extension(FoxSkin s)
    {
        public string rawValue => s switch
        {
            FoxSkin.ember => "ember",
            FoxSkin.gold => "gold",
            FoxSkin.scarlet => "scarlet",
            FoxSkin.sky => "sky",
            FoxSkin.leaf => "leaf",
            FoxSkin.plum => "plum",
            FoxSkin.coral => "coral",
            FoxSkin.teal => "teal",
            FoxSkin.frost => "frost",
            _ => throw new ArgumentOutOfRangeException(nameof(s)),
        };

        public string id => s.rawValue;

        public string title => s switch
        {
            FoxSkin.ember => "Ember",
            FoxSkin.gold => "Gold",
            FoxSkin.scarlet => "Scarlet",
            FoxSkin.sky => "Sky",
            FoxSkin.leaf => "Leaf",
            FoxSkin.plum => "Plum",
            FoxSkin.coral => "Coral",
            FoxSkin.teal => "Lagoon",
            FoxSkin.frost => "Frost",
            _ => throw new ArgumentOutOfRangeException(nameof(s)),
        };

        /// One to nine.
        public int tails => Array.IndexOf(cases, s) + 1;

        /// The texture the rig's pieces come from.
        public string atlas => s == FoxSkin.ember ? "fox_atlas" : $"fox_atlas_{s.rawValue}";

        /// The picture for the Fox page.
        public string picture => s == FoxSkin.ember ? "fox_companion" : $"fox_skin_{s.rawValue}";
    }
}
