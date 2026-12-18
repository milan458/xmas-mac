import XCTest
@testable import CozyKit

final class TreeRaidTests: XCTestCase {
    func testTheYetiMissesThenBreaksEachSnowmanThenFellsTheTreeOnTheThirdSwingAndVanishes() {
        var yeti = YetiRaid(x: -100)
        var snowmen: [(id: Int, x: Double)] = [(1, 400), (7, 900)]
        var events: [(Double, YetiRaid.Event)] = []
        var t = 0.0
        while t < 120, !yeti.isGone {
            t += 1.0 / 30
            for e in yeti.step(dt: 1.0 / 30, now: t, snowmen: snowmen, treeX: events.contains { $0.1 == .chop(strike: 3, fells: true) } ? nil : 1200) {
                events.append((t, e))
                if case .throwAt(let id, true) = e { snowmen.removeAll { $0.id == id } }
            }
        }
        let order = events.map(\.1)
        XCTAssertEqual(order, [.throwAt(snowman: 1, hits: false), .throwAt(snowman: 1, hits: true),
                               .throwAt(snowman: 7, hits: false), .throwAt(snowman: 7, hits: true),
                               .chop(strike: 1, fells: false), .chop(strike: 2, fells: false),
                               .chop(strike: 3, fells: true), .vanish])
        let felled = events.first { $0.1 == .chop(strike: 3, fells: true) }!.0
        let gone = events.last!.0
        XCTAssertTrue((1...2).contains(gone - felled), "vanishes 1 to 2 seconds after: \(gone - felled)")
        XCTAssertEqual(abs(yeti.x - 1200), YetiRaid.chopReach, accuracy: 3, "chopping beside the tree")
    }

    func testAfterFellingTheTreeTheYetiPicksUpTheLootAndRunsOff() {
        var yeti = YetiRaid(x: 300, screenMinX: 0, screenMaxX: 1400)
        var loot: [(id: Int, x: Double)] = [(4, 340), (9, 420), (0, 200)]
        var treeX: Double? = 380
        var picked: [Int] = [], escaped = false, t = 0.0
        while t < 60, !yeti.isGone {
            t += 1.0 / 30
            for e in yeti.step(dt: 1.0 / 30, now: t, snowmen: [], treeX: treeX, loot: treeX == nil ? loot : []) {
                switch e {
                case .chop(_, true): treeX = nil
                case .pickUp(let id):
                    picked.append(id)
                    loot.removeAll { $0.id == id }
                case .escaped: escaped = true
                case .vanish: XCTFail("runs off with the loot instead")
                default: break
                }
            }
        }
        XCTAssertEqual(Set(picked), [4, 9, 0])
        XCTAssertEqual(yeti.carried, 3)
        XCTAssertTrue(escaped)
        XCTAssertLessThan(yeti.x, 0, "off the nearer edge")
    }

    func testWithNothingToSpoilTheYetiJustGoes() {
        var yeti = YetiRaid(x: 0)
        var vanished = false
        for i in 1...90 where yeti.step(dt: 1.0 / 30, now: Double(i) / 30, snowmen: [], treeX: nil) == [.vanish] { vanished = true }
        XCTAssertTrue(vanished)
    }

    func testTheThiefGrabsTheTreeIsPeltedDropsItAndRunsOff() {
        var thief = ThiefRaid(x: 0, screenMinX: 0, screenMaxX: 1400)
        let treeX = 500.0
        var t = 0.0, grabbedAt: Double?
        while t < 30, grabbedAt == nil {
            t += 1.0 / 30
            if thief.step(dt: 1.0 / 30, now: t, treeX: treeX) == [.grabbed] { grabbedAt = t }
        }
        XCTAssertNotNil(grabbedAt)
        XCTAssertTrue(thief.hasTree)
        XCTAssertEqual(thief.facing, -1, "makes off the way he came")
        for _ in 0..<20 { thief.step(dt: 1.0 / 30, now: t, treeX: treeX) }
        XCTAssertLessThan(thief.x, treeX - ThiefRaid.reach, "carrying it away")
        XCTAssertEqual(thief.hit(), [])
        XCTAssertEqual(thief.hit(), [.droppedTree])
        XCTAssertFalse(thief.hasTree)
        var gone = false
        for _ in 0..<300 where thief.step(dt: 1.0 / 30, now: t, treeX: treeX) == [.gone] { gone = true }
        XCTAssertTrue(gone, "ran off the screen")
        XCTAssertEqual(thief.hit(), [], "no more hits once he is running")
    }

    func testTheSpeedSliderMakesThemQuicker() {
        var slow = ThiefRaid(x: 0, screenMinX: 0, screenMaxX: 1400)
        var quick = slow
        quick.speed = 2
        _ = slow.step(dt: 0.5, now: 0.5, treeX: 900)
        _ = quick.step(dt: 0.5, now: 0.5, treeX: 900)
        XCTAssertEqual(quick.x, slow.x * 2, accuracy: 0.001)
        XCTAssertEqual(quick.currentSpeed, ThiefRaid.sneakSpeed * 2)
        var yeti = YetiRaid(x: 0)
        yeti.speed = 1.5
        _ = yeti.step(dt: 1, now: 1, snowmen: [], treeX: 1000)
        XCTAssertEqual(yeti.x, YetiRaid.walkSpeed * 1.5, accuracy: 0.001)
    }
}
