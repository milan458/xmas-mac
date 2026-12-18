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

    func testThePointerPassingOverABallLeavesItBe() {
        var system = SnowballSystem()
        system.add(at: SIMD2(280, 411), radius: 10, seed: 0)
        var collected: Float = 0
        run(&system, seconds: 0.2, surfaces: [ground, window], collected: &collected)
        let x = system.balls[0].position.x
        // A quick sweep right through it: it only moves when it is picked up.
        run(&system, seconds: 0.1, surfaces: [ground, window], pointer: SIMD2(280, 411),
            pointerVelocity: SIMD2(900, 0), snow: 3, collected: &collected)
        XCTAssertEqual(system.balls[0].position.x, x, accuracy: 0.01)
        XCTAssertEqual(system.balls[0].velocity.x, 0)
    }

    func testABallRollingOffAWindowBreaksWhereItLands() {
        var system = SnowballSystem()
        let id = system.add(at: SIMD2(280, 411), radius: 10, seed: 0)
        var collected: Float = 0
        run(&system, seconds: 0.2, surfaces: [ground, window], collected: &collected)
        system.bat(id: id, velocity: SIMD2(300, 0))
        run(&system, seconds: 0.5, surfaces: [ground, window], snow: 3, collected: &collected)
        XCTAssertGreaterThan(collected, 0, "it picked up snow on the way")
        run(&system, seconds: 2, surfaces: [ground, window], collected: &collected)
        XCTAssertTrue(system.balls.isEmpty, "broken on landing")
        let broken = system.takeBroken()
        XCTAssertEqual(broken.map(\.id), [id])
        XCTAssertGreaterThan(broken[0].position.x, 300)
        XCTAssertLessThan(broken[0].bottom, 5, "on the ground")
        XCTAssertTrue(system.takeBroken().isEmpty, "reported once")
    }

    func testABallOnTheGroundDoesNotBreak() {
        var system = SnowballSystem()
        let id = system.add(at: SIMD2(50, 300), radius: 10, seed: 0)
        var collected: Float = 0
        run(&system, seconds: 2, surfaces: [ground], collected: &collected)
        system.bat(id: id, velocity: SIMD2(200, 300))
        run(&system, seconds: 2, surfaces: [ground], collected: &collected)
        XCTAssertEqual(system.balls.count, 1)
        XCTAssertTrue(system.takeBroken().isEmpty)
    }

    func testBreakingASnowmanTakesTheWholeStack() {
        var system = SnowballSystem()
        let bottom = system.add(at: SIMD2(200, 40), radius: 30, seed: 0)
        system.add(at: SIMD2(200, 120), radius: 22, seed: 0.3)
        system.add(at: SIMD2(200, 200), radius: 15, seed: 0.6)
        let other = system.add(at: SIMD2(400, 40), radius: 12, seed: 0.9)
        var collected: Float = 0
        run(&system, seconds: 2, surfaces: [ground], collected: &collected)
        XCTAssertEqual(system.snowmen.count, 1)
        XCTAssertEqual(system.breakStack(from: bottom).count, 3)
        XCTAssertEqual(system.balls.map(\.id), [other])
    }

    /// docs/CHANGE_PLAN.md, 2.4: a ball (or a snowman) on a window moves with the window when it is dragged.
    func testABallOnADraggedWindowMovesWithIt() {
        var system = SnowballSystem()
        system.add(at: SIMD2(150, 430), radius: 12, seed: 0)
        system.add(at: SIMD2(150, 470), radius: 9, seed: 0.5)
        var collected: Float = 0
        run(&system, seconds: 1, surfaces: [ground, window], collected: &collected)
        XCTAssertEqual(system.balls[0].support, .surface(7))
        XCTAssertEqual(system.balls[1].support, .ball(system.balls[0].id))
        let startX = system.balls[0].position.x
        // Drag the window 300 points right and 150 up over half a second.
        var moved = window
        for step in 1...30 {
            moved.minX = window.minX + 10 * Double(step)
            moved.y = window.y + 5 * Double(step)
            run(&system, seconds: 1.0 / 60, surfaces: [ground, moved], collected: &collected)
        }
        XCTAssertEqual(system.balls[0].support, .surface(7), "still on the window")
        XCTAssertEqual(system.balls[0].position.x, startX + 300, accuracy: 0.5)
        XCTAssertEqual(system.balls[0].bottom, moved.y, accuracy: 2)
        XCTAssertEqual(system.balls[1].position.x, system.balls[0].position.x, accuracy: 0.01, "the stack comes too")
    }

    func testAShakeThrowsTheBallsOff() {
        var system = SnowballSystem()
        system.add(at: SIMD2(150, 430), radius: 12, seed: 0)
        system.add(at: SIMD2(150, 470), radius: 9, seed: 0.5)
        var collected: Float = 0
        run(&system, seconds: 1, surfaces: [ground, window], collected: &collected)
        system.knockOff(surface: 7, windowVelocity: SIMD2(2000, 0))
        XCTAssertNil(system.balls[0].support)
        // The window keeps the stack from landing back on it: it has moved away.
        var gone = window
        gone.minX = 2000
        run(&system, seconds: 2, surfaces: [ground, gone], collected: &collected)
        // Off a window, they break where they come down, the stack with them.
        XCTAssertTrue(system.balls.isEmpty)
        let broken = system.takeBroken()
        XCTAssertEqual(broken.count, 2)
        XCTAssertGreaterThan(broken[0].position.x, 150, "thrown the way the window moved")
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

    func testThePloughBreaksUpASnowmanAndTakesEveryPiece() {
        var system = SnowballSystem()
        system.add(at: SIMD2(300, 40), radius: 34, seed: 0)
        system.add(at: SIMD2(303, 160), radius: 25, seed: 0.3)
        system.add(at: SIMD2(298, 260), radius: 18, seed: 0.6)
        var collected: Float = 0
        run(&system, seconds: 2, surfaces: [ground], collected: &collected)
        XCTAssertEqual(system.snowmen.count, 1)

        // The blade sweeps right at the plough's speed; whatever it reaches is taken.
        var blade = 0.0
        var taken: [Snowball] = []
        for _ in 0..<(60 * 6) {
            let next = blade + 170.0 / 60
            let hit = system.plough(fromX: blade, toX: next, direction: 1, isGround: { $0 < 0 })
            if taken.isEmpty, !hit.isEmpty {
                // The first hit is the bottom ball alone: the rest topple, so it is no snowman any more.
                XCTAssertEqual(hit.count, 1)
                XCTAssertEqual(hit[0].radius, 34, accuracy: 1)
                XCTAssertTrue(system.snowmen.isEmpty)
                XCTAssertTrue(system.balls.allSatisfy { $0.support == nil })
            }
            taken += hit
            blade = next
            run(&system, seconds: 1.0 / 60, surfaces: [ground], collected: &collected)
        }
        XCTAssertEqual(taken.count, 3)
        XCTAssertTrue(system.isEmpty)
    }

    func testASnowmanByTheFireMeltsHeadFirst() {
        var system = SnowballSystem()
        system.add(at: SIMD2(300, 40), radius: 34, seed: 0)
        system.add(at: SIMD2(303, 160), radius: 25, seed: 0.3)
        system.add(at: SIMD2(298, 260), radius: 18, seed: 0.6)
        system.add(at: SIMD2(900, 40), radius: 20, seed: 0.9)   // far from the fire
        var collected: Float = 0
        run(&system, seconds: 2, surfaces: [ground], collected: &collected)
        XCTAssertEqual(system.snowmen.count, 1)
        let fire = SIMD2(400.0, 30), far = system.balls[3].id

        var order: [Double] = []
        var seconds = 0.0
        while system.balls.count > 1, seconds < 600 {
            let gone = system.melt(near: fire, halfWidth: 50, reach: 150, rate: 0.35, dt: 0.1)
            order += gone.map(\.radius)
            run(&system, seconds: 0.1, surfaces: [ground], collected: &collected)
            seconds += 0.1
            if !gone.isEmpty, system.balls.count > 1 {
                // What was above a melted ball drops and lands on what is left.
                run(&system, seconds: 1, surfaces: [ground], collected: &collected)
                XCTAssertTrue(system.balls.allSatisfy { $0.support != nil })
            }
        }
        XCTAssertEqual(order.count, 3, "the snowman melts away entirely")
        XCTAssertGreaterThan(seconds, 40, "slowly, not at once")
        // The ball far from the fire is untouched.
        XCTAssertEqual(system.balls.map(\.id), [far])
        XCTAssertEqual(system.balls[0].radius, 20, accuracy: 0.001)
    }

    func testACarriedBallDoesNotMelt() {
        var system = SnowballSystem()
        system.add(at: SIMD2(400, 40), radius: 10, seed: 0)
        XCTAssertTrue(system.grab(at: SIMD2(400, 40)))
        XCTAssertTrue(system.melt(near: SIMD2(400, 30), halfWidth: 50, reach: 150, rate: 100, dt: 1).isEmpty)
        XCTAssertEqual(system.balls[0].radius, 10)
    }

    func testThePloughLeavesBallsOnWindowsAlone() {
        var system = SnowballSystem()
        system.add(at: SIMD2(150, 440), radius: 20, seed: 0)
        var collected: Float = 0
        run(&system, seconds: 2, surfaces: [ground, window], collected: &collected)
        XCTAssertEqual(system.balls.first?.support, .surface(7))
        XCTAssertTrue(system.plough(fromX: 0, toX: 1000, direction: 1, isGround: { $0 < 0 }).isEmpty)
        XCTAssertEqual(system.balls.count, 1)
    }

    func testBallsFallingOffTheScreenAreRemoved() {
        var system = SnowballSystem()
        system.add(at: SIMD2(5000, 300), radius: 10, seed: 0)
        var collected: Float = 0
        run(&system, seconds: 2, surfaces: [ground], collected: &collected)
        XCTAssertTrue(system.isEmpty)
    }

    // MARK: Picking up and stacking

    /// Steps with the pointer moving in a straight line from `from` to `to`.
    private func drag(_ system: inout SnowballSystem, from: SIMD2<Double>, to: SIMD2<Double>, seconds: Double,
                      surfaces: [LandingSurface], snow: Float = 0, collected: inout Float) {
        let frames = Int(seconds * 60)
        var taken: Float = 0
        for frame in 1...frames {
            let t = Double(frame) / Double(frames)
            let pointer = from + (to - from) * t
            system.step(dt: 1.0 / 60, surfaces: surfaces, surfaceTop: { _, _ in 0 }, pointer: pointer,
                        pointerVelocity: (to - from) / seconds, floorY: -100,
                        collect: { _, from, to in let area = snow * Float(to - from) * 2; taken += area; return area })
        }
        collected += taken
    }

    private func settledBall(_ system: inout SnowballSystem, x: Double, radius: Double) -> Int {
        let id = system.add(at: SIMD2(x, radius + 40), radius: radius, seed: 0)
        var collected: Float = 0
        run(&system, seconds: 1, surfaces: [ground], collected: &collected)
        return id
    }

    private func ball(_ system: SnowballSystem, _ id: Int) -> Snowball {
        system.balls.first { $0.id == id }!
    }

    func testAPickedUpBallFollowsThePointer() {
        var system = SnowballSystem()
        let id = settledBall(&system, x: 100, radius: 12)
        let start = ball(system, id).position
        XCTAssertEqual(system.ball(at: start + SIMD2(5, 5)), id)
        XCTAssertNil(system.ball(at: start + SIMD2(40, 0)))
        XCTAssertTrue(system.grab(at: start + SIMD2(3, 2)))
        XCTAssertEqual(system.heldID, id)
        var collected: Float = 0
        drag(&system, from: start + SIMD2(3, 2), to: SIMD2(303, 202), seconds: 0.5, surfaces: [ground], collected: &collected)
        run(&system, seconds: 0.3, surfaces: [ground], pointer: SIMD2(303, 202), collected: &collected)
        XCTAssertEqual(ball(system, id).position.x, 300, accuracy: 1)
        XCTAssertEqual(ball(system, id).position.y, 200, accuracy: 1)
        XCTAssertEqual(ball(system, id).support, .held)
        // Let go in the air: it falls to the ground.
        XCTAssertNil(system.release())
        XCTAssertNil(system.heldID)
        run(&system, seconds: 1.5, surfaces: [ground], collected: &collected)
        XCTAssertEqual(ball(system, id).support, .surface(-1))
    }

    func testPutDownOnAnotherBallItStaysOnTop() {
        var system = SnowballSystem()
        let base = settledBall(&system, x: 100, radius: 30)
        let small = settledBall(&system, x: 300, radius: 20)
        let grabAt = ball(system, small).position
        XCTAssertTrue(system.grab(at: grabAt))
        var collected: Float = 0
        // Over the big ball, a little off its middle and overlapping it.
        let over = SIMD2(108.0, ball(system, base).top + 12)
        drag(&system, from: grabAt, to: over, seconds: 0.5, surfaces: [ground], collected: &collected)
        run(&system, seconds: 0.4, surfaces: [ground], pointer: over, collected: &collected)
        XCTAssertEqual(system.dropTarget(for: small), base)
        XCTAssertEqual(system.release(), base)
        run(&system, seconds: 0.5, surfaces: [ground], collected: &collected)
        XCTAssertEqual(ball(system, small).support, .ball(base))
        XCTAssertEqual(ball(system, small).position.x, ball(system, base).position.x, accuracy: 0.01)
    }

    func testThreeStackedByHandMakeASnowmanThatCanBeCarried() {
        var system = SnowballSystem()
        let bottom = settledBall(&system, x: 100, radius: 32)
        let middle = settledBall(&system, x: 250, radius: 24)
        let head = settledBall(&system, x: 400, radius: 16)
        var collected: Float = 0
        for (id, base) in [(middle, bottom), (head, middle)] {
            let from = ball(system, id).position
            XCTAssertTrue(system.grab(at: from))
            // Let go well above it: it drops straight down onto it.
            let above = SIMD2(ball(system, base).position.x + 10, ball(system, base).top + 120)
            drag(&system, from: from, to: above, seconds: 0.4, surfaces: [ground], collected: &collected)
            run(&system, seconds: 0.4, surfaces: [ground], pointer: above, collected: &collected)
            XCTAssertEqual(system.release(), base)
            run(&system, seconds: 1, surfaces: [ground], collected: &collected)
        }
        XCTAssertEqual(system.snowmen, [[bottom, middle, head]])
        // Nothing more goes on its head.
        let extra = settledBall(&system, x: 600, radius: 10)
        XCTAssertTrue(system.grab(at: ball(system, extra).position))
        let overHead = SIMD2(ball(system, head).position.x, ball(system, head).top + 30)
        drag(&system, from: ball(system, extra).position, to: overHead, seconds: 0.4, surfaces: [ground], collected: &collected)
        run(&system, seconds: 0.4, surfaces: [ground], pointer: overHead, collected: &collected)
        XCTAssertNil(system.dropTarget(for: extra))
        system.release()
        run(&system, seconds: 1.5, surfaces: [ground], collected: &collected)
        XCTAssertNotEqual(ball(system, extra).support, .ball(head))

        // Carried by its bottom ball, it stays a snowman, and lands as one.
        let at = ball(system, bottom).position
        XCTAssertTrue(system.grab(at: at))
        drag(&system, from: at, to: SIMD2(700, 250), seconds: 1, surfaces: [ground], collected: &collected)
        run(&system, seconds: 0.4, surfaces: [ground], pointer: SIMD2(700, 250), collected: &collected)
        XCTAssertEqual(system.snowmen, [[bottom, middle, head]])
        XCTAssertGreaterThan(ball(system, head).position.y, 300)
        XCTAssertNil(system.release())
        run(&system, seconds: 2, surfaces: [ground], collected: &collected)
        XCTAssertEqual(ball(system, bottom).support, .surface(-1))
        XCTAssertEqual(system.snowmen, [[bottom, middle, head]])
    }

    func testABigBallDoesNotStayOnASmallOne() {
        var system = SnowballSystem()
        let small = settledBall(&system, x: 100, radius: 12)
        let big = settledBall(&system, x: 300, radius: 30)
        XCTAssertTrue(system.grab(at: ball(system, big).position))
        let above = SIMD2(100.0, 150)
        var collected: Float = 0
        drag(&system, from: ball(system, big).position, to: above, seconds: 0.4, surfaces: [ground], collected: &collected)
        run(&system, seconds: 0.4, surfaces: [ground], pointer: above, collected: &collected)
        XCTAssertNil(system.dropTarget(for: big))
        XCTAssertNil(system.release())
        run(&system, seconds: 2, surfaces: [ground], collected: &collected)
        XCTAssertEqual(ball(system, big).support, .surface(-1))
        XCTAssertEqual(ball(system, small).support, .surface(-1))
        XCTAssertTrue(system.snowmen.isEmpty)
    }

    func testAFlickThrowsTheBallInsteadOfPuttingItDown() {
        var system = SnowballSystem()
        let base = settledBall(&system, x: 100, radius: 30)
        let other = settledBall(&system, x: 300, radius: 15)
        let from = ball(system, other).position
        XCTAssertTrue(system.grab(at: from))
        var collected: Float = 0
        // A fast move that ends over the big ball.
        drag(&system, from: from, to: SIMD2(100, 140), seconds: 0.12, surfaces: [ground], collected: &collected)
        XCTAssertGreaterThan(ball(system, other).velocity.x.magnitude, SnowballSystem.placeSpeed)
        XCTAssertNil(system.release())
        XCTAssertLessThan(ball(system, other).velocity.x, 0)
        _ = base
    }

    func testCarriedAlongTheDriftItRollsUpSnow() {
        var system = SnowballSystem()
        let id = settledBall(&system, x: 100, radius: 10)
        XCTAssertTrue(system.grab(at: ball(system, id).position))
        var collected: Float = 0
        // Pressed down into the snow and moved along it.
        drag(&system, from: SIMD2(100, -20), to: SIMD2(600, -20), seconds: 1.5, surfaces: [ground], snow: 3,
             collected: &collected)
        XCTAssertGreaterThan(collected, 0)
        XCTAssertGreaterThan(ball(system, id).radius, 14)
        XCTAssertEqual(ball(system, id).bottom, -ball(system, id).radius * 0.06, accuracy: 0.01)
        XCTAssertNotEqual(ball(system, id).roll, 0)
    }

    func testASlowPointerStopsOnABallWithoutPushingIt() {
        var system = SnowballSystem()
        let id = settledBall(&system, x: 100, radius: 12)
        var collected: Float = 0
        run(&system, seconds: 0.2, surfaces: [ground], pointer: SIMD2(92, 11), pointerVelocity: SIMD2(100, 0),
            collected: &collected)
        XCTAssertEqual(ball(system, id).velocity.x, 0)
        XCTAssertEqual(ball(system, id).position.x, 100, accuracy: 0.01)
    }

    func testClearingLetsGo() {
        var system = SnowballSystem()
        let id = settledBall(&system, x: 100, radius: 12)
        XCTAssertTrue(system.grab(at: ball(system, id).position))
        system.removeAll()
        XCTAssertNil(system.heldID)
        XCTAssertFalse(system.grab(at: SIMD2(100, 12)))
    }

    func testTheFoxHoldsABallThenKicksItOff() {
        var system = SnowballSystem()
        let id = system.add(at: SIMD2(50, 300), radius: 12, seed: 0)
        var collected: Float = 0
        run(&system, seconds: 1, surfaces: [ground], collected: &collected)
        // Held in his paws it stays put, off the ground, however long he holds it.
        for _ in 0..<60 {
            system.cradle(id: id, at: SIMD2(60, 40))
            system.step(dt: 1.0 / 60, surfaces: [ground], surfaceTop: { _, _ in 0 }, pointer: nil,
                        pointerVelocity: .zero, floorY: -100, collect: { _, _, _ in 0 })
        }
        XCTAssertEqual(system.balls[0].support, .fox)
        XCTAssertEqual(system.balls[0].position.y, 40, accuracy: 0.01)
        // Kicked off, it flies up and comes down on the ground.
        system.bat(id: id, velocity: SIMD2(150, 400))
        XCTAssertNil(system.balls[0].support)
        run(&system, seconds: 0.2, surfaces: [ground], collected: &collected)
        XCTAssertGreaterThan(system.balls[0].position.y, 40)
        run(&system, seconds: 2, surfaces: [ground], collected: &collected)
        XCTAssertEqual(system.balls[0].support, .surface(-1))
    }

    func testABallTheFoxStopsHoldingFalls() {
        var system = SnowballSystem()
        let id = system.add(at: SIMD2(50, 12), radius: 12, seed: 0)
        system.cradle(id: id, at: SIMD2(50, 60))
        var collected: Float = 0
        run(&system, seconds: 1.5, surfaces: [ground], collected: &collected)
        XCTAssertEqual(system.balls[0].support, .surface(-1))
        // Picked up with the pointer, he can't take it.
        XCTAssertTrue(system.grab(at: system.balls[0].position))
        system.cradle(id: id, at: SIMD2(50, 60))
        XCTAssertEqual(system.balls[0].support, .held)
    }
}
