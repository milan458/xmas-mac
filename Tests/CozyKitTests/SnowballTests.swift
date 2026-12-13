import XCTest
@testable import CozyKit

final class SnowballTests: XCTestCase {
    private let ground = LandingSurface(id: -1, minX: 0, y: 0, cellWidth: 2, cellCount: 500, visible: [0..<500])
    private let window = LandingSurface(id: 7, minX: 100, y: 400, cellWidth: 2, cellCount: 100, visible: [0..<100])

    private func run(_ system: inout SnowballSystem, seconds: Double, surfaces: [LandingSurface],
                     pointer: SIMD2<Double>? = nil, pointerVelocity: SIMD2<Double> = .zero,
                     snow: Float = 0, collected: inout Float) {
        var taken: Float = 0
        for _ in 0..<Int(seconds * 60) {
            system.step(dt: 1.0 / 60, surfaces: surfaces, surfaceTop: { _, _ in 0 }, pointer: pointer,
                        pointerVelocity: pointerVelocity, floorY: -100,
                        collect: { _, from, to in let area = snow * Float(to - from) * 2; taken += area; return area })
        }
        collected += taken
    }

    func testFallsAndLandsOnTheGround() {
        var system = SnowballSystem()
        system.add(at: SIMD2(50, 300), radius: 10, seed: 0)
        var collected: Float = 0
        run(&system, seconds: 2, surfaces: [ground], collected: &collected)
        XCTAssertEqual(system.balls[0].support, .surface(-1))
        XCTAssertEqual(system.balls[0].bottom, -0.6, accuracy: 0.2)
    }

    func testPointerRollsItOffTheWindowAndItGrows() {
        var system = SnowballSystem()
        system.add(at: SIMD2(280, 411), radius: 10, seed: 0)
        var collected: Float = 0
        run(&system, seconds: 0.2, surfaces: [ground, window], collected: &collected)
        XCTAssertEqual(system.balls[0].support, .surface(7))
        // Pointer sweeps in from the left.
        run(&system, seconds: 0.05, surfaces: [ground, window], pointer: SIMD2(272, 411),
            pointerVelocity: SIMD2(500, 0), snow: 3, collected: &collected)
        XCTAssertGreaterThan(system.balls[0].velocity.x, 100)
        run(&system, seconds: 2, surfaces: [ground, window], snow: 3, collected: &collected)
        XCTAssertGreaterThan(collected, 0)
        XCTAssertGreaterThan(system.balls[0].radius, 10)
        XCTAssertGreaterThan(system.balls[0].position.x, 300) // off the window's right end
        XCTAssertEqual(system.balls[0].support, .surface(-1))
    }

    func testThreeStackedBallsMakeASnowman() {
        var system = SnowballSystem()
        system.add(at: SIMD2(200, 40), radius: 34, seed: 0)
        system.add(at: SIMD2(203, 160), radius: 25, seed: 0.3)
        system.add(at: SIMD2(198, 260), radius: 18, seed: 0.6)
        var collected: Float = 0
        run(&system, seconds: 2, surfaces: [ground], collected: &collected)
        XCTAssertEqual(system.snowmen.count, 1)
        let top = system.balls[2]
        XCTAssertEqual(top.position.x, 200, accuracy: 0.01)
        XCTAssertGreaterThan(top.position.y, system.balls[1].position.y)
    }

    func testBallsFallingOffTheScreenAreRemoved() {
        var system = SnowballSystem()
        system.add(at: SIMD2(5000, 300), radius: 10, seed: 0)
        var collected: Float = 0
        run(&system, seconds: 2, surfaces: [ground], collected: &collected)
        XCTAssertTrue(system.isEmpty)
    }
}
