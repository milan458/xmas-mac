// Twin of Sources/CozyKit/SnowmanWardrobe.swift

namespace CozyKit;

/// Something a snowman can wear or hold, from the decorations toolbar's Snowmen page: hats, glasses,
/// scarves, a bow tie, a sprig of holly, and things for his right hand. Each goes in one slot, so a new
/// hat replaces the old one.
public enum Wear
{
    beanie, stripyHat, santaHat, topHat, earmuffs, crown,
    sunglasses, spectacles,
    scarfRed, scarfGreen, scarfBlue, scarfGold, scarfPurple, bowTie,
    holly,
    broom, cocoa, robin, candyCane, lantern, shovel,
}

/// Swift's `Wear.Slot` (a C# enum can't hold a nested type).
public enum WearSlot
{
    head, face, neck, chest, hand,
}

/// Swift's `Wear.Fit`: how a piece sits on the snowman: on his head ball or his middle one, at `anchor`
/// (in that ball's radii from its centre), `size` radii wide (or high, `byHeight`), its centre moved by
/// `shift` of its own size, turned by `rotation` (radians, as the sprites take it).
public record struct WearFit(WearFit.Ball ball, Double2 anchor, double size, bool byHeight = false,
                             Double2 shift = default, double rotation = 0.0)
{
    public enum Ball { head, middle }
}

public static class WearSlotExtensions
{
    private static readonly WearSlot[] cases = [WearSlot.head, WearSlot.face, WearSlot.neck, WearSlot.chest, WearSlot.hand];

    public static WearSlot? from(string raw)
    {
        foreach (var s in cases) if (s.rawValue == raw) return s;
        return null;
    }

    extension(WearSlot)
    {
        public static IReadOnlyList<WearSlot> allCases => cases;
    }

    extension(WearSlot s)
    {
        public string rawValue => s.ToString();
    }
}

public static class WearExtensions
{
    private static readonly Wear[] cases = Enum.GetValues<Wear>();

    /// The piece with this raw value, or null.
    public static Wear? from(string raw)
    {
        foreach (var w in cases) if (w.rawValue == raw) return w;
        return null;
    }

    extension(Wear)
    {
        public static IReadOnlyList<Wear> allCases => cases;

        /// The end of his right stick arm, on the middle ball (as `ToySprites` draws the arm).
        public static Double2 hand => new(2.1, 1.0);

        /// Swift's `Wear(scarf:)`: the scarf Settings > Toys picks for every snowman, as something to wear.
        public static Wear? fromScarf(SnowmanScarf scarf) => scarf switch
        {
            SnowmanScarf.red => Wear.scarfRed,
            SnowmanScarf.green => Wear.scarfGreen,
            SnowmanScarf.blue => Wear.scarfBlue,
            SnowmanScarf.gold => Wear.scarfGold,
            SnowmanScarf.purple => Wear.scarfPurple,
            _ => null,
        };

        /// Swift's `Wear(holding:)`.
        public static Wear? fromHolding(SnowmanHolding holding) => holding switch
        {
            SnowmanHolding.broom => Wear.broom,
            SnowmanHolding.cocoa => Wear.cocoa,
            SnowmanHolding.robin => Wear.robin,
            _ => null,
        };
    }

    extension(Wear w)
    {
        // The Swift raw values are the case names.
        public string rawValue => w.ToString();

        public WearSlot slot => w switch
        {
            Wear.beanie or Wear.stripyHat or Wear.santaHat or Wear.topHat or Wear.earmuffs or Wear.crown => WearSlot.head,
            Wear.sunglasses or Wear.spectacles => WearSlot.face,
            Wear.scarfRed or Wear.scarfGreen or Wear.scarfBlue or Wear.scarfGold or Wear.scarfPurple or Wear.bowTie => WearSlot.neck,
            Wear.holly => WearSlot.chest,
            _ => WearSlot.hand,
        };

        /// The picture's name in the bundle.
        public string file => w switch
        {
            Wear.beanie => "hat",
            Wear.stripyHat => "wear_stripyhat",
            Wear.santaHat => "wear_santahat",
            Wear.topHat => "wear_tophat",
            Wear.earmuffs => "wear_earmuffs",
            Wear.crown => "wear_crown",
            Wear.sunglasses => "wear_sunglasses",
            Wear.spectacles => "wear_spectacles",
            Wear.scarfRed => "scarf",
            Wear.scarfGreen => "scarf_green",
            Wear.scarfBlue => "scarf_blue",
            Wear.scarfGold => "scarf_gold",
            Wear.scarfPurple => "scarf_purple",
            Wear.bowTie => "wear_bowtie",
            Wear.holly => "wear_holly",
            Wear.broom => "broom",
            Wear.cocoa => "advent_cocoa",
            Wear.robin => "advent_robin",
            Wear.candyCane => "wear_candycane",
            Wear.lantern => "wear_lantern",
            _ => "wear_shovel",
        };

        public string title => w switch
        {
            Wear.beanie => "Green bobble hat",
            Wear.stripyHat => "Striped bobble hat",
            Wear.santaHat => "Santa hat",
            Wear.topHat => "Top hat",
            Wear.earmuffs => "Earmuffs",
            Wear.crown => "Crown",
            Wear.sunglasses => "Sunglasses",
            Wear.spectacles => "Spectacles",
            Wear.scarfRed => "Red scarf",
            Wear.scarfGreen => "Green scarf",
            Wear.scarfBlue => "Blue scarf",
            Wear.scarfGold => "Gold scarf",
            Wear.scarfPurple => "Purple scarf",
            Wear.bowTie => "Bow tie",
            Wear.holly => "Holly",
            Wear.broom => "Broom",
            Wear.cocoa => "Cocoa",
            Wear.robin => "Robin",
            Wear.candyCane => "Candy cane",
            Wear.lantern => "Lantern",
            _ => "Shovel",
        };

        public bool isScarf => w.slot == WearSlot.neck && w != Wear.bowTie;

        public WearFit fit => w switch
        {
            Wear.beanie => new(WearFit.Ball.head, new(0.06, 0.5), 1.55, shift: new(0, 0.5), rotation: -0.14),
            Wear.stripyHat => new(WearFit.Ball.head, new(0.06, 0.48), 1.6, shift: new(0, 0.5), rotation: -0.12),
            Wear.santaHat => new(WearFit.Ball.head, new(0.18, 0.5), 2.0, shift: new(0, 0.42), rotation: -0.1),
            Wear.topHat => new(WearFit.Ball.head, new(0.04, 0.62), 1.65, shift: new(0, 0.5), rotation: -0.12),
            Wear.earmuffs => new(WearFit.Ball.head, new(0, 1.12), 2.3, shift: new(0, -0.5)),
            Wear.crown => new(WearFit.Ball.head, new(0.04, 0.78), 1.35, shift: new(0, 0.5), rotation: -0.1),
            Wear.sunglasses => new(WearFit.Ball.head, new(0, 0.24), 1.35),
            Wear.spectacles => new(WearFit.Ball.head, new(0, 0.24), 1.4),
            Wear.scarfRed or Wear.scarfGreen or Wear.scarfBlue or Wear.scarfGold or Wear.scarfPurple
                => new(WearFit.Ball.head, new(-0.05, -0.92), 2.3, shift: new(0, -0.12)),
            Wear.bowTie => new(WearFit.Ball.head, new(0, -1.0), 0.95),
            Wear.holly => new(WearFit.Ball.middle, new(-0.45, 0.35), 0.7, rotation: 0.2),
            Wear.broom => new(WearFit.Ball.middle, Wear.hand + new Double2(0.1, 0), 2.8, byHeight: true,
                              shift: new(0, -0.12), rotation: -0.22),
            Wear.cocoa => new(WearFit.Ball.middle, Wear.hand, 0.85, byHeight: true, shift: new(0, 0.35)),
            Wear.robin => new(WearFit.Ball.middle, Wear.hand + new Double2(-0.05, 0), 0.8, byHeight: true,
                              shift: new(0, 0.42)),
            Wear.candyCane => new(WearFit.Ball.middle, Wear.hand, 2.4, byHeight: true, shift: new(-0.1, -0.28),
                                  rotation: -0.08),
            Wear.lantern => new(WearFit.Ball.middle, Wear.hand, 1.1, byHeight: true, shift: new(0, -0.45)),
            _ => new(WearFit.Ball.middle, Wear.hand, 2.3, byHeight: true, shift: new(-0.12, -0.25)),
        };

        /// Where it is drawn on a snowman whose head and middle balls are given (centre and radius), for a
        /// picture `aspect` wide per high. `appear` grows it in as the snowman is finished.
        public WearFrame frame((Double2 centre, double radius) head, (Double2 centre, double radius) middle,
                               double aspect, double appear = 1)
        {
            var fit = w.fit;
            var ball = fit.ball == WearFit.Ball.head ? head : middle;
            var r = ball.radius;
            var size = fit.byHeight
                ? new Double2(fit.size * r * aspect, fit.size * r) * appear
                : new Double2(fit.size * r, fit.size * r / Math.Max(aspect, 0.01)) * appear;
            var centre = ball.centre + fit.anchor * r + fit.shift * size;
            return new WearFrame(w, centre, size, fit.rotation);
        }
    }
}

/// One piece as drawn: its middle (global, y up), size and turn.
public record struct WearFrame(Wear wear, Double2 centre, Double2 size, double rotation)
{
    /// True if `point` is on it (the middle 80% of its picture, turned with it).
    public bool contains(Double2 point)
    {
        var d = point - centre;
        // Undo the turn (sprites turn anticlockwise for a positive rotation).
        double c = Math.Cos(rotation), s = Math.Sin(rotation);
        var local = new Double2(d.x * c + d.y * s, -d.x * s + d.y * c);
        return Math.Abs(local.x) <= size.x * 0.4 && Math.Abs(local.y) <= size.y * 0.4;
    }
}

/// What each snowman is wearing, by the id of his bottom ball. A snowman nobody has dressed by hand
/// wears what Settings > Toys picks for every snowman (`defaults`), and follows it when it changes;
/// once something is put on him or taken off, he keeps his own outfit.
public sealed class SnowmanWardrobe
{
    /// Swift's `[Wear.Slot: Wear]`: the indexer reads nil for an empty slot, and storing nil empties it.
    public sealed class Outfit : Dictionary<WearSlot, Wear>
    {
        public Outfit() { }
        public Outfit(IDictionary<WearSlot, Wear> other) : base(other) { }

        public new Wear? this[WearSlot slot]
        {
            get => TryGetValue(slot, out var w) ? w : null;
            set { if (value is Wear w) base[slot] = w; else Remove(slot); }
        }
    }

    private Dictionary<int, Outfit> store = new();
    public IReadOnlyDictionary<int, Outfit> outfits => store;

    private Outfit defaultOutfit;
    /// What Settings > Toys gives every snowman. Kept as a copy, as a Swift value would be.
    public Outfit defaults
    {
        get => defaultOutfit;
        set => defaultOutfit = new Outfit(value);
    }

    public SnowmanWardrobe(Outfit? defaults = null) { defaultOutfit = new Outfit(defaults ?? new Outfit()); }

    /// Swift's value copy.
    public SnowmanWardrobe copy()
    {
        var c = new SnowmanWardrobe(defaultOutfit);
        foreach (var (id, outfit) in store) c.store[id] = new Outfit(outfit);
        return c;
    }

    /// Swift's static `defaults(hat:scarf:holding:)`: the outfit Settings > Toys gives every snowman.
    /// Renamed because C# can't share the name with the `defaults` property.
    public static Outfit defaultsFor(bool hat, SnowmanScarf scarf, SnowmanHolding holding)
    {
        var outfit = new Outfit();
        if (hat) outfit[WearSlot.head] = Wear.beanie;
        if (Wear.fromScarf(scarf) is Wear s) outfit[WearSlot.neck] = s;
        if (Wear.fromHolding(holding) is Wear held) outfit[WearSlot.hand] = held;
        return outfit;
    }

    /// A copy, as Swift returns a value.
    public Outfit outfit(int of) => new(store.TryGetValue(of, out var o) ? o : defaultOutfit);

    /// Puts it on him; returns what it replaced.
    public Wear? put(Wear wear, int on)
    {
        var outfit = this.outfit(on);
        var old = outfit[wear.slot];
        outfit[wear.slot] = wear;
        store[on] = outfit;
        return old == wear ? null : old;
    }

    /// Takes off whatever he wears in `slot`.
    public Wear? take(WearSlot slot, int from)
    {
        var outfit = this.outfit(from);
        var old = outfit[slot];
        outfit.Remove(slot);
        store[from] = outfit;
        return old;
    }

    /// Takes everything off these snowmen.
    public void undress(IEnumerable<int> snowmen)
    {
        foreach (var id in snowmen) store[id] = new Outfit();
    }

    /// Back to what Settings picks, for every snowman.
    public void reset() => store = new();

    /// Forgets snowmen that are no longer standing (broken up, or pulled apart).
    public void keep(IReadOnlySet<int> only)
    {
        store = store.Where(e => only.Contains(e.Key)).ToDictionary(e => e.Key, e => e.Value);
    }

    public override bool Equals(object? obj)
    {
        if (obj is not SnowmanWardrobe o) return false;
        static bool same(Outfit a, Outfit b) => a.Count == b.Count && a.All(e => b.TryGetValue(e.Key, out var v) && v == e.Value);
        return same(defaultOutfit, o.defaultOutfit) && store.Count == o.store.Count
            && store.All(e => o.store.TryGetValue(e.Key, out var other) && same(e.Value, other));
    }

    public override int GetHashCode() => HashCode.Combine(store.Count, defaultOutfit.Count);
}
