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

    func testStaysOnTheFrontWindowWhenYouSetHimDownThere() {
        var fox = Companion(size: 90, seed: 7)
        let front = window(5, minX: 200, y: 600)
        let other = window(6, minX: 300, y: 400)
        fox.put(on: floor, x: 500)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor, front, other], frontWindow: 5))
        // Picked up, carried over the front window and let go just above it.
        for k in 0..<30 {
            fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor, front, other], frontWindow: 5,
                                                 heldAt: SIMD2(500, 300 + Double(k) * 15)))
        }
        for _ in 0..<20 { fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor, front, other], frontWindow: 5, heldAt: SIMD2(500, 760))) }
        var landed = false
        for _ in 0..<(60 * 6) {
            fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor, front, other], frontWindow: 5))
            if fox.surfaceID == 5 { landed = true }
            if landed, case .crouch = fox.activity { XCTFail("hops off the window he was put on"); break }
            if landed, fox.surfaceID != 5, !fox.isAirborne { XCTFail("left the window he was put on"); break }
        }
        XCTAssertTrue(landed)
    }

    // MARK: The snowman's scarf

    /// Runs him with one snowman, keeping its scarf in step with his events. Returns the events.
    func runHeist(_ fox: inout Companion, surfaces: [CompanionSurface], seconds: Double,
                  hasScarf: inout Bool, groundY: Double = 0, surface: Int? = nil,
                  until done: (Companion) -> Bool = { _ in false }) -> [Companion.Event] {
        var seen: [Companion.Event] = []
        var t = 0.0
        while t < seconds {
            let man = Companion.Snowman(id: 1, ground: SIMD2(900, groundY), radius: 30, hasScarf: hasScarf, surface: surface)
            fox.step(dt: 1.0 / 60, input: .init(surfaces: surfaces, world: .init(snowmen: [man])))
            for e in fox.events {
                seen.append(e)
                if case .tookScarf = e { hasScarf = false }
                if case .gaveScarfBack = e { hasScarf = true }
            }
            if done(fox) { break }
            t += 1.0 / 60
        }
        return seen
    }

    func testSneaksUpOnASnowmanAndRunsOffWithItsScarf() {
        var fox = Companion(size: 90, seed: 21)
        fox.put(on: floor, x: 300, sitting: 0)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor]))
        XCTAssertTrue(fox.stealScarf(from: 1))
        var scarfOn = true
        var crept = false, grinned = false
        let events = runHeist(&fox, surfaces: [floor], seconds: 15, hasScarf: &scarfOn) { f in
            if case .heist(_, .sneak) = f.activity, f.speed > 1 { crept = true }
            if case .heist(_, .gloat) = f.activity { grinned = true }
            return false
        }
        XCTAssertTrue(crept)
        XCTAssertTrue(grinned)
        XCTAssertTrue(events.contains(.tookScarf(snowman: 1)))
        XCTAssertEqual(fox.scarf, 1)
        XCTAssertFalse(scarfOn)
        // Well away from the snowman with it.
        XCTAssertGreaterThan(abs(fox.position.x - 900), 90 * 3)
        // A snowball: he lets go of it and it goes back.
        let hit = fox.hit(at: fox.position + SIMD2(0, 40))
        XCTAssertTrue(hit)
        XCTAssertEqual(fox.events.last, .gaveScarfBack(snowman: 1))
        XCTAssertNil(fox.scarf)
    }

    func testComesDownFromAWindowForTheScarf() {
        var fox = Companion(size: 90, seed: 22)
        let w = window(5, minX: 100, y: 500)
        fox.put(on: w, x: 400, sitting: 0)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor, w]))
        XCTAssertTrue(fox.stealScarf(from: 1))
        var scarfOn = true
        let events = runHeist(&fox, surfaces: [floor, w], seconds: 20, hasScarf: &scarfOn) { $0.scarf != nil }
        XCTAssertEqual(fox.surfaceID, -1)
        XCTAssertTrue(events.contains(.tookScarf(snowman: 1)))
    }

    func testFindsASnowmanStandingOnDeepSnow() {
        var fox = Companion(size: 90, seed: 25)
        let w = window(5, minX: 100, y: 500)
        fox.put(on: w, x: 400, sitting: 0)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor, w]))
        XCTAssertTrue(fox.stealScarf(from: 1))
        var scarfOn = true
        let events = runHeist(&fox, surfaces: [floor, w], seconds: 20, hasScarf: &scarfOn, groundY: 30, surface: -1) { $0.scarf != nil }
        XCTAssertEqual(fox.surfaceID, -1)
        XCTAssertTrue(events.contains(.tookScarf(snowman: 1)))
    }

    func testGetsBoredOfTheScarfAndItGoesBack() {
        var fox = Companion(size: 90, seed: 23)
        fox.put(on: floor, x: 300, sitting: 0)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor]))
        _ = fox.stealScarf(from: 1)
        var scarfOn = true
        let events = runHeist(&fox, surfaces: [floor], seconds: 200, hasScarf: &scarfOn) { $0.scarf == nil && !$0.events.isEmpty && $0.events.contains(.gaveScarfBack(snowman: 1)) }
        XCTAssertTrue(events.contains(.tookScarf(snowman: 1)))
        XCTAssertTrue(events.contains(.gaveScarfBack(snowman: 1)))
        XCTAssertTrue(scarfOn)
    }

    func testPickedUpHeDropsTheScarf() {
        var fox = Companion(size: 90, seed: 24)
        fox.put(on: floor, x: 300, sitting: 0)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor]))
        _ = fox.stealScarf(from: 1)
        var scarfOn = true
        _ = runHeist(&fox, surfaces: [floor], seconds: 15, hasScarf: &scarfOn) { $0.scarf != nil }
        XCTAssertEqual(fox.scarf, 1)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor], heldAt: fox.position + SIMD2(0, 120)))
        XCTAssertNil(fox.scarf)
        XCTAssertTrue(fox.events.contains(.gaveScarfBack(snowman: 1)))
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

    // MARK: Picked up, stroked, greeted

    func testHangsWhenPickedUpAndIsThrownWhenLetGo() {
        var fox = Companion(size: 90, seed: 12)
        fox.put(on: floor, x: 700)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor]))
        XCTAssertTrue(fox.contains(SIMD2(700, 40)))
        var p = SIMD2(700.0, 300)
        for _ in 0..<30 { fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor], heldAt: p)) }
        XCTAssertTrue(fox.isHeld)
        XCTAssertNil(fox.surfaceID)
        XCTAssertGreaterThan(fox.position.y, 100)
        // He swings nose up, then settles back towards his hang.
        XCTAssertLessThan(fox.swing, 0)
        // A quick sweep to the right and let go: thrown, he flies right and lands on the floor.
        for _ in 0..<6 {
            p.x += 15
            fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor], heldAt: p))
        }
        let letGo = fox.position.x
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor]))
        XCTAssertTrue(fox.isAirborne)
        var t = 0.0
        while fox.isAirborne && t < 3 {
            fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor]))
            t += 1.0 / 60
        }
        XCTAssertEqual(fox.surfaceID, -1)
        XCTAssertEqual(fox.position.y, 0)
        XCTAssertGreaterThan(fox.position.x, letGo + 50)
    }

    func testThrownHardHeBouncesOffTheEndOfTheScreen() {
        var fox = Companion(size: 90, seed: 13)
        fox.put(on: floor, x: 1300)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor]))
        var p = SIMD2(1300.0, 400)
        for _ in 0..<10 {
            p.x += 40
            fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor], heldAt: p))
        }
        for _ in 0..<240 {
            fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor]))
            XCTAssertLessThanOrEqual(fox.position.x, 1440)
        }
        XCTAssertEqual(fox.surfaceID, -1)
    }

    func testLeansIntoBeingStroked() {
        var fox = Companion(size: 90, seed: 14)
        fox.put(on: floor, x: 700, sitting: 0)
        for _ in 0..<5 { fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor], idleSeconds: 60)) }
        for _ in 0..<30 { fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor], idleSeconds: 0, petting: true)) }
        XCTAssertTrue(fox.expression.eyesClosed)
        XCTAssertGreaterThan(fox.expression.wag, 0.5)
        XCTAssertEqual(fox.speed, 0)
        // Stops stroking: he opens his eyes again soon after.
        for _ in 0..<120 { fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor], idleSeconds: 60)) }
        if case .gesture(.petted, _, _) = fox.activity { XCTFail("still being petted") }
    }

    func testGreetsYouWhenYouComeBack() {
        var fox = Companion(size: 90, seed: 15)
        fox.put(on: floor, x: 300)
        for _ in 0..<10 { fox.step(dt: 0.1, input: .init(surfaces: [floor], idleSeconds: 300)) }
        // Back: he trots to where the pointer is.
        var reached = false
        for _ in 0..<(60 * 8) {
            fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor], pointer: SIMD2(900, 400), idleSeconds: 0.5))
            if abs(fox.position.x - 900) < 60 { reached = true }
        }
        XCTAssertTrue(reached)
    }

    func testThunderMakesHimJump() {
        var fox = Companion(size: 90, seed: 16)
        fox.put(on: floor, x: 700)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor]))
        var flew = false
        for _ in 0..<60 {
            fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor], world: .init(thunder: 1)))
            if fox.isAirborne { flew = true }
        }
        XCTAssertTrue(flew)
        XCTAssertEqual(fox.surfaceID, -1)
    }

    func testShakesHimselfDryWhenTheRainStops() {
        var fox = Companion(size: 90, seed: 17)
        fox.put(on: floor, x: 700)
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor], world: .init(raining: true)))
        fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor], world: .init(raining: false)))
        XCTAssertTrue(fox.events.contains { if case .burst(_, .water, _, _) = $0 { return true }; return false })
        for _ in 0..<15 { fox.step(dt: 1.0 / 60, input: .init(surfaces: [floor])) }
        XCTAssertGreaterThan(fox.expression.shake, 0.5)
    }

    // MARK: The seasons

    /// Runs him for a while, idle, in a world, and collects what he did.
    func live(_ fox: inout Companion, world: Companion.World, seconds: Double, surfaces: [CompanionSurface]? = nil,
              each: (Companion) -> Void) {
        var t = 0.0
        while t < seconds {
            fox.step(dt: 1.0 / 30, input: .init(surfaces: surfaces ?? [floor], idleSeconds: 60, world: world))
            each(fox)
            t += 1.0 / 30
        }
    }

    func testDivesIntoDeepSnow() {
        var fox = Companion(size: 90, seed: 18)
        fox.put(on: floor, x: 700, sitting: 0)
        let world = Companion.World(season: .winter, cover: { _, _ in (snow: 20, leaves: 0) })
        var buried = false, burst = false
        live(&fox, world: world, seconds: 240) { f in
            if case .buried(_, .snow) = f.activity { buried = true }
            if f.events.contains(where: { if case .burst(_, .snow, _, _) = $0 { return true }; return false }) { burst = true }
            XCTAssertEqual(f.isAirborne ? 0 : f.position.y, 0)
        }
        XCTAssertTrue(buried)
        XCTAssertTrue(burst)
    }

    func testDivesIntoFallenLeavesAndCarriesOneUp() {
        var fox = Companion(size: 90, seed: 19)
        let w = window(5, minX: 400, y: 160)
        fox.put(on: floor, x: 700, sitting: 0)
        let world = Companion.World(season: .autumn, cover: { id, _ in (snow: 0, leaves: id < 0 ? 6 : 0) })
        var dived = false, picked = false, carriedUp = false, putDown = false
        live(&fox, world: world, seconds: 600, surfaces: [floor, w]) { f in
            if case .buried(_, .leaves) = f.activity { dived = true }
            if f.events.contains(.pickedUp(.leaf)) { picked = true }
            if f.carrying == .leaf && f.surfaceID == 5 { carriedUp = true }
            if f.events.contains(where: { if case .putDown(.leaf, _) = $0 { return true }; return false }) { putDown = true }
        }
        XCTAssertTrue(dived)
        XCTAssertTrue(picked)
        XCTAssertTrue(carriedUp)
        XCTAssertTrue(putDown)
    }

    func testChasesAButterflyAndLeapsAtIt() {
        var fox = Companion(size: 90, seed: 20)
        fox.put(on: floor, x: 300, sitting: 0)
        var leapt = false, chased = false
        var t = 0.0
        while t < 120 && !leapt {
            // The butterfly drifts slowly right, a little above him.
            let fly = Companion.Thing(id: 7, kind: .butterfly, position: SIMD2(500 + 20 * t.truncatingRemainder(dividingBy: 20), 150))
            fox.step(dt: 1.0 / 30, input: .init(surfaces: [floor], idleSeconds: 60,
                                                world: .init(season: .summer, things: [fly], hour: 10)))
            if case .chase(7, _) = fox.activity { chased = true }
            if chased && fox.isAirborne { leapt = true }
            t += 1.0 / 30
        }
        XCTAssertTrue(chased)
        XCTAssertTrue(leapt)
    }

    func testNapsByTheCampfire() {
        var fox = Companion(size: 90, seed: 21)
        fox.put(on: floor, x: 300, sitting: 1)
        var t = 0.0
        while !fox.isAsleep && t < 400 {
            fox.step(dt: 0.05, input: .init(surfaces: [floor], idleSeconds: 1,
                                            world: .init(season: .winter, campfire: SIMD2(900, 0))))
            t += 0.05
        }
        XCTAssertTrue(fox.isAsleep)
        XCTAssertEqual(abs(fox.position.x - 900), 90 * 1.25, accuracy: 5)
        XCTAssertEqual(fox.facing, 1)
    }

    func testWakesWithAYawnAndAStretch() {
        var fox = Companion(size: 90, seed: 22)
        fox.put(on: floor, x: 700, sitting: 0)
        var t = 0.0
        while !fox.isAsleep && t < 400 {
            fox.step(dt: 0.05, input: .init(surfaces: [floor], idleSeconds: 1))
            t += 0.05
        }
        XCTAssertTrue(fox.isAsleep)
        var yawned = false, stretched = false
        for _ in 0..<(30 * 6) {
            fox.step(dt: 1.0 / 30, input: .init(surfaces: [floor], idleSeconds: 30))
            if case .gesture(.yawn, _, _) = fox.activity { yawned = true }
            if case .gesture(.stretch, _, _) = fox.activity { stretched = true }
        }
        XCTAssertTrue(yawned)
        XCTAssertTrue(stretched)
    }

    func testStaysOnHisEdgesWhateverTheSeason() {
        let w = window(5, minX: 200, y: 400)
        for (i, season) in [Season.winter, .spring, .summer, .autumn].enumerated() {
            var fox = Companion(size: 90, seed: 30 + UInt64(i))
            fox.put(on: floor, x: 700, sitting: 0)
            let things = [Companion.Thing(id: 1, kind: season == .summer ? .butterfly : .leaf, position: SIMD2(800, 200))]
            let world = Companion.World(season: season, snowing: season == .winter, things: things,
                                        cover: { _, _ in (snow: season == .winter ? 15 : 0, leaves: season == .autumn ? 5 : 0) })
            live(&fox, world: world, seconds: 300, surfaces: [floor, w]) { f in
                if let id = f.surfaceID, !f.isAirborne, let s = [floor, w].first(where: { $0.id == id }) {
                    XCTAssertEqual(f.position.y, s.y)
                    XCTAssertNotNil(s.span(containing: f.position.x))
                }
                XCTAssertGreaterThan(f.position.y, -1)
            }
        }
    }

    func testStaysPlayfulWhileYouUseTheMouse() {
        // The pointer moving about all the time, no typing: he does the season's things and does not
        // settle into a nap after two minutes.
        var fox = Companion(size: 90, seed: 40)
        fox.put(on: floor, x: 700, sitting: 0)
        let world = Companion.World(season: .autumn, cover: { id, _ in (snow: 0, leaves: id < 0 ? 6 : 0) })
        var moods = 0, asleepFor = 0.0
        var last: Companion.Activity?
        var t = 0.0
        while t < 300 {
            fox.step(dt: 1.0 / 30, input: .init(surfaces: [floor], idleSeconds: 0.2, typingIdle: 600, world: world))
            if fox.activity != last {
                if case .buried = fox.activity { moods += 1 }
                if case .gesture(.listen, _, _) = fox.activity { moods += 1 }
                last = fox.activity
            }
            if fox.isAsleep { asleepFor += 1.0 / 30 }
            t += 1.0 / 30
        }
        XCTAssertGreaterThan(moods, 2)
        XCTAssertLessThan(asleepFor, 200)
    }

    func testTypingStillSendsHimToSleep() {
        var fox = Companion(size: 90, seed: 41)
        fox.put(on: floor, x: 700, sitting: 5)
        var t = 0.0
        while !fox.isAsleep && t < 400 {
            fox.step(dt: 0.05, input: .init(surfaces: [floor], idleSeconds: 0.5, typingIdle: 1))
            t += 0.05
        }
        XCTAssertTrue(fox.isAsleep)
        // Stops typing but keeps the mouse moving: he wakes after a while.
        for _ in 0..<(20 * 25) { fox.step(dt: 0.05, input: .init(surfaces: [floor], idleSeconds: 0.5, typingIdle: 25)) }
        XCTAssertFalse(fox.isAsleep)
    }

    // MARK: Snow play

    /// The fox and real snowballs on one floor: the fox's events go to the balls, the balls go back
    /// to the fox as what lies about.
    struct Yard {
        var fox: Companion
        var balls = SnowballSystem()
        let edge = LandingSurface(id: -1, minX: 0, y: 0, cellWidth: 4, cellCount: 360, visible: [0..<360])
        var snow: Double
        var events: [Companion.Event] = []

        init(seed: UInt64, snow: Double) {
            fox = Companion(size: 90, seed: seed)
            self.snow = snow
        }

        mutating func step(_ dt: Double = 1.0 / 30) {
            let floor = CompanionSurface(edge, isWindow: false)
            let loose = balls.balls.filter { balls.isLoose($0.id) }.map { b -> Companion.Ball in
                var on: Int?
                if case .surface(let id)? = b.support { on = id }
                return Companion.Ball(id: b.id, position: b.position, radius: b.radius, velocity: b.velocity, surface: on)
            }
            let depth = snow
            fox.step(dt: dt, input: .init(surfaces: [floor], idleSeconds: 0.3, typingIdle: 600,
                                          world: .init(season: .winter, cover: { _, _ in (snow: depth, leaves: 0) }, balls: loose)))
            for e in fox.events {
                events.append(e)
                switch e {
                case .makeBall(let at, let r): _ = balls.add(at: at, radius: r, seed: 0.5)
                case .bat(let id, let v): balls.bat(id: id, velocity: v)
                case .shove(let id, let x, let v): balls.shove(id: id, toX: x, speed: v)
                case .cradle(let id, let at): balls.cradle(id: id, at: at)
                default: break
                }
            }
            let height = Float(snow)
            balls.step(dt: dt, surfaces: [edge], surfaceTop: { _, _ in height }, pointer: nil, pointerVelocity: .zero,
                       floorY: -100, collect: { _, from, to in height > 2 ? Float(to - from) * 4 * 1.2 : 0 })
        }
    }

    func testPlaysWithASnowballLikeACat() {
        var yard = Yard(seed: 50, snow: 0)
        yard.fox.put(on: yard.edge.asCompanionSurface, x: 600, sitting: 0)
        let id = yard.balls.add(at: SIMD2(800, 30), radius: 14, seed: 0.3)
        yard.step()
        yard.fox.playWith(ball: id)
        var stalked = false, swiped = false
        var lowest = 9999.0, highest = -9999.0
        for _ in 0..<(30 * 25) {
            yard.step()
            if case .play(_, .stalk, _) = yard.fox.activity { stalked = true }
            if yard.fox.expression.swipe > 0.5 { swiped = true }
            if let b = yard.balls.balls.first(where: { $0.id == id }) {
                lowest = min(lowest, b.position.x)
                highest = max(highest, b.position.x)
            }
            XCTAssertGreaterThanOrEqual(yard.fox.position.y, -0.01)
        }
        let bats = yard.events.filter { if case .bat(_, let v) = $0 { return v.x != 0 }; return false }.count
        XCTAssertTrue(stalked)
        XCTAssertTrue(swiped)
        XCTAssertGreaterThanOrEqual(bats, 3)
        // The ball went places, and stayed on the screen.
        XCTAssertGreaterThan(highest - lowest, 150)
        XCTAssertNotNil(yard.balls.balls.first(where: { $0.id == id }))
        XCTAssertGreaterThan(lowest, 0)
        XCTAssertLessThan(highest, 1440)
    }

    func testLiesOnHisBackHuggingTheSnowballAndKicksIt() {
        // Whether he flops over is up to him: play with a few foxes until one does, then watch it through.
        var done = false
        for seed in UInt64(60)..<UInt64(72) where !done {
            var yard = Yard(seed: seed, snow: 0)
            yard.fox.put(on: yard.edge.asCompanionSurface, x: 600, sitting: 0)
            let id = yard.balls.add(at: SIMD2(760, 30), radius: 16, seed: 0.3)
            yard.step()
            yard.fox.playWith(ball: id)
            var start: Double?, held = 0, overHim = false, onBack = 0.0, bellyMax = 0.0, clock = 0.0
            for _ in 0..<(30 * 40) {
                yard.step()
                clock += 1.0 / 30
                guard case .play(_, .onBack, _) = yard.fox.activity else {
                    if start != nil { break }
                    continue
                }
                if start == nil { start = clock }
                onBack = clock - start!
                bellyMax = max(bellyMax, yard.fox.belly)
                XCTAssertEqual(yard.fox.doing, "Kicking a snowball on his back")
                if let b = yard.balls.balls.first(where: { $0.id == id }), b.support == .fox {
                    held += 1
                    // On his chest, close over him, up off the snow.
                    if abs(b.position.x - yard.fox.position.x) < 45, b.bottom > 15 { overHim = true }
                }
            }
            guard start != nil else { continue }
            done = true
            XCTAssertEqual(bellyMax, 2, accuracy: 0.01)
            XCTAssertGreaterThan(onBack, 3)
            XCTAssertGreaterThan(held, 60)
            XCTAssertTrue(overHim)
            // He sends it off at the end (a kick into the air or a roll down his tummy) and is up after it.
            XCTAssertTrue(yard.events.contains { if case .bat(let b, let v) = $0 { return b == id && v.y >= 60 }; return false })
            for _ in 0..<30 { yard.step() }
            XCTAssertEqual(yard.fox.belly, 0)
            XCTAssertNotEqual(yard.balls.balls.first { $0.id == id }?.support, .fox)
        }
        XCTAssertTrue(done, "no fox lay on his back with the ball")
    }

    func testMakesASnowballAndPushesItUntilItGrows() {
        var yard = Yard(seed: 51, snow: 12)
        yard.fox.put(on: yard.edge.asCompanionSurface, x: 700, sitting: 0)
        var made = false, grew = 0.0
        for _ in 0..<(30 * 240) {
            yard.step()
            if yard.events.contains(where: { if case .makeBall = $0 { return true }; return false }) { made = true }
            grew = max(grew, yard.balls.balls.map(\.radius).max() ?? 0)
            if grew > 16 { break }
        }
        XCTAssertTrue(made)
        XCTAssertGreaterThan(grew, 16)
    }

    func testRollsOverInTheSnow() {
        var yard = Yard(seed: 52, snow: 10)
        yard.fox.put(on: yard.edge.asCompanionSurface, x: 700, sitting: 0)
        yard.step()
        yard.fox.rollOver()
        var over = 0.0, drawn = false, rocked = 0.0
        for _ in 0..<(30 * 5) {
            yard.step()
            over = max(over, yard.fox.belly)
            rocked = max(rocked, abs(yard.fox.tilt))
            // He rolls as the puppet, not as a spinning picture.
            if yard.fox.wantsWhole != nil, yard.fox.belly > 0 { drawn = true }
        }
        XCTAssertEqual(over, 2, accuracy: 0.01)
        XCTAssertGreaterThan(rocked, 0.1)
        XCTAssertFalse(drawn)
        XCTAssertTrue(yard.events.contains { if case .flatten = $0 { return true }; return false })
        XCTAssertEqual(yard.fox.belly, 0)
    }

    func testNapsAndWakesWhenAsked() {
        var fox = Companion(size: 90, seed: 53)
        fox.put(on: floor, x: 700)
        fox.step(dt: 1.0 / 30, input: .init(surfaces: [floor], idleSeconds: 0.3, typingIdle: 600))
        fox.napNow()
        for _ in 0..<(30 * 3) { fox.step(dt: 1.0 / 30, input: .init(surfaces: [floor], idleSeconds: 0.3, typingIdle: 600)) }
        XCTAssertTrue(fox.isAsleep)
        XCTAssertEqual(fox.doing, "Asleep")
        fox.wake()
        XCTAssertFalse(fox.isAsleep)
    }
}

private extension LandingSurface {
    var asCompanionSurface: CompanionSurface { CompanionSurface(self, isWindow: false) }
}

final class FoxSkinTests: XCTestCase {
    func testEachCoatHasOneMoreTail() {
        XCTAssertEqual(FoxSkin.allCases.map(\.tails), Array(1...9))
        XCTAssertEqual(FoxSkin.ember.atlas, "fox_atlas")
        XCTAssertEqual(FoxSkin.frost.atlas, "fox_atlas_frost")
        for n in 1...9 { XCTAssertEqual(FoxRig.tailFan(n).count, n) }
    }

    func testTurningRoundEndsMirroredAndNeverGoesFlat() {
        let still = FoxRig.quads(FoxPose())
        for u in stride(from: Float(0.05), through: 0.95, by: 0.05) {
            var p = FoxPose()
            p.turn = u
            let q = FoxRig.quads(p)
            if abs(u - 0.5) < FoxRig.frontHalf {
                // Halfway round he faces you: the front picture, never a squeezed side view.
                XCTAssertEqual(q.count, 1, "at \(u)")
                XCTAssertGreaterThan(abs(q[0].size.x), FoxRigData.front.piece.atlas.z * 0.79, "at \(u)")
                continue
            }
            // The body keeps some width all the way round.
            let body = q.first { $0.part == .body }!
            XCTAssertGreaterThan(abs(body.size.x), FoxRigData.body.atlas.z * 0.45, "at \(u)")
        }
        var p = FoxPose()
        p.turn = 1
        let done = FoxRig.quads(p)
        for (a, b) in zip(still, done) {
            XCTAssertEqual(b.center.x, -a.center.x, accuracy: 0.01)
            XCTAssertEqual(b.size.x, -a.size.x, accuracy: 0.01)
        }
    }

    func testOnHisBackHisBackIsInTheSnowAndHisLegsAreUp() {
        var p = FoxPose()
        p.belly = 2
        let q = FoxRig.quads(p)
        let body = q.first { $0.part == .body }!
        XCTAssertEqual(body.atlas, FoxRigData.backBody.atlas)
        XCTAssertEqual(body.center.y + body.size.y / 2,
                       (FoxRigData.backBody.atlas.w - FoxRigData.backBodyBottom) * FoxRig.backScale, accuracy: 0.5)
        // His hind legs are up above his belly, paddling; the head and tail are not under the snow.
        for part in [FoxPart.nearLeg, .farLeg] {
            let leg = q.first { $0.part == part }!
            XCTAssertLessThan(leg.center.y, body.center.y - body.size.y / 2 + 20, "\(part)")
        }
        for part in [FoxPart.head, .tail] {
            XCTAssertLessThanOrEqual(q.filter { $0.part == part }.map(FoxRig.bottom).max()!, 8, "\(part)")
        }
        p.pedal = 1.5
        let kicked = FoxRig.quads(p)
        XCTAssertNotEqual(kicked.first { $0.part == .nearLeg }!.rotation, q.first { $0.part == .nearLeg }!.rotation)
    }

    func testRollsOverThroughHisSideAndHalfOverWithASquashAtEachChange() {
        func drawn(_ b: Float) -> [FoxQuad] {
            var p = FoxPose()
            p.belly = b
            return FoxRig.quads(p)
        }
        XCTAssertEqual(drawn(1).map(\.atlas), [FoxRigData.side.piece.atlas])
        XCTAssertEqual(drawn(1.5).map(\.atlas), [FoxRigData.over.piece.atlas])
        XCTAssertTrue(drawn(0.3).contains { $0.atlas == FoxRigData.body.atlas })
        // Resting on his side, his side picture lies on the ground at its full height.
        let side = drawn(1)[0]
        XCTAssertEqual(FoxRig.bottom(side), FoxRigData.side.piece.atlas.w - FoxRigData.side.bottom, accuracy: 0.5)
        XCTAssertEqual(side.size.y, FoxRigData.side.piece.atlas.w, accuracy: 0.01)
        for swap in FoxRig.rollSwaps {
            XCTAssertEqual(FoxRig.rollSquash(swap), 1, accuracy: 0.001)
            XCTAssertLessThan(drawn(swap + 0.001).map { abs($0.size.y) }.max()!, 
                              drawn(swap + 0.2).map { abs($0.size.y) }.max()!)
        }
        for rest: Float in [0, 1, 2] { XCTAssertEqual(FoxRig.rollSquash(rest), 0) }
    }

    func testKickingTheHuggedBallHisHindLegsComeUpToIt() {
        let chest = FoxRig.backChest
        var p = FoxPose()
        p.belly = 2
        // A hugged ball rests on his tummy, above his belly.
        let body = FoxRig.quads(p).first { $0.part == .body }!
        XCTAssertLessThan(chest.y, body.center.y)
        let ball = chest - SIMD2(0, 40)
        // The paw end of a leg: the bottom of the piece, turned.
        func paw(_ q: FoxQuad) -> SIMD2<Float> { q.center + SIMD2(-sin(q.rotation), cos(q.rotation)) * (abs(q.size.y) / 2) }
        func reach(_ kick: Float, _ part: FoxPart) -> Float {
            var total: Float = 0
            for k in 0..<12 {
                p.kick = kick
                p.pedal = Float(k) / 12 * 2 * .pi
                let d = paw(FoxRig.quads(p).first { $0.part == part }!) - ball
                total += (d.x * d.x + d.y * d.y).squareRoot()
            }
            return total / 12
        }
        // Kicking, his hind paws keep closer to the ball than when he just paddles.
        for part in [FoxPart.nearLeg, .farLeg] {
            XCTAssertLessThan(reach(1, part), reach(0, part), "\(part)")
        }
    }

    func testExtraTailsAreDrawnStandingSittingAndAsleep() {
        var one = FoxPose(), nine = FoxPose()
        nine.tails = 9
        XCTAssertGreaterThan(FoxRig.quads(nine).count, FoxRig.quads(one).count)
        one.whole = .sit; nine.whole = .sit
        XCTAssertEqual(FoxRig.quads(nine).count, FoxRig.quads(one).count + 8)
        one.whole = .sleep; nine.whole = .sleep
        XCTAssertEqual(FoxRig.quads(nine).count, FoxRig.quads(one).count + 8)
    }
}
