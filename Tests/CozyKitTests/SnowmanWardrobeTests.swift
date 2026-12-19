import XCTest
@testable import CozyKit

final class SnowmanWardrobeTests: XCTestCase {
    func testASnowmanNobodyDressedFollowsSettings() {
        var wardrobe = SnowmanWardrobe(defaults: SnowmanWardrobe.defaults(hat: true, scarf: .blue, holding: .broom))
        XCTAssertEqual(wardrobe.outfit(of: 7), [.head: .beanie, .neck: .scarfBlue, .hand: .broom])
        wardrobe.defaults = SnowmanWardrobe.defaults(hat: false, scarf: .none, holding: .nothing)
        XCTAssertEqual(wardrobe.outfit(of: 7), [:], "Settings changed: so does he")
    }

    func testPuttingSomethingOnReplacesWhatIsInItsSlotAndHeKeepsHisOwnOutfit() {
        var wardrobe = SnowmanWardrobe(defaults: SnowmanWardrobe.defaults(hat: true, scarf: .red, holding: .nothing))
        XCTAssertEqual(wardrobe.put(.topHat, on: 3), .beanie, "the top hat replaces the bobble hat")
        XCTAssertNil(wardrobe.put(.lantern, on: 3), "nothing was in his hand")
        XCTAssertEqual(wardrobe.put(.bowTie, on: 3), .scarfRed, "a bow tie goes where the scarf was")
        XCTAssertEqual(wardrobe.outfit(of: 3), [.head: .topHat, .neck: .bowTie, .hand: .lantern])
        XCTAssertEqual(wardrobe.outfit(of: 4), [.head: .beanie, .neck: .scarfRed], "others still wear the defaults")
        // Settings changing no longer touches him.
        wardrobe.defaults = [:]
        XCTAssertEqual(wardrobe.outfit(of: 3)[.head], .topHat)
        XCTAssertEqual(wardrobe.take(.head, from: 3), .topHat)
        XCTAssertNil(wardrobe.outfit(of: 3)[.head])
        wardrobe.keep(only: [])
        XCTAssertEqual(wardrobe.outfit(of: 3), [:], "gone with him: back to the defaults (none now)")
    }

    func testUndressingTakesEverythingOff() {
        var wardrobe = SnowmanWardrobe(defaults: SnowmanWardrobe.defaults(hat: true, scarf: .gold, holding: .cocoa))
        wardrobe.undress([1, 2])
        XCTAssertEqual(wardrobe.outfit(of: 1), [:])
        XCTAssertEqual(wardrobe.outfit(of: 9).count, 3)
        wardrobe.reset()
        XCTAssertEqual(wardrobe.outfit(of: 1).count, 3)
    }

    func testPiecesSitWhereTheSnowmanHasThem() {
        let head = (centre: SIMD2<Double>(500, 300), radius: 20.0)
        let middle = (centre: SIMD2<Double>(500, 250), radius: 30.0)
        let hat = Wear.topHat.frame(head: head, middle: middle, aspect: 256.0 / 183)
        XCTAssertGreaterThan(hat.centre.y - hat.size.y / 2, head.centre.y, "a hat sits above his eyes")
        let glasses = Wear.spectacles.frame(head: head, middle: middle, aspect: 256.0 / 91)
        XCTAssertEqual(glasses.centre.y, head.centre.y + 0.24 * 20, accuracy: 0.001, "level with his eyes")
        XCTAssertEqual(glasses.size.x, 1.4 * 20, accuracy: 0.001)
        let lantern = Wear.lantern.frame(head: head, middle: middle, aspect: 141.0 / 256)
        XCTAssertGreaterThan(lantern.centre.x, middle.centre.x + 50, "out in his right hand")
        XCTAssertLessThan(lantern.centre.y, middle.centre.y + Wear.hand.y * 30, "hanging below it")
        XCTAssertTrue(hat.contains(hat.centre))
        XCTAssertFalse(hat.contains(hat.centre + SIMD2(hat.size.x, 0)))
        // Every piece in one slot; every slot used.
        XCTAssertEqual(Set(Wear.allCases.map(\.slot)), Set(Wear.Slot.allCases))
    }

    func testATurnedPieceIsHitAlongItsTurn() {
        // A long thin piece turned a quarter (anticlockwise): it now stands upright.
        let frame = WearFrame(wear: .broom, centre: .zero, size: SIMD2(100, 10), rotation: .pi / 2)
        XCTAssertTrue(frame.contains(SIMD2(0, 35)))
        XCTAssertFalse(frame.contains(SIMD2(35, 0)))
    }
}
