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

    func testLeafBlowerSendsLeavesAway() {
        var fall = FlutterFall(maxCount: 30, kinds: 8, sizes: 20...30, fallSpeed: 55, seed: 11)
        // Let leaves fall and settle, then stop new ones.
        for _ in 0..<900 { fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 1) }
        for _ in 0..<60 { fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0) }
        let resting = fall.particles.filter { $0.restingFor != nil }
        XCTAssertFalse(resting.isEmpty)
        // Nothing behind the nozzle is touched.
        let behind = fall.particles.filter { $0.position.x < 300 }.count
        let caught = fall.blow(nozzle: SIMD2(400, 10), direction: 1, reach: 160, strength: 260)
        XCTAssertEqual(caught, fall.particles.filter(\.blown).count)
        XCTAssertTrue(fall.particles.filter(\.blown).allSatisfy { $0.restingFor == nil && $0.gust.x > 0 && $0.gust.y > 0 })
        XCTAssertEqual(fall.particles.filter { $0.position.x < 300 && !$0.blown }.count, behind)
        // Keep blowing along the floor to the right edge: the leaves end up off the screen, not wrapped round.
        var x = 400.0
        for _ in 0..<600 {
            fall.blow(nozzle: SIMD2(x, 10), direction: 1, reach: 160, strength: 260)
            fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0)
            x = min(900, x + 4)
        }
        XCTAssertFalse(fall.particles.contains { $0.blown && $0.position.x > 0 && $0.position.x < 400 })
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
