import XCTest
@testable import CozyKit

final class RainSplashTests: XCTestCase {
    func testRainSplashesAlongTheEdgesAndDripsOffTheCorners() {
        var splashes = RainSplashes(seed: 1)
        let edge = RainSplashes.Edge(minX: 100, maxX: 900, y: 500, dripsLeft: true, dripsRight: true)
        var dripXs: Set<Int> = []
        for _ in 0..<120 {
            splashes.step(dt: 1.0 / 60, edges: [edge], intensity: 1, raining: true, floorY: -20)
            for drop in splashes.droplets {
                if drop.isDrip {
                    dripXs.insert(drop.position.x < 500 ? 0 : 1)
                    XCTAssertLessThanOrEqual(drop.position.y, 500)
                } else {
                    // Thrown up from the edge, never below it.
                    XCTAssertGreaterThanOrEqual(drop.position.y, 499)
                    XCTAssertTrue((60.0...940).contains(drop.position.x))
                }
            }
            XCTAssertTrue(splashes.rings.allSatisfy { $0.position.y == 500 && (100...900).contains($0.position.x) })
        }
        XCTAssertFalse(splashes.rings.isEmpty)
        XCTAssertFalse(splashes.droplets.isEmpty)
        XCTAssertEqual(dripXs, [0, 1], "water runs off both ends")
    }

    func testSplashesStopAndClearWhenTheRainStops() {
        var splashes = RainSplashes(seed: 2)
        let edge = RainSplashes.Edge(minX: 0, maxX: 1000, y: 0)
        for _ in 0..<30 { splashes.step(dt: 1.0 / 60, edges: [edge], intensity: 1, raining: true, floorY: -20) }
        XCTAssertFalse(splashes.isEmpty)
        for _ in 0..<240 { splashes.step(dt: 1.0 / 60, edges: [edge], intensity: 1, raining: false, floorY: -20) }
        XCTAssertTrue(splashes.isEmpty)
    }

    func testHeavierRainSplashesMore() {
        func rings(_ intensity: Double) -> Int {
            var splashes = RainSplashes(seed: 3)
            var total = 0
            let edge = RainSplashes.Edge(minX: 0, maxX: 2000, y: 0)
            // Rings last about the same time whatever the rain, so the number showing tracks the rate.
            for _ in 0..<600 {
                splashes.step(dt: 1.0 / 60, edges: [edge], intensity: intensity, raining: true, floorY: -20)
                total += splashes.rings.count
            }
            return total
        }
        XCTAssertGreaterThan(rings(1), rings(0.3) * 2)
    }

    func testEdgesFollowTheVisibleRunsAndOnlyWindowCornersDrip() {
        let window = LandingSurface(id: 12, minX: 100, y: 400, cellWidth: 2, cellCount: 100, visible: [0..<30, 60..<100])
        let ground = LandingSurface(id: -1, minX: 0, y: 0, cellWidth: 2, cellCount: 500, visible: [0..<500])
        let edges = RainSplashes.edges(from: [window, ground], isWindow: { $0 >= 0 })
        XCTAssertEqual(edges, [
            RainSplashes.Edge(minX: 100, maxX: 160, y: 400, dripsLeft: true, dripsRight: false),
            RainSplashes.Edge(minX: 220, maxX: 300, y: 400, dripsLeft: false, dripsRight: true),
            RainSplashes.Edge(minX: 0, maxX: 1000, y: 0),
        ])
    }
}
