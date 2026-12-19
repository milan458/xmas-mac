import XCTest
@testable import CozyKit

final class PlayTests: XCTestCase {
    func testSlowMovesAreNotFlicks() {
        XCTAssertNil(Throwing.launch(pointerVelocity: SIMD2(200, 100)))
        let v = Throwing.launch(pointerVelocity: SIMD2(3000, 0))
        XCTAssertNotNil(v)
        XCTAssertEqual(v!.x, Throwing.maxSpeed, accuracy: 0.001)
    }

    func testAimedBallArrives() {
        let a = SIMD2<Double>(100, 50), b = SIMD2<Double>(700, 80)
        var p = Projectile(position: a, velocity: Throwing.aim(from: a, to: b, time: 1.2), radius: 6, owner: .pointer)
        // No drag in the aim, so allow a little shortfall from the slight air drag.
        for _ in 0..<1200 { Throwing.step(&p, dt: 0.001) }
        XCTAssertEqual(p.position.y, b.y, accuracy: 4)
        XCTAssertEqual(p.position.x, b.x, accuracy: 70)
    }

    func testHitTest() {
        let p = Projectile(position: SIMD2(105, 50), velocity: .zero, radius: 6, owner: .pointer)
        XCTAssertTrue(Throwing.hits(p, minX: 110, minY: 0, width: 50, height: 100))
        XCTAssertFalse(Throwing.hits(p, minX: 120, minY: 0, width: 50, height: 100))
    }

    func testFoxStealsTheScarfAndLeaves() {
        var fox = FoxRun(targetX: 300, screenMinX: 0, screenMaxX: 1000)
        // The snowman is on the left, so the fox comes from the right.
        XCTAssertGreaterThan(fox.x, 1000)
        var events: [FoxRun.Event] = []
        for _ in 0..<4000 {
            if let e = fox.step(dt: 1.0 / 60, targetX: 300) {
                events.append(e)
                if case .escaped = e { break }
            }
        }
        XCTAssertEqual(events, [.grabbedScarf, .escaped(withScarf: true)])
    }

    func testFoxReachesTheSnowmanQuickly() {
        // A wide screen: the snowman far from where the fox comes in.
        var fox = FoxRun(targetX: 200, screenMinX: 0, screenMaxX: 3000)
        var time = 0.0
        while fox.phase == .sneaking, time < 30 {
            _ = fox.step(dt: 1.0 / 60, targetX: 200)
            time += 1.0 / 60
        }
        XCTAssertLessThanOrEqual(time, FoxRun.maxSneakTime + 0.1)
        XCTAssertGreaterThanOrEqual(fox.sneakPace, FoxRun.sneakSpeed)
    }

    func testHitFoxDropsTheScarf() {
        var fox = FoxRun(targetX: 300, screenMinX: 0, screenMaxX: 1000)
        while fox.step(dt: 1.0 / 60, targetX: 300) != .grabbedScarf {}
        XCTAssertTrue(fox.carryingScarf)
        XCTAssertEqual(fox.hit(), .droppedScarf)
        XCTAssertNil(fox.hit())
        var last: FoxRun.Event?
        for _ in 0..<2000 {
            if let e = fox.step(dt: 1.0 / 60, targetX: 300) { last = e; break }
        }
        XCTAssertEqual(last, .escaped(withScarf: false))
    }

    func testGingerbreadManIsCaughtAfterThreeTouches() {
        var man = GingerbreadRun(minX: 0, maxX: 1200)
        let size = SIMD2<Double>(50, 64)
        var caught = false
        for _ in 0..<6000 {
            // Chase him: keep the pointer on him.
            let pointer = SIMD2(man.x, 20 + man.lift + 30)
            if man.step(dt: 1.0 / 60, pointer: pointer, baseY: 20, size: size) == .caught { caught = true; break }
        }
        XCTAssertTrue(caught)
    }

    func testGingerbreadManStaysOnScreenThenLeaves() {
        var man = GingerbreadRun(minX: 0, maxX: 800)
        var left = false
        for i in 0..<Int(GingerbreadRun.life * 60 + 60 * 20) {
            if man.step(dt: 1.0 / 60, pointer: nil, baseY: 0, size: SIMD2(50, 64)) == .left { left = true; break }
            if Double(i) / 60 > 3, !man.leaving { XCTAssert((0...800).contains(man.x)) }
        }
        XCTAssertTrue(left)
    }

    func testIciclesGrowWhileAwayAndMelt() {
        var g = 0.0
        for _ in 0..<100 { g = Icicles.step(growth: g, idleSeconds: 10, dt: 1) }
        XCTAssertEqual(g, 0)
        for _ in 0..<Int(Icicles.growTime) { g = Icicles.step(growth: g, idleSeconds: 200, dt: 1) }
        XCTAssertEqual(g, 1, accuracy: 0.01)
        for _ in 0..<Int(Icicles.meltTime) + 1 { g = Icicles.step(growth: g, idleSeconds: 0, dt: 1) }
        XCTAssertEqual(g, 0)
    }

    func testIcicleLayoutIsStableAndInside() {
        let a = Icicles.layout(width: 900, maxHeight: 60, seed: 4)
        XCTAssertEqual(a, Icicles.layout(width: 900, maxHeight: 60, seed: 4))
        XCTAssertGreaterThan(a.count, 6)
        for spot in a {
            XCTAssert((0...900).contains(spot.x))
            XCTAssertEqual(Icicles.size(spot, growth: 1), 1, accuracy: 1e-9)
            XCTAssertEqual(Icicles.size(spot, growth: 0), 0)
        }
    }

    func testSkatersStayOnTheRinkAndArePushed() {
        var rink = Rink(width: 600, kinds: 4, seed: 7)
        for _ in 0..<3000 {
            rink.step(dt: 1.0 / 60, width: 600, pointerX: nil, pointerVelocityX: 0, skaterWidth: 40)
            for s in rink.skaters { XCTAssert((0...600).contains(s.x)) }
        }
        let first = rink.skaters[0]
        rink.step(dt: 1.0 / 60, width: 600, pointerX: first.x, pointerVelocityX: first.velocity > 0 ? -500 : 500, skaterWidth: 40)
        XCTAssertGreaterThan(abs(rink.skaters[0].velocity), 300)
    }

    func testLightShowLevelsAreInRangeAndChange() {
        var seen = Set<Int>()
        for t in stride(from: 0.0, to: 120, by: 0.37) {
            seen.insert(LightShow.pattern(at: t))
            for i in 0..<20 {
                let v = LightShow.level(index: i, count: 20, time: t)
                XCTAssert((0...1).contains(v))
            }
        }
        XCTAssertEqual(seen.count, LightShow.patternCount)
    }

    func testDressUpFiles() {
        XCTAssertEqual(SnowmanScarf.red.file, "scarf")
        XCTAssertEqual(SnowmanScarf.blue.file, "scarf_blue")
        XCTAssertNil(SnowmanScarf.none.file)
        XCTAssertNil(SnowmanHolding.nothing.file)
    }

    func testNewSnowmenSpreadOut() {
        var rng = SplitMix64(seed: 3)
        XCTAssertEqual(SnowmanSpot.fraction(avoiding: [], using: &rng), SnowmanSpot.preferred)
        var taken: [Double] = []
        for _ in 0..<4 {
            let spot = SnowmanSpot.fraction(avoiding: taken, using: &rng)
            XCTAssertGreaterThanOrEqual(spot, SnowmanSpot.edge)
            XCTAssertLessThanOrEqual(spot, 1 - SnowmanSpot.edge)
            for other in taken { XCTAssertGreaterThan(abs(spot - other), 0.15) }
            taken.append(spot)
        }
        // The second goes well away from the first, not next to it.
        XCTAssertGreaterThan(abs(taken[1] - taken[0]), 0.4)
    }
}

final class RopeVisitTests: XCTestCase {
    func testSantaComesDownGivesAPresentAndLeaves() {
        var visit = RopeVisit(x: 500, top: 1000, stop: 600)
        var released = 0
        var lowest = Double.infinity
        for _ in 0..<(60 * 60) {
            if visit.step(dt: 1.0 / 60) == .releasePresent { released += 1 }
            if let h = visit.santaTop { lowest = min(lowest, h) }
            XCTAssertLessThanOrEqual(visit.ropeEnd, 1000)
            if visit.phase == .done { break }
        }
        XCTAssertEqual(visit.phase, .done)
        XCTAssertEqual(released, 1)
        XCTAssertEqual(lowest, 600, accuracy: 0.001)
        XCTAssertNil(visit.santaTop)
    }
}
