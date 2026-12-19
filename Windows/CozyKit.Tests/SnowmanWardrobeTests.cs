// Twin of Tests/CozyKitTests/SnowmanWardrobeTests.swift

using Outfit = CozyKit.SnowmanWardrobe.Outfit;

namespace CozyKit.Tests;

public class SnowmanWardrobeTests
{
    [Fact]
    public void testASnowmanNobodyDressedFollowsSettings()
    {
        var wardrobe = new SnowmanWardrobe(SnowmanWardrobe.defaultsFor(hat: true, scarf: SnowmanScarf.blue, holding: SnowmanHolding.broom));
        XCTAssertEqual(wardrobe.outfit(7), new Outfit { [WearSlot.head] = Wear.beanie, [WearSlot.neck] = Wear.scarfBlue, [WearSlot.hand] = Wear.broom });
        wardrobe.defaults = SnowmanWardrobe.defaultsFor(hat: false, scarf: SnowmanScarf.none, holding: SnowmanHolding.nothing);
        XCTAssertEqual(wardrobe.outfit(7), new Outfit(), "Settings changed: so does he");
    }

    [Fact]
    public void testPuttingSomethingOnReplacesWhatIsInItsSlotAndHeKeepsHisOwnOutfit()
    {
        var wardrobe = new SnowmanWardrobe(SnowmanWardrobe.defaultsFor(hat: true, scarf: SnowmanScarf.red, holding: SnowmanHolding.nothing));
        XCTAssertEqual(wardrobe.put(Wear.topHat, on: 3), Wear.beanie, "the top hat replaces the bobble hat");
        XCTAssertNil(wardrobe.put(Wear.lantern, on: 3), "nothing was in his hand");
        XCTAssertEqual(wardrobe.put(Wear.bowTie, on: 3), Wear.scarfRed, "a bow tie goes where the scarf was");
        XCTAssertEqual(wardrobe.outfit(3), new Outfit { [WearSlot.head] = Wear.topHat, [WearSlot.neck] = Wear.bowTie, [WearSlot.hand] = Wear.lantern });
        XCTAssertEqual(wardrobe.outfit(4), new Outfit { [WearSlot.head] = Wear.beanie, [WearSlot.neck] = Wear.scarfRed }, "others still wear the defaults");
        // Settings changing no longer touches him.
        wardrobe.defaults = new Outfit();
        XCTAssertEqual(wardrobe.outfit(3)[WearSlot.head], Wear.topHat);
        XCTAssertEqual(wardrobe.take(WearSlot.head, from: 3), Wear.topHat);
        XCTAssertNil(wardrobe.outfit(3)[WearSlot.head]);
        wardrobe.keep(only: new HashSet<int>());
        XCTAssertEqual(wardrobe.outfit(3), new Outfit(), "gone with him: back to the defaults (none now)");
    }

    [Fact]
    public void testUndressingTakesEverythingOff()
    {
        var wardrobe = new SnowmanWardrobe(SnowmanWardrobe.defaultsFor(hat: true, scarf: SnowmanScarf.gold, holding: SnowmanHolding.cocoa));
        wardrobe.undress([1, 2]);
        XCTAssertEqual(wardrobe.outfit(1), new Outfit());
        XCTAssertEqual(wardrobe.outfit(9).Count, 3);
        wardrobe.reset();
        XCTAssertEqual(wardrobe.outfit(1).Count, 3);
    }

    [Fact]
    public void testPiecesSitWhereTheSnowmanHasThem()
    {
        var head = (centre: new Double2(500, 300), radius: 20.0);
        var middle = (centre: new Double2(500, 250), radius: 30.0);
        var hat = Wear.topHat.frame(head, middle, aspect: 256.0 / 183);
        XCTAssertGreaterThan(hat.centre.y - hat.size.y / 2, head.centre.y, "a hat sits above his eyes");
        var glasses = Wear.spectacles.frame(head, middle, aspect: 256.0 / 91);
        XCTAssertEqual(glasses.centre.y, head.centre.y + 0.24 * 20, accuracy: 0.001, "level with his eyes");
        XCTAssertEqual(glasses.size.x, 1.4 * 20, accuracy: 0.001);
        var lantern = Wear.lantern.frame(head, middle, aspect: 141.0 / 256);
        XCTAssertGreaterThan(lantern.centre.x, middle.centre.x + 50, "out in his right hand");
        XCTAssertLessThan(lantern.centre.y, middle.centre.y + Wear.hand.y * 30, "hanging below it");
        XCTAssertTrue(hat.contains(hat.centre));
        XCTAssertFalse(hat.contains(hat.centre + new Double2(hat.size.x, 0)));
        // Every piece in one slot; every slot used.
        XCTAssertEqual(Wear.allCases.Select(w => w.slot).ToHashSet(), WearSlot.allCases.ToHashSet());
    }

    [Fact]
    public void testATurnedPieceIsHitAlongItsTurn()
    {
        // A long thin piece turned a quarter (anticlockwise): it now stands upright.
        var frame = new WearFrame(Wear.broom, Double2.zero, new Double2(100, 10), rotation: Math.PI / 2);
        XCTAssertTrue(frame.contains(new Double2(0, 35)));
        XCTAssertFalse(frame.contains(new Double2(35, 0)));
    }
}
