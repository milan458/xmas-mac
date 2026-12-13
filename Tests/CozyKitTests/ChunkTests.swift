import XCTest
@testable import CozyKit

final class ChunkTests: XCTestCase {
    private func fullPile(width: Double = 200) -> SnowPile {
        var pile = SnowPile(width: width, maxHeight: 5, cornerRadius: 0, seed: 9)
        for _ in 0..<600 { pile.accumulate(dt: 0.1, rate: 1, visible: [0..<pile.heights.count]) }
        return pile
    }

    func testTakingEverythingEmptiesThePileAndKeepsTheSnow() {
        var pile = fullPile()
        let before = pile.heights.reduce(0, +) * pile.cellWidth
        let clumps = pile.takeClumps(from: [0..<pile.heights.count], fraction: 1)
        XCTAssertEqual(pile.heights.reduce(0, +), 0)
        XCTAssertFalse(clumps.isEmpty)
        XCTAssertEqual(clumps.reduce(0) { $0 + $1.volume }, before, accuracy: before * 0.02)
        for clump in clumps { XCTAssert((0...Float(pile.heights.count)).contains(clump.centre)) }
    }

    func testTakingAFractionLeavesMostOfIt() {
        var pile = fullPile()
        let before = pile.meanHeight
        _ = pile.takeClumps(from: [0..<pile.heights.count], fraction: 0.05)
        XCTAssertGreaterThan(pile.meanHeight, before * 0.8)
    }

    func testDepositAddsSnowUpToTheCeiling() {
        var pile = SnowPile(width: 100, maxHeight: 80, cornerRadius: 0, seed: 1)
        pile.deposit(at: 25, volume: 20)
        XCTAssertGreaterThan(pile.heights[25], 0)
        XCTAssertTrue(pile.hasRoom(at: 25))
        for _ in 0..<2000 { pile.deposit(at: 25, volume: 50) }
        for (h, cap) in zip(pile.heights, pile.caps) { XCTAssertLessThanOrEqual(h, cap + 1e-3) }
        XCTAssertFalse(pile.hasRoom(at: 25))
    }

    func testClumpFallsAndLandsOnTheHighestSurfaceBelow() {
        let lower = LandingSurface(id: 1, minX: 0, y: 0, cellWidth: 2, cellCount: 500, visible: [0..<500])
        let upper = LandingSurface(id: 2, minX: 100, y: 300, cellWidth: 2, cellCount: 100, visible: [0..<100])
        var system = ChunkSystem()
        system.add(SnowChunk(position: SIMD2(150, 600), velocity: .zero, radius: 3, seed: 0.5, volume: 12, source: nil))
        var landings: [Landing] = []
        for _ in 0..<240 where landings.isEmpty {
            landings = system.step(dt: 1.0 / 60, surfaces: [lower, upper], surfaceTop: { _, _ in 0 }, floorY: -100)
        }
        XCTAssertEqual(landings, [Landing(surface: 2, cell: 25, volume: 12)])
        XCTAssertTrue(system.isEmpty)
    }

    func testClumpSkipsItsSourceAndFullSurfaces() {
        let ground = LandingSurface(id: 1, minX: 0, y: 0, cellWidth: 2, cellCount: 500, visible: [0..<500])
        let source = LandingSurface(id: 2, minX: 0, y: 400, cellWidth: 2, cellCount: 500, visible: [0..<500])
        let full = LandingSurface(id: 3, minX: 0, y: 200, cellWidth: 2, cellCount: 500, visible: [0..<500])
        var system = ChunkSystem()
        system.add(SnowChunk(position: SIMD2(100, 404), velocity: SIMD2(0, 50), radius: 3, seed: 0, volume: 5, source: 2))
        var landings: [Landing] = []
        for _ in 0..<240 where landings.isEmpty {
            landings = system.step(dt: 1.0 / 60, surfaces: [ground, source, full],
                                   surfaceTop: { id, _ in id == 3 ? nil : 0 }, floorY: -100)
        }
        XCTAssertEqual(landings.map(\.surface), [1])
    }

    func testClumpsOffEverySurfaceAreRemoved() {
        var system = ChunkSystem()
        system.add(SnowChunk(position: SIMD2(0, 100), velocity: .zero, radius: 2, seed: 0, volume: 1, source: nil))
        for _ in 0..<120 { _ = system.step(dt: 1.0 / 60, surfaces: [], surfaceTop: { _, _ in 0 }, floorY: -50) }
        XCTAssertTrue(system.isEmpty)
    }

    func testOccludedCellsDoNotCatch() {
        let surface = LandingSurface(id: 1, minX: 0, y: 0, cellWidth: 2, cellCount: 100, visible: [0..<10, 50..<100])
        XCTAssertEqual(surface.cell(at: 5), 2)
        XCTAssertNil(surface.cell(at: 50))
        XCTAssertEqual(surface.cell(at: 101), 50)
        XCTAssertNil(surface.cell(at: -1))
        XCTAssertNil(surface.cell(at: 250))
    }
}
