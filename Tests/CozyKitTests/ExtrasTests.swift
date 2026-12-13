import XCTest
@testable import CozyKit

final class ExtrasTests: XCTestCase {
    func testAdventHasOneItemPerDay() {
        XCTAssertEqual(Advent.items.count, 24)
        XCTAssertEqual(Set(Advent.items.map(\.file)).count, 24)
        XCTAssertEqual(Advent.item(day: 24)?.file, "reindeer")
        XCTAssertNil(Advent.item(day: 0))
        XCTAssertNil(Advent.item(day: 25))
    }

    func testCursorPushPartsFlakes() {
        let cursor = SIMD4<Float>(100, 100, 70, 1)
        let near = CursorPush.offset(flake: SIMD2(110, 100), cursor: cursor)
        XCTAssertGreaterThan(near.x, 10)
        XCTAssertEqual(near.y, 0, accuracy: 0.001)
        XCTAssertEqual(CursorPush.offset(flake: SIMD2(200, 100), cursor: cursor), .zero)
        XCTAssertEqual(CursorPush.offset(flake: SIMD2(110, 100), cursor: SIMD4(100, 100, 70, 0)), .zero)
        XCTAssertEqual(CursorPush.strength(speed: 100), 0)
        XCTAssertEqual(CursorPush.strength(speed: 5000), 1)
    }

    func testLeavesFallLandAndFade() {
        var fall = FlutterFall(maxCount: 20, kinds: 8, sizes: 20...30, fallSpeed: 60, seed: 7)
        for _ in 0..<600 { fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 10, density: 1) }
        XCTAssertFalse(fall.particles.isEmpty)
        XCTAssertLessThanOrEqual(fall.particles.filter { $0.restingFor == nil }.count, 21)
        XCTAssertTrue(fall.particles.allSatisfy { $0.kind >= 0 && $0.kind < 8 })
        // Long enough for the first ones to reach the floor.
        XCTAssertTrue(fall.particles.contains { $0.restingFor != nil })
        for _ in 0..<3000 { fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0) }
        XCTAssertTrue(fall.particles.isEmpty)
    }

    func testFireworksBurstAndDieOut() {
        var show = Fireworks(seed: 3)
        for _ in 0..<60 { show.step(dt: 1.0 / 30, width: 1440, height: 900, launching: true) }
        XCTAssertFalse(show.sparks.isEmpty)
        for _ in 0..<120 { show.step(dt: 1.0 / 30, width: 1440, height: 900, launching: false) }
        XCTAssertTrue(show.sparks.isEmpty)
    }

    func testFirefliesStayLow() {
        for i in 0..<12 {
            for t in stride(from: 0.0, to: 600, by: 7.3) {
                let state = Fireflies.state(index: i, time: t)
                XCTAssertLessThan(state.position.y, 0.45)
                XCTAssertGreaterThanOrEqual(state.glow, 0)
            }
        }
    }
}
