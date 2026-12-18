import XCTest
@testable import CozyKit

final class TreeWobbleTests: XCTestCase {
    private let base = SIMD2<Double>(300, 500)

    /// Runs `seconds` with the window's sideways speed given by `velocity(t)`.
    @discardableResult
    private func run(_ tree: inout TreeWobble, seconds: Double, from t0: Double = 0,
                     velocity: (Double) -> Double = { _ in 0 }) -> (maxLean: Double, reset: Bool) {
        let dt = 1.0 / 60
        var lean = 0.0, reset = false
        var last = velocity(t0)
        var t = t0
        while t < t0 + seconds {
            t += dt
            let v = velocity(t)
            if tree.step(dt: dt, acceleration: SIMD2((v - last) / dt, 0), floorY: 0, now: t) { reset = true }
            last = v
            lean = max(lean, abs(tree.angle))
        }
        return (lean, reset)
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

    func testAShakeKnocksItOverAwayFromTheMoveAndItIsSetUpAgain() {
        var tree = TreeWobble(height: 170)
        tree.shaken(velocity: SIMD2(900, 0), base: base, now: 0)
        run(&tree, seconds: 1)
        guard case .down = tree.state else { return XCTFail("not lying on the window: \(tree.state)") }
        XCTAssertEqual(tree.angle, -.pi / 2, accuracy: 0.001, "the window went right; it fell left")
        XCTAssertTrue(run(&tree, seconds: TreeWobble.restSeconds + 1, from: 1).reset)
    }

    func testShakenAgainOnceDownItIsThrownOffAndLandsBelow() {
        var tree = TreeWobble(height: 170)
        tree.shaken(velocity: SIMD2(-900, 0), base: base, now: 0)
        run(&tree, seconds: 1)
        tree.shaken(velocity: SIMD2(-900, 0), base: base, now: 1)
        guard case .flying = tree.state else { return XCTFail("not thrown: \(tree.state)") }
        run(&tree, seconds: 2, from: 1)
        guard case .landed(let p, _) = tree.state else { return XCTFail("not landed: \(tree.state)") }
        XCTAssertEqual(p.y, 0)
        XCTAssertLessThan(p.x, base.x, "thrown the way the window went")
        XCTAssertEqual(abs(tree.angle), .pi / 2, accuracy: 0.001, "lying on its side")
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

