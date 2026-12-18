import XCTest
@testable import CozyKit

final class SnowballFightTests: XCTestCase {
    func testTheyThrowByTurnsAndEitherMayGoFirst() {
        var firsts = Set<Int>()
        for seed in UInt64(1)...UInt64(20) {
            var rng = SplitMix64(seed: seed)
            var fight = SnowballFight(now: 0, rng: &rng)
            var t = 0.0
            while fight.thrown.count < 6 && t < 30 {
                _ = fight.thrower(among: [3, 8], now: t, rng: &rng)
                t += 1.0 / 30
            }
            XCTAssertEqual(fight.thrown.count, 6)
            firsts.insert(fight.thrown[0])
            // Never the same snowman twice running.
            for (a, b) in zip(fight.thrown, fight.thrown.dropFirst()) { XCTAssertNotEqual(a, b) }
        }
        XCTAssertEqual(firsts, [3, 8], "who thrown first is random")
    }

    func testNobodyThrowsTooSoonOrAlone() {
        var rng = SplitMix64(seed: 4)
        var fight = SnowballFight(now: 10, rng: &rng)
        XCTAssertNil(fight.thrower(among: [1, 2], now: 10.2, rng: &rng))
        XCTAssertNil(fight.thrower(among: [1], now: 20, rng: &rng))
        XCTAssertNotNil(fight.thrower(among: [1, 2], now: 20, rng: &rng))
        XCTAssertNil(fight.thrower(among: [1, 2], now: 20.1, rng: &rng), "the answer comes a moment later")
    }

    func testTheThirdHitBreaksASnowmanAndEndsTheFight() {
        var rng = SplitMix64(seed: 5)
        var fight = SnowballFight(now: 0, rng: &rng)
        XCTAssertFalse(fight.hit(2, fighters: [1, 2]))
        XCTAssertFalse(fight.hit(1, fighters: [1, 2]))
        XCTAssertFalse(fight.hit(2, fighters: [1, 2]))
        XCTAssertTrue(fight.hit(2, fighters: [1, 2]))
        XCTAssertEqual(fight.broken, 2)
        XCTAssertEqual(fight.winner, 1)
        XCTAssertTrue(fight.isOver)
        XCTAssertNil(fight.thrower(among: [1, 2], now: 100, rng: &rng))
        XCTAssertFalse(fight.hit(1, fighters: [1, 2]))
    }
}
