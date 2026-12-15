import XCTest
@testable import CozyKit

final class PointerBrushTests: XCTestCase {
    func testAMoveAcrossTheBandGivesWhereItCrossed() {
        let span = PointerBrush.span(from: SIMD2(100, 0), to: SIMD2(120, 40), minY: 10, maxY: 20)
        XCTAssertEqual(span?.lowerBound ?? 0, 105, accuracy: 1e-9)
        XCTAssertEqual(span?.upperBound ?? 0, 110, accuracy: 1e-9)
        XCTAssertNil(PointerBrush.span(from: SIMD2(100, 30), to: SIMD2(300, 50), minY: 10, maxY: 20))
        let along = PointerBrush.span(from: SIMD2(300, 15), to: SIMD2(100, 15), minY: 10, maxY: 20)
        XCTAssertEqual(along, 100...300)
    }

    func testPassingThroughAWindowTopKnocksOffTheSnowUnderThePointer() {
        // A window top at y 500 from x 100, 2-point cells; the pointer comes up through it at x 150.
        let cells = PointerBrush.cells(from: SIMD2(150, 480), to: SIMD2(150, 530), edgeMinX: 100, edgeY: 500,
                                       cellWidth: 2, cellCount: 200, snowHeight: 5, visible: [0..<200])
        XCTAssertEqual(cells, [20..<30])
        // Only the parts no window in front covers.
        let hidden = PointerBrush.cells(from: SIMD2(150, 480), to: SIMD2(150, 530), edgeMinX: 100, edgeY: 500,
                                        cellWidth: 2, cellCount: 200, snowHeight: 5, visible: [0..<24, 28..<200])
        XCTAssertEqual(hidden, [20..<24, 28..<30])
        // Moving past well above or below it touches nothing.
        XCTAssertTrue(PointerBrush.cells(from: SIMD2(120, 560), to: SIMD2(180, 560), edgeMinX: 100, edgeY: 500,
                                         cellWidth: 2, cellCount: 200, snowHeight: 5, visible: [0..<200]).isEmpty)
        XCTAssertTrue(PointerBrush.cells(from: SIMD2(120, 480), to: SIMD2(180, 470), edgeMinX: 100, edgeY: 500,
                                         cellWidth: 2, cellCount: 200, snowHeight: 5, visible: [0..<200]).isEmpty)
        // Off the end of the edge.
        XCTAssertTrue(PointerBrush.cells(from: SIMD2(40, 480), to: SIMD2(40, 530), edgeMinX: 100, edgeY: 500,
                                         cellWidth: 2, cellCount: 200, snowHeight: 5, visible: [0..<200]).isEmpty)
    }

    func testASweepKicksOnlyWhereThePointerIsInTheDrift() {
        var heights = [Float](repeating: 30, count: 100)
        for i in 60..<100 { heights[i] = 0 }
        let kicked = PointerBrush.kickCells(pointer: SIMD2(100, 20), edgeMinX: 0, edgeY: 0, cellWidth: 2,
                                            heights: heights, visible: [0..<100])
        XCTAssertEqual(kicked, [43..<57])
        XCTAssertTrue(PointerBrush.kickCells(pointer: SIMD2(100, 60), edgeMinX: 0, edgeY: 0, cellWidth: 2,
                                             heights: heights, visible: [0..<100]).isEmpty)
        // Where the drift ends, so does the kick.
        XCTAssertEqual(PointerBrush.kickCells(pointer: SIMD2(118, 10), edgeMinX: 0, edgeY: 0, cellWidth: 2,
                                              heights: heights, visible: [0..<100]), [52..<60])
    }

    func testSkimmingTakesTheTopOfTheDriftAndKeepsTheSnow() {
        var pile = SnowPile(width: 200, maxHeight: 80, cornerRadius: 0, seed: 3)
        for _ in 0..<400 { pile.accumulate(dt: 0.1, rate: 4, visible: [0..<pile.heights.count]) }
        let before = pile.heights
        let clumps = pile.skim(40..<52, depth: 5)
        let removed = zip(before, pile.heights).reduce(Float(0)) { $0 + ($1.0 - $1.1) } * pile.cellWidth
        XCTAssertGreaterThan(removed, 0)
        XCTAssertEqual(clumps.reduce(0) { $0 + $1.volume }, removed, accuracy: removed * 0.05)
        for clump in clumps { XCTAssert((40...52).contains(clump.centre)) }
        for i in 40..<52 { XCTAssertLessThanOrEqual(before[i] - pile.heights[i], 5 + 0.5) }
    }

    func testASnowmanPopsIn() {
        XCTAssertEqual(SnowmanAppear.scale(age: 0), 0, accuracy: 1e-6)
        XCTAssertEqual(SnowmanAppear.scale(age: SnowmanAppear.duration), 1, accuracy: 1e-6)
        XCTAssertEqual(SnowmanAppear.scale(age: 10), 1, accuracy: 1e-6)
        XCTAssertGreaterThan(SnowmanAppear.scale(age: SnowmanAppear.duration * 0.7), 1)
    }
}
