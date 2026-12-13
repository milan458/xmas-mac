import XCTest
@testable import CozyKit

final class PileTests: XCTestCase {
    func testLayoutsMatchShader() {
        XCTAssertEqual(MemoryLayout<PileVertex>.stride, 16)
        XCTAssertEqual(MemoryLayout<PileUniforms>.stride, 16)
    }

    func testAccumulatesUpToCapsAndTapersCorners() {
        var pile = SnowPile(width: 400, maxHeight: 5, cornerRadius: 12, seed: 1)
        XCTAssertEqual(pile.heights.count, 200)
        for _ in 0..<3000 {
            pile.accumulate(dt: 0.1, rate: 1, visible: [0..<pile.heights.count])
        }
        for (h, cap) in zip(pile.heights, pile.caps) {
            XCTAssertLessThanOrEqual(h, cap + 1e-4)
            XCTAssertLessThanOrEqual(h, 5)
        }
        XCTAssertGreaterThan(pile.meanHeight, 3)
        // Ends taper to (almost) nothing over rounded corners.
        XCTAssertLessThan(pile.heights.first!, 0.5)
        XCTAssertLessThan(pile.heights.last!, 0.5)
        // The top stays irregular.
        let middle = pile.heights[20..<180]
        XCTAssertGreaterThan(middle.max()! - middle.min()!, 0.3)
    }

    func testSnowOnlyLandsOnVisibleCells() {
        var pile = SnowPile(width: 200, maxHeight: 5, cornerRadius: 0, seed: 2)
        for _ in 0..<50 {
            pile.accumulate(dt: 0.1, rate: 1, visible: [0..<40])
        }
        XCTAssertGreaterThan(pile.heights[10..<35].reduce(0, +), 0)
        // Slumping may spread a little past the edge of the visible run, but not far.
        XCTAssertEqual(pile.heights[60...].reduce(0, +), 0)
    }

    func testGrowthIsGradual() {
        var pile = SnowPile(width: 600, maxHeight: 5, cornerRadius: 12, seed: 3)
        pile.accumulate(dt: 0.1, rate: 0.27, visible: [0..<pile.heights.count])
        XCTAssertLessThan(pile.meanHeight, 0.2)
        for _ in 0..<40 { pile.accumulate(dt: 0.1, rate: 0.27, visible: [0..<pile.heights.count]) }
        XCTAssertGreaterThan(pile.meanHeight, 0.4) // visible within a few seconds
    }

    func testResizeKeepsTheAnchoredEnd() {
        var pile = SnowPile(width: 100, maxHeight: 5, cornerRadius: 0, seed: 4)
        for _ in 0..<500 { pile.accumulate(dt: 0.1, rate: 1, visible: [0..<50]) }
        let before = pile.heights
        var leading = pile
        leading.resize(toWidth: 200, anchor: .leading)
        XCTAssertEqual(leading.heights.count, 100)
        XCTAssertEqual(leading.heights[50...].reduce(0, +), 0)
        var trailing = pile
        trailing.resize(toWidth: 60, anchor: .trailing)
        XCTAssertEqual(trailing.heights.count, 30)
        for i in 0..<30 {
            XCTAssertLessThanOrEqual(trailing.heights[i], before[i + 20] + 1e-4)
        }
    }

    func testOccludersHideCells() {
        // Edge from x 0 to 100 at y 500, cells 2 pt wide.
        let front = CGRect(x: 30, y: 300, width: 40, height: 202) // reaches just above the edge
        let below = CGRect(x: 0, y: 100, width: 100, height: 300)  // entirely below the edge
        let above = CGRect(x: 0, y: 520, width: 100, height: 50)   // entirely above the pile band
        let runs = EdgeVisibility.visibleCells(edgeMinX: 0, edgeY: 500, cellCount: 50, cellWidth: 2,
                                               bandHeight: 5, occluders: [front, below, above])
        XCTAssertEqual(runs, [0..<15, 35..<50])
        XCTAssertEqual(EdgeVisibility.visibleCells(edgeMinX: 0, edgeY: 500, cellCount: 50, cellWidth: 2,
                                                   bandHeight: 5, occluders: []), [0..<50])
        let covering = CGRect(x: -10, y: 400, width: 200, height: 200)
        XCTAssertEqual(EdgeVisibility.visibleCells(edgeMinX: 0, edgeY: 500, cellCount: 50, cellWidth: 2,
                                                   bandHeight: 5, occluders: [covering]), [])
    }

    func testStripGeometry() {
        var vertices: [PileVertex] = []
        let heights: [Float] = [1, 3, 5, 3]
        let count = PileGeometry.appendStrip(heights: heights, segment: 1..<3, originX: 10, baselineY: 100,
                                             cellWidth: 2, into: &vertices)
        XCTAssertEqual(count, 6) // three boundaries, two vertices each
        XCTAssertEqual(vertices[0], PileVertex(x: 12, y: 100 - PileGeometry.shadowDepth,
                                               localY: -PileGeometry.shadowDepth, height: 3))
        XCTAssertEqual(vertices[3].p.w, 4) // between cells 1 and 2: (3 + 5) / 2
        XCTAssertEqual(vertices[3].p.y, 100 + 4 + PileGeometry.feather)
        XCTAssertEqual(vertices[5].p.x, 16)
    }

    func testMeltingMakesASoftHollow() {
        var pile = SnowPile(width: 200, maxHeight: 80, cornerRadius: 0, seed: 3)
        for _ in 0..<400 { pile.accumulate(dt: 0.1, rate: 2, visible: [0..<pile.heights.count]) }
        let before = pile.heights
        pile.melt(around: 50, radius: 10, amount: 1000)
        XCTAssertEqual(pile.heights[50], 0)
        XCTAssertEqual(pile.heights[30], before[30]) // outside the radius
        XCTAssertLessThan(pile.heights[45], before[45])
        XCTAssertGreaterThanOrEqual(pile.heights[58], 0)
        // Edges are safe.
        pile.melt(around: 0, radius: 5, amount: 1)
        pile.melt(around: pile.heights.count + 10, radius: 5, amount: 1)
    }
}
