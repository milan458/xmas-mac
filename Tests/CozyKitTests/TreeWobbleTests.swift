import XCTest
@testable import CozyKit

final class TreeWobbleTests: XCTestCase {
    private let base = SIMD2<Double>(300, 500)

    /// Runs `seconds` with the window's sideways speed given by `velocity(t)`, the floor at `floorY`.
    /// Returns the furthest lean and where it landed, if it did.
    @discardableResult
    private func run(_ tree: inout TreeWobble, seconds: Double, from t0: Double = 0, floorY: Double = 0,
                     bounds: ClosedRange<Double> = -.infinity...(.infinity),
                     velocity: (Double) -> Double = { _ in 0 }) -> (maxLean: Double, landed: SIMD2<Double>?) {
        let dt = 1.0 / 60
        var lean = 0.0
        var landed: SIMD2<Double>?
        var last = velocity(t0)
        var t = t0
        while t < t0 + seconds {
            t += dt
            let v = velocity(t)
            if case .landed(let p)? = tree.step(dt: dt, acceleration: SIMD2((v - last) / dt, 0), floorY: floorY,
                                                 bounds: bounds, now: t) {
                landed = p
            }
            last = v
            lean = max(lean, abs(tree.angle))
        }
        return (lean, landed)
    }

    func testDraggingTheWindowOnlyMakesItWobble() {
        var tree = TreeWobble(height: 170)
        // Off at 1500 points a second and stopped dead: it rocks, but stays up.
        let r = run(&tree, seconds: 4) { t in t > 0.2 && t < 1 ? 1500 : 0 }
        XCTAssertGreaterThan(r.maxLean, 0.05, "it rocks")
        XCTAssertLessThanOrEqual(r.maxLean, TreeWobble.maxWobble + 1e-9)
        XCTAssertTrue(tree.isStanding)
        XCTAssertEqual(tree.angle, 0, accuracy: 0.01, "and settles upright")
    }

    func testAShakeThrowsItOffTheWindowAndItGetsUpWhereItLanded() {
        var tree = TreeWobble(height: 170)
        tree.shaken(velocity: SIMD2(-900, 0), base: base, now: 0)
        guard case .flying = tree.state else { return XCTFail("not thrown off: \(tree.state)") }
        let fall = run(&tree, seconds: 2)
        guard let landed = fall.landed else { return XCTFail("never came down: \(tree.state)") }
        XCTAssertEqual(landed.y, 0, "on the floor below, not the window")
        XCTAssertLessThan(landed.x, base.x, "thrown the way the window went")
        guard case .lying = tree.state else { return XCTFail("not lying where it fell: \(tree.state)") }
        XCTAssertEqual(tree.angle, -.pi / 2, accuracy: 0.001, "on its side, top the way it was thrown")
        run(&tree, seconds: TreeWobble.lieSeconds + 2, from: 2)
        XCTAssertTrue(tree.isStanding, "it gets up again there")
        XCTAssertEqual(tree.angle, 0, accuracy: 0.05)
    }

    func testPickedUpItTrailsThePointerAndLetGoGentlyItLandsStanding() {
        var tree = TreeWobble(height: 170)
        XCTAssertTrue(tree.pickUp(base: base))
        // Carried to the right: it leans back.
        for i in 1...30 { tree.carry(to: base + SIMD2(Double(i) * 10, 0), velocity: SIMD2(600, 0), dt: 1.0 / 60) }
        XCTAssertLessThan(tree.angle, -0.1)
        XCTAssertEqual(tree.loosePosition, base + SIMD2(300, 0))
        tree.letGo(velocity: SIMD2(40, -20))
        guard case .flying(_, _, let tumbling) = tree.state else { return XCTFail("not dropped: \(tree.state)") }
        XCTAssertFalse(tumbling)
        let fall = run(&tree, seconds: 1.5, floorY: 120)
        guard let landed = fall.landed else { return XCTFail("never came down") }
        XCTAssertEqual(landed.y, 120)
        XCTAssertEqual(landed.x, base.x + 300, accuracy: 30, "under where it was let go")
        XCTAssertTrue(tree.isStanding)
        run(&tree, seconds: 3, from: 1.5)
        XCTAssertEqual(tree.angle, 0, accuracy: 0.01)
    }

    func testFlungHardItTumblesAndStaysOnTheScreens() {
        var tree = TreeWobble(height: 170)
        tree.pickUp(base: base)
        tree.letGo(velocity: SIMD2(2400, 300))
        guard case .flying(_, let velocity, let tumbling) = tree.state else { return XCTFail("not thrown") }
        XCTAssertTrue(tumbling)
        XCTAssertLessThanOrEqual(velocity.x, TreeWobble.maxThrow.x)
        let fall = run(&tree, seconds: 2, bounds: 0...400)
        guard let landed = fall.landed else { return XCTFail("never came down") }
        XCTAssertLessThanOrEqual(landed.x, 400, "it stays on the screens")
        guard case .lying = tree.state else { return XCTFail("not lying: \(tree.state)") }
    }

    func testItsWindowGoingAwayDropsItUpright() {
        var tree = TreeWobble(height: 170)
        tree.drop(from: base)
        XCTAssertFalse(tree.canPickUp, "not while it falls")
        let fall = run(&tree, seconds: 1.5)
        XCTAssertEqual(fall.landed, SIMD2(base.x, 0))
        XCTAssertTrue(tree.isStanding)
        // A tree in the air or in a hand is not thrown by a shake.
        tree.pickUp(base: base)
        tree.shaken(velocity: SIMD2(900, 0), base: base, now: 2)
        guard case .held = tree.state else { return XCTFail("a shake took it from the hand: \(tree.state)") }
    }

    func testAShakeIsTwoQuickReversalsWhileDragging() {
        var shake = ShakeDetector()
        // A steady drag is no shake.
        for i in 0..<30 { XCTAssertFalse(shake.observe(velocity: SIMD2(600, 0), dragging: true, now: Double(i) / 30)) }
        XCTAssertFalse(shake.observe(velocity: SIMD2(-600, 0), dragging: true, now: 1.05), "one reversal")
        XCTAssertTrue(shake.observe(velocity: SIMD2(600, 0), dragging: true, now: 1.2), "the second")
        // Windows that move on their own (Spaces sliding) are never shaken.
        var other = ShakeDetector()
        for i in 0..<10 {
            XCTAssertFalse(other.observe(velocity: SIMD2(i % 2 == 0 ? 2000 : -2000, 0), dragging: false, now: Double(i) / 10))
        }
    }
}

