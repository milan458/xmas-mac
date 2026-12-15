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

    // MARK: Leaves on window tops and the Dock

    /// A window top 400 points wide at y 300, from x 200, in 4-point cells.
    private func windowTop(id: Int = 7, minX: Double = 200, y: Double = 300, visible: [Range<Int>] = [0..<100],
                           catches: Double = 1, velocity: SIMD2<Double> = .zero) -> FlutterFall.Ledge {
        FlutterFall.Ledge(surface: LandingSurface(id: id, minX: minX, y: y, cellWidth: 4, cellCount: 100, visible: visible),
                          catches: catches, velocity: velocity)
    }

    /// Leaves falling for `seconds` over an 800 x 600 screen, then no new ones for a second.
    private func settled(on ledges: [FlutterFall.Ledge], seconds: Double = 20, seed: UInt64 = 5) -> FlutterFall {
        var fall = FlutterFall(maxCount: 40, kinds: 8, sizes: 20...30, fallSpeed: 55, seed: seed)
        for _ in 0..<Int(seconds * 30) { fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 1, ledges: ledges) }
        for _ in 0..<30 { fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0, ledges: ledges) }
        return fall
    }

    func testLeavesSettleOnAWindowTopAndRideAlongWithIt() {
        var fall = settled(on: [windowTop()])
        let perched = fall.particles.filter { $0.perch == 7 }
        XCTAssertFalse(perched.isEmpty)
        for p in perched {
            XCTAssertEqual(p.position.y, 300 + p.size * 0.2, accuracy: 0.001)
            XCTAssertTrue((200..<600).contains(p.position.x))
            XCTAssertNotNil(p.restingFor)
        }
        // None of them stands in mid-air under the window top.
        XCTAssertFalse(fall.particles.contains { $0.restingFor != nil && $0.perch == nil && $0.position.y > 20 })

        // The window moves 50 points right: its leaves go with it.
        let before = Dictionary(uniqueKeysWithValues: fall.particles.enumerated().filter { $0.element.perch == 7 }
            .map { ($0.offset, $0.element.position.x) })
        fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0, ledges: [windowTop(minX: 250)])
        for (index, x) in before {
            XCTAssertEqual(fall.particles[index].perch, 7)
            XCTAssertEqual(fall.particles[index].position.x, x + 50, accuracy: 0.001)
        }

        // Another window in front hides the top: the leaves stay but are not drawn.
        fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0, ledges: [windowTop(minX: 250, visible: [])])
        XCTAssertTrue(fall.particles.filter { $0.perch == 7 }.allSatisfy(\.covered))
        XCTAssertEqual(fall.particles.filter { $0.perch == 7 }.count, before.count)

        // The window closes: they fall.
        fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0, ledges: [])
        XCTAssertFalse(fall.particles.contains { $0.perch != nil })
        XCTAssertEqual(fall.particles.filter { $0.fromLedge == 7 && $0.restingFor == nil }.count, before.count)
    }

    func testOnlySomeLeavesStayOnAWindowTop() {
        let some = settled(on: [windowTop(catches: 0.5)], seconds: 30)
        let all = settled(on: [windowTop(catches: 1)], seconds: 30)
        let none = settled(on: [windowTop(catches: 0)], seconds: 30)
        XCTAssertFalse(none.particles.contains { $0.perch != nil })
        XCTAssertGreaterThan(some.particles.filter { $0.perch != nil }.count, 0)
        XCTAssertGreaterThan(all.particles.filter { $0.perch != nil }.count, some.particles.filter { $0.perch != nil }.count)
        // With some passing it, leaves still reach the floor under the window.
        XCTAssertTrue(some.particles.contains { $0.restingFor != nil && $0.perch == nil && (200..<600).contains($0.position.x) })
    }

    func testThePointerKnocksLeavesOffAWindowTop() {
        let ledge = windowTop()
        var fall = settled(on: [ledge])
        let perched = fall.particles.filter { $0.perch == 7 }.count
        XCTAssertGreaterThan(perched, 0)

        // Along the title bar, under the top edge: nothing moves.
        XCTAssertEqual(fall.brush(from: SIMD2(150, 285), to: SIMD2(650, 285), velocity: SIMD2(300, 0), fast: false), 0)
        XCTAssertEqual(fall.particles.filter { $0.perch == 7 }.count, perched)

        // Slowly along the top of the window, through the leaves: every one of them falls.
        let knocked = fall.particles.indices.filter { fall.particles[$0].perch == 7 }
        XCTAssertEqual(fall.brush(from: SIMD2(150, 304), to: SIMD2(650, 304), velocity: SIMD2(120, 0), fast: false), perched)
        XCTAssertFalse(fall.particles.contains { $0.perch != nil })
        for i in knocked {
            XCTAssertEqual(fall.particles[i].fromLedge, 7)
            XCTAssertNil(fall.particles[i].restingFor)
            XCTAssertGreaterThan(fall.particles[i].gust.y, 0)
        }

        // They fall past the window they came off and end up on the floor. (No new leaves come, and
        // none has rested long enough to fade, so they keep their places in the list.)
        for _ in 0..<(30 * 12) { fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0, ledges: [ledge]) }
        for i in knocked {
            XCTAssertNil(fall.particles[i].perch)
            XCTAssertNotNil(fall.particles[i].restingFor)
            XCTAssertLessThan(fall.particles[i].position.y, 20)
        }
    }

    func testAQuickSweepKicksUpFallenLeaves() {
        var fall = settled(on: [])
        let fallen = fall.particles.indices.filter {
            fall.particles[$0].restingFor != nil && (100..<700).contains(fall.particles[$0].position.x)
        }
        XCTAssertFalse(fallen.isEmpty)
        // A slow pass along the floor leaves them lying.
        XCTAssertEqual(fall.brush(from: SIMD2(100, 8), to: SIMD2(700, 8), velocity: SIMD2(150, 0), fast: false), 0)
        // A quick one kicks every one it passes up and along.
        fall.brush(from: SIMD2(100, 8), to: SIMD2(700, 8), velocity: SIMD2(900, 0), fast: true)
        for i in fallen {
            XCTAssertNil(fall.particles[i].restingFor)
            XCTAssertGreaterThanOrEqual(fall.particles[i].gust.y, 150)
        }
        XCTAssertGreaterThan(fallen.filter { fall.particles[$0].gust.x > 0 }.count, fallen.count / 2)
        // They come back down.
        for _ in 0..<(30 * 10) { fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0) }
        for i in fallen {
            XCTAssertNotNil(fall.particles[i].restingFor)
        }
    }

    func testDraggingAWindowQuicklyShakesItsLeavesOff() {
        var fall = settled(on: [windowTop()])
        let perched = fall.particles.filter { $0.perch == 7 }.count
        XCTAssertGreaterThan(perched, 0)
        // A gentle drag: they ride along.
        fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0,
                  ledges: [windowTop(minX: 205, velocity: SIMD2(150, 0))])
        XCTAssertEqual(fall.particles.filter { $0.perch == 7 }.count, perched)
        // A fling: every leaf lets go and is thrown the way the window went.
        fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0,
                  ledges: [windowTop(minX: 280, velocity: SIMD2(2400, 0))])
        XCTAssertFalse(fall.particles.contains { $0.perch != nil })
        XCTAssertTrue(fall.particles.filter { $0.fromLedge == 7 }.allSatisfy { $0.gust.x > 0 })
    }

    func testLeavesLandOnTheDockNotInFrontOfIt() {
        // The floor holds leaves only either side of the Dock (x 200...600); the Dock's top is at y 70.
        let floor = LandingSurface(id: -1, minX: 0, y: 0, cellWidth: 4, cellCount: 200, visible: [0..<50, 150..<200])
        let dock = FlutterFall.Ledge(surface: LandingSurface(id: -1000, minX: 200, y: 70, cellWidth: 4, cellCount: 100,
                                                             visible: [0..<100]), catches: 0.85)
        var fall = FlutterFall(maxCount: 40, kinds: 8, sizes: 20...30, fallSpeed: 55, seed: 9)
        for _ in 0..<(30 * 25) {
            fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 1, ledges: [dock], floor: floor)
        }
        XCTAssertTrue(fall.particles.contains { $0.perch == -1000 })
        XCTAssertTrue(fall.particles.contains { $0.restingFor != nil && $0.perch == nil })
        // Nothing lies over the Dock's icons; leaves that miss its top fall on off the screen.
        XCTAssertFalse(fall.particles.contains {
            $0.restingFor != nil && $0.perch == nil && $0.position.x > 204 && $0.position.x < 596
        })
        XCTAssertTrue(fall.particles.allSatisfy { $0.position.y > -$0.size * 2 })
    }

    func testTheLeafBlowerTakesLeavesOffTheDock() {
        let dock = FlutterFall.Ledge(surface: LandingSurface(id: -1000, minX: 200, y: 70, cellWidth: 4, cellCount: 100,
                                                             visible: [0..<100]), catches: 1)
        var fall = settled(on: [dock])
        XCTAssertTrue(fall.particles.contains { $0.perch == -1000 && $0.position.x > 300 })
        fall.blow(nozzle: SIMD2(280, 12), direction: 1, reach: 170, strength: 240)
        let blown = fall.particles.filter { $0.blown && $0.fromLedge == -1000 }
        XCTAssertFalse(blown.isEmpty)
        XCTAssertTrue(blown.allSatisfy { $0.perch == nil && $0.restingFor == nil })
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
