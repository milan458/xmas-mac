import XCTest
@testable import CozyKit
#if canImport(Metal)
import Metal
#endif

final class EffectTests: XCTestCase {
    func testSpriteLayouts() {
        XCTAssertEqual(MemoryLayout<SpriteInstance>.stride, 64)
        XCTAssertEqual(MemoryLayout<SpriteUniforms>.stride, 16)
        var s = SpriteInstance(center: SIMD2(10, 20), size: SIMD2(30, 40), mode: .glow)
        XCTAssertEqual(s.rect, SIMD4(10, 20, 15, 20))
        s.flipX()
        XCTAssertEqual(s.uv, SIMD4(1, 0, 0, 1))
    }

    func testBuryTimelineRunsInOrder() {
        let timeline = BuryTimeline()
        XCTAssertEqual(timeline.phase(at: 0), .rising(progress: 0))
        XCTAssertEqual(timeline.phase(at: BuryTimeline.riseDuration + 0.1), .whiteout)
        let clearingStart = BuryTimeline.riseDuration + BuryTimeline.whiteoutDuration
        XCTAssertEqual(timeline.phase(at: clearingStart + 0.1), .clearing)
        XCTAssertEqual(timeline.phase(at: BuryTimeline.duration + 1), .done)
        XCTAssertLessThan(BuryTimeline.duration, 14)
        // Middle band clears first, right to left; the top band has not started yet.
        let middle = timeline.bandProgress(1, at: clearingStart + BuryTimeline.bandDuration / 2)
        XCTAssertTrue(middle.rightToLeft)
        XCTAssertEqual(middle.progress, 0.5, accuracy: 0.01)
        XCTAssertEqual(timeline.bandProgress(0, at: clearingStart + 1).progress, 0)
        XCTAssertEqual(BuryTimeline.coveredRange(width: 100, progress: 0.25, rightToLeft: true), 0...75)
        XCTAssertEqual(BuryTimeline.coveredRange(width: 100, progress: 0.25, rightToLeft: false), 25...100)
        XCTAssertNil(BuryTimeline.coveredRange(width: 100, progress: 1, rightToLeft: false))
    }

    func testFrostScrapesSoftly() {
        var mask = FrostMask(screenSize: SIMD2(400, 300))
        XCTAssertEqual(mask.coverage, 1, accuracy: 1e-9)
        mask.scrape(from: SIMD2(50, 150), to: SIMD2(350, 150), radius: 20)
        XCTAssertLessThan(mask.coverage, 0.95)
        XCTAssertGreaterThan(mask.coverage, 0.7)
        // Centre of the stroke is clear; well away from it is untouched.
        let row = mask.height - Int(150 / mask.cellSize) - 1
        XCTAssertEqual(mask.values[row * mask.width + Int(200 / mask.cellSize)], 0)
        XCTAssertEqual(mask.values[0], 255)
    }

    func testTwinkleStaysInRangeAndVaries() {
        var levels: [Float] = []
        for i in 0..<600 { levels.append(Twinkle.level(time: Double(i) * 0.05, seed: 0.37)) }
        XCTAssertGreaterThanOrEqual(levels.min()!, 0.08)
        XCTAssertLessThanOrEqual(levels.max()!, 1)
        XCTAssertGreaterThan(levels.max()! - levels.min()!, 0.4)
        XCTAssertNotEqual(Twinkle.level(time: 3, seed: 0.1), Twinkle.level(time: 3, seed: 0.9))
    }

    func testWireSags() {
        let points = Catenary.points(from: SIMD2(0, 100), to: SIMD2(40, 100), sag: 6, count: 5)
        XCTAssertEqual(points.count, 5)
        XCTAssertEqual(points[2].y, 94, accuracy: 1e-4)
        XCTAssertEqual(points.first, SIMD2(0, 100))
        XCTAssertEqual(points.last, SIMD2(40, 100))
    }

    #if canImport(Metal)
    func testSpriteShaderCompiles() throws {
        guard let device = MTLCreateSystemDefaultDevice() else { throw XCTSkip("No Metal device") }
        let library = try device.makeLibrary(source: SpriteShaderSource.metal, options: nil)
        XCTAssertNotNil(library.makeFunction(name: SpriteShaderSource.vertexFunction))
        XCTAssertNotNil(library.makeFunction(name: SpriteShaderSource.fragmentFunction))
    }
    #endif
}

final class LightStringTests: XCTestCase {
    func testLightsHangAlongTheTopEdge() {
        let lights = LightString.make(width: 800, seed: 7)
        XCTAssertEqual(lights.wire.first?.x ?? 0, LightString.hookInset, accuracy: 1e-3)
        XCTAssertEqual(lights.wire.last?.x ?? 0, 800 - LightString.hookInset, accuracy: 1e-3)
        XCTAssertTrue(lights.wire.allSatisfy { $0.y <= -LightString.wireDrop + 1e-4 && $0.y >= -LightString.wireDrop - LightString.sag - 1e-4 })
        // About one bulb per spacing of wire, never two the same colour in a row.
        XCTAssertGreaterThan(lights.bulbs.count, 28)
        XCTAssertLessThan(lights.bulbs.count, 36)
        for i in 1..<lights.bulbs.count { XCTAssertNotEqual(lights.bulbs[i].colour, lights.bulbs[i - 1].colour) }
        XCTAssertEqual(lights, LightString.make(width: 800, seed: 7))
        XCTAssertTrue(LightString.make(width: 30, seed: 1).bulbs.isEmpty)
    }

    func testLineSprite() {
        let line = SpriteInstance.line(from: SIMD2(0, 0), to: SIMD2(10, 0), width: 2, color: SIMD4(1, 1, 1, 1))
        XCTAssertEqual(line.center, SIMD2(5, 0))
        XCTAssertEqual(line.rect.z, 5.5, accuracy: 1e-5)
        XCTAssertEqual(line.params.x, SpriteInstance.Mode.line.rawValue)
    }
}
