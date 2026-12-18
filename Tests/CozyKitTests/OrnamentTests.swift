import XCTest
@testable import CozyKit

final class OrnamentTests: XCTestCase {
    func testTheTreeShapeCoversTheBranchesOnly() {
        XCTAssertTrue(TreeShape.covers(SIMD2(0.5, 0.5)))
        XCTAssertTrue(TreeShape.covers(SIMD2(0.2, 0.3)))
        XCTAssertFalse(TreeShape.covers(SIMD2(0.05, 0.85)), "beside the narrow top")
        XCTAssertFalse(TreeShape.covers(SIMD2(0.5, 0.1)), "the trunk and stand")
    }

    func testOpeningTheBoxPutsOutOneOfEachOnce() {
        var box = OrnamentBox()
        XCTAssertEqual(box.openBox(start: SIMD2(100, 50), spacing: 40), Ornament.Kind.allCases.count)
        XCTAssertEqual(box.openBox(start: SIMD2(100, 50), spacing: 40), 0)
        XCTAssertEqual(Set(box.ornaments.map(\.kind)).count, Ornament.Kind.allCases.count)
    }

    func testDroppedOnTheBranchesItHangsOnTheTreeOtherwiseItStaysPut() {
        var box = OrnamentBox()
        box.openBox(start: SIMD2(0, 0), spacing: 40)
        let bauble = box.ornaments.first { $0.kind == .baubleRed }!.id
        box.drop(bauble, global: SIMD2(400, 300), treePoint: SIMD2(0.45, 0.5))
        XCTAssertEqual(box.ornament(bauble)?.onTree, true)
        XCTAssertEqual(box.ornament(bauble)?.hook, SIMD2(0.45, 0.5))
        box.drop(bauble, global: SIMD2(900, 700), treePoint: SIMD2(1.4, 0.5))
        XCTAssertEqual(box.ornament(bauble)?.onTree, false)
        XCTAssertEqual(box.ornament(bauble)?.hook, SIMD2(900, 700))
        box.drop(bauble, global: SIMD2(10, 10), treePoint: nil)
        XCTAssertEqual(box.ornament(bauble)?.hook, SIMD2(10, 10), "no tree out")
    }

    func testTheStarSnapsToTheTip() {
        var box = OrnamentBox()
        box.openBox(start: SIMD2(0, 0), spacing: 40)
        let star = box.ornaments.first { $0.kind == .star }!.id
        box.drop(star, global: .zero, treePoint: SIMD2(0.55, 0.9))
        XCTAssertEqual(box.ornament(star)?.hook, TreeShape.tip)
        XCTAssertEqual(box.ornament(star)?.onTree, true)
    }

    func testDecoratingHangsEverythingOnTheBranchesAndItSurvivesSaving() {
        var box = OrnamentBox()
        var rng = SplitMix64(seed: 3)
        box.decorateTree(using: &rng)
        XCTAssertEqual(box.ornaments.count, Ornament.Kind.allCases.count)
        XCTAssertTrue(box.ornaments.allSatisfy(\.onTree))
        for o in box.ornaments where !o.isTopper { XCTAssertTrue(TreeShape.covers(o.hook), "\(o.kind) at \(o.hook)") }
        let back = OrnamentBox(encoded: box.encoded)
        XCTAssertEqual(back?.ornaments.map(\.hook), box.ornaments.map(\.hook))
    }

    func testASwingDiesDown() {
        var box = OrnamentBox()
        box.openBox(start: .zero, spacing: 40)
        let id = box.ornaments[0].id
        box.carry(id, to: SIMD2(50, 50), velocity: SIMD2(800, 0))
        for _ in 0..<30 { box.step(dt: 1.0 / 60, treePush: 0) }
        XCTAssertGreaterThan(abs(box.ornament(id)!.swing), 0.01)
        for _ in 0..<600 { box.step(dt: 1.0 / 60, treePush: 0) }
        XCTAssertLessThan(abs(box.ornament(id)!.swing), 0.01)
    }

    func testTheToolbarAddsAsManyAsYouLikeUpToTheLimit() {
        var box = OrnamentBox()
        let first = box.add(.bell, at: SIMD2(10, 10))
        let second = box.add(.bell, at: SIMD2(20, 10))
        XCTAssertNotEqual(first, second)
        XCTAssertEqual(box.ornaments.filter { $0.kind == .bell }.count, 2, "the same kind twice")
        for i in 0..<OrnamentBox.limit { box.add(.heart, at: SIMD2(Double(i), 0)) }
        XCTAssertEqual(box.ornaments.count, OrnamentBox.limit)
        XCTAssertNil(box.ornament(first), "the oldest goes first")
        let last = box.ornaments.last!.id
        box.remove(last)
        XCTAssertNil(box.ornament(last))
        var reloaded = OrnamentBox(encoded: box.encoded)!
        let before = Set(reloaded.ornaments.map(\.id))
        XCTAssertFalse(before.contains(reloaded.add(.star, at: .zero)), "a new id after a reload")
    }
}
