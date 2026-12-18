import XCTest
@testable import CozyKit

final class FoxRigTests: XCTestCase {
    func testLegsAtRestKeepTheirDrawnAngles() {
        let body = FoxRig.body(FoxPose())
        for leg in FoxRig.legs {
            let s = FoxRig.solve(leg, FoxPose(), body)
            XCTAssertEqual(s.upper, 0, accuracy: 0.002)
            XCTAssertEqual(s.lower, 0, accuracy: 0.002)
            XCTAssertEqual(s.paw, 0)
        }
    }

    func testRestPoseIsTheDrawing() {
        var p = FoxPose()
        p.breathe = 0
        let quads = FoxRig.quads(p)
        // Nothing turns, and the body sits where it was drawn.
        XCTAssertTrue(quads.allSatisfy { abs($0.rotation) < 0.0001 })
        let body = quads.first { $0.atlas == FoxRigData.body.atlas }!
        let size = SIMD2(FoxRigData.body.atlas.z, FoxRigData.body.atlas.w)
        let drawn = FoxRigData.body.at - FoxRigData.origin + size / 2
        XCTAssertEqual(body.center.x, drawn.x, accuracy: 0.01)
        XCTAssertEqual(body.center.y, drawn.y, accuracy: 0.01)
        // Each leg's slices tile its picture: no rows missing, none twice.
        for leg in FoxRigData.legs {
            let rows = quads.filter { $0.atlas.x == leg.piece.atlas.x && $0.atlas.w >= 1 }.map(\.atlas.w).reduce(0, +)
            XCTAssertEqual(rows, leg.piece.atlas.w, accuracy: 0.01)
        }
        // The paws stand on the ground.
        for i in FoxRig.legs.indices {
            XCTAssertLessThan(FoxRig.restAnkle(i).y, 0)
        }
    }

    func testPlantedPawsDoNotSlide() {
        var puppet = FoxPuppet()
        var drive = FoxPuppet.Drive()
        drive.speed = 20
        var walked: Float = 0
        let dt: Float = 1.0 / 120
        for i in FoxRig.legs.indices {
            var planted: Float?
            var lastPhi: Float = -1
            for _ in 0..<480 {
                puppet.step(dt: Double(dt), drive: drive)
                walked += drive.speed * dt
                let p = puppet.pose
                let leg = FoxRig.legs[i]
                let phi = (p.phase + leg.data.gait).truncatingRemainder(dividingBy: 1)
                let ground = walked + FoxRig.gait(leg, p).offset.x
                if phi < FoxRig.stance && phi > lastPhi {
                    if let planted { XCTAssertEqual(ground, planted, accuracy: 0.05) } else { planted = ground }
                } else {
                    planted = nil
                }
                lastPhi = phi
            }
        }
    }

    func testPuppetSwapsIntoAndOutOfAWholePose() {
        var puppet = FoxPuppet()
        var drive = FoxPuppet.Drive()
        drive.whole = .sit
        var t = 0.0
        while puppet.pose.whole != .sit && t < 1 { puppet.step(dt: 0.01, drive: drive); t += 0.01 }
        XCTAssertEqual(t, 0.11, accuracy: 0.03)
        XCTAssertFalse(puppet.isUp)
        for _ in 0..<30 { puppet.step(dt: 0.01, drive: drive) }
        XCTAssertEqual(puppet.pose.squash, 0, accuracy: 0.001)
        drive.whole = nil
        t = 0
        while !puppet.isUp && t < 1 { puppet.step(dt: 0.01, drive: drive); t += 0.01 }
        XCTAssertEqual(t, 0.2, accuracy: 0.03)
        XCTAssertNil(puppet.pose.whole)
    }

    func testTailStaysInOnePieceWhenFlung() {
        var puppet = FoxPuppet()
        var drive = FoxPuppet.Drive()
        drive.acceleration = SIMD2(-40000, 30000)
        for _ in 0..<120 {
            puppet.step(dt: 1.0 / 60, drive: drive)
            XCTAssertTrue(puppet.tail.allSatisfy { abs($0) <= 0.22 })
        }
    }
}

final class CompanionTests: XCTestCase {
    let floor = CompanionSurface(id: -1, y: 0, spans: [0...1440], minX: 0, isWindow: false)

    func window(_ id: Int, minX: Double, y: Double, width: Double = 700, velocity: SIMD2<Double> = .zero) -> CompanionSurface {
        CompanionSurface(id: id, y: y, spans: [minX...(minX + width)], minX: minX, isWindow: true, velocity: velocity)
    }

    func testArrivesSittingOnTheFloor() {
        var fox = Companion(size: 90, seed: 1)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor]))
        XCTAssertTrue(fox.placed)
        XCTAssertEqual(fox.surfaceID, -1)
        XCTAssertEqual(fox.position.y, 0)
        XCTAssertEqual(fox.wantsWhole, .sit)
    }

    func testRidesAWindowThatMoves() {
        var fox = Companion(size: 90, seed: 2)
        var w = window(5, minX: 200, y: 500, velocity: SIMD2(100, 0))
        fox.put(on: w, x: 500)
        for _ in 0..<120 {
            w.minX += 100.0 / 60
            w.spans = [w.minX...(w.minX + 700)]
            fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor, w]))
        }
        XCTAssertEqual(fox.surfaceID, 5)
        XCTAssertEqual(fox.position.x, 700, accuracy: 0.5)
        XCTAssertEqual(fox.position.y, 500)
    }

    func testFallsToTheFloorWhenHisWindowCloses() {
        var fox = Companion(size: 90, seed: 3)
        let w = window(5, minX: 200, y: 500)
        fox.put(on: w, x: 500)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor, w]))
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor]))
        XCTAssertTrue(fox.isAirborne)
        var t = 0.0
        while fox.isAirborne && t < 3 { fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor])); t += 1.0 / 60 }
        XCTAssertFalse(fox.isAirborne)
        XCTAssertEqual(fox.surfaceID, -1)
        XCTAssertEqual(fox.position.y, 0)
        XCTAssertLessThan(t, 1)
    }

    func testLandsOnAWindowBelowOnTheWayDown() {
        var fox = Companion(size: 90, seed: 4)
        let top = window(5, minX: 200, y: 700)
        let below = window(6, minX: 100, y: 300, width: 900)
        fox.put(on: top, x: 500)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor, top, below]))
        for _ in 0..<120 { fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor, below])) }
        XCTAssertEqual(fox.surfaceID, 6)
        XCTAssertEqual(fox.position.y, 300)
    }

    func testIsThrownOffAWindowFlungFast() {
        var fox = Companion(size: 90, seed: 5)
        var w = window(5, minX: 200, y: 500)
        fox.put(on: w, x: 500)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor, w]))
        w.velocity = SIMD2(2000, 0)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor, w]))
        XCTAssertTrue(fox.isAirborne)
        XCTAssertNil(fox.surfaceID)
    }

    func testFallsWhenHisSpotIsCovered() {
        var fox = Companion(size: 90, seed: 6)
        var w = window(5, minX: 200, y: 500)
        fox.put(on: w, x: 500)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor, w]))
        w.spans = [200...300, 800...900]
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor, w]))
        XCTAssertTrue(fox.isAirborne)
    }

    func testLeavesTheFrontWindow() {
        var fox = Companion(size: 90, seed: 7)
        let front = window(5, minX: 200, y: 600)
        let other = window(6, minX: 300, y: 400)
        fox.put(on: front, x: 500)
        var left = false
        for _ in 0..<(60 * 4) {
            fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor, front, other], frontWindow: 5))
            if fox.surfaceID != nil && fox.surfaceID != 5 { left = true; break }
        }
        XCTAssertTrue(left)
    }

    func testNapsWhileYouWorkAndWakesWhenYouStop() {
        var fox = Companion(size: 90, seed: 8)
        fox.put(on: floor, x: 700, sitting: 5)
        var t = 0.0
        while !fox.isAsleep && t < 400 {
            fox.step(dt: 0.05, input: .init(surfaces: [floor], idleSeconds: 1))
            t += 0.05
        }
        XCTAssertTrue(fox.isAsleep)
        XCTAssertGreaterThan(t, Companion.napAfterBusy)
        fox.step(dt: 0.05, input: .init(surfaces: [floor], idleSeconds: 30))
        XCTAssertFalse(fox.isAsleep)
    }

    func testWandersAndStaysOnHisEdge() {
        var fox = Companion(size: 90, seed: 9)
        let w = window(5, minX: 200, y: 500)
        fox.put(on: w, x: 500, sitting: 0)
        var moved = false
        for _ in 0..<(60 * 120) {
            fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor, w], idleSeconds: 60))
            if abs(fox.position.x - 500) > 20 { moved = true }
            if let id = fox.surfaceID, let s = [floor, w].first(where: { $0.id == id }) {
                XCTAssertEqual(fox.position.y, s.y)
                XCTAssertNotNil(s.span(containing: fox.position.x))
            }
        }
        XCTAssertTrue(moved)
    }

    func testTurnsToThePointerBehindHim() {
        var fox = Companion(size: 90, seed: 10)
        fox.put(on: floor, x: 700)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor]))
        let facing = fox.facing
        let behind = SIMD2(700 - facing * 150, 60)
        for _ in 0..<60 { fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor], pointer: behind)) }
        XCTAssertEqual(fox.facing, -facing)
    }

    func testPouncesOnAFlick() {
        var fox = Companion(size: 90, seed: 11)
        fox.put(on: floor, x: 700)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor]))
        let target = SIMD2(700 + fox.facing * 180, 20)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor], pointer: target, pointerVelocity: SIMD2(2500, 0)))
        for _ in 0..<10 { fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor])) }
        XCTAssertGreaterThan(fox.crouch, 0)
        var t = 0.0
        var flew = false
        while t < 2 {
            fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor]))
            if fox.isAirborne { flew = true }
            t += 1.0 / 60
        }
        XCTAssertTrue(flew)
        XCTAssertEqual(fox.position.x, target.x, accuracy: 2)
        XCTAssertEqual(fox.surfaceID, -1)
    }
}
