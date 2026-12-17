import XCTest
@testable import CozyKit

final class SnowScheduleTests: XCTestCase {
    func testSnowStartsAfterStepAwayAndClearsOnReturn() {
        XCTAssertFalse(SnowSchedule.awaySnows(idleSeconds: 60, after: 300, wasSnowing: false))
        XCTAssertTrue(SnowSchedule.awaySnows(idleSeconds: 300, after: 300, wasSnowing: false))
        // Still away: keeps snowing even if the idle count dips (a mouse nudge 10 s ago is not a return).
        XCTAssertTrue(SnowSchedule.awaySnows(idleSeconds: 10, after: 300, wasSnowing: true))
        // Back: input just now clears it.
        XCTAssertFalse(SnowSchedule.awaySnows(idleSeconds: 0.5, after: 300, wasSnowing: true))
    }

    func testFocusThenFlurryRepeating() {
        let start = Date(timeIntervalSince1970: 0)
        XCTAssertEqual(FocusTimer.phase(startedAt: start, now: start), .focus(remaining: 1500, round: 1))
        XCTAssertEqual(FocusTimer.phase(startedAt: start, now: start.addingTimeInterval(1499)),
                       .focus(remaining: 1, round: 1))
        XCTAssertEqual(FocusTimer.phase(startedAt: start, now: start.addingTimeInterval(1500)),
                       .flurry(remaining: 300, round: 1))
        XCTAssertEqual(FocusTimer.phase(startedAt: start, now: start.addingTimeInterval(1800)),
                       .focus(remaining: 1500, round: 2))
        XCTAssertTrue(FocusTimer.phase(startedAt: start, now: start.addingTimeInterval(1700)).isFlurry)
    }

    func testFocusText() {
        XCTAssertEqual(FocusTimer.text(.focus(remaining: 1083.2, round: 1)), "Focus 18:04")
        XCTAssertEqual(FocusTimer.text(.flurry(remaining: 190, round: 2)), "Break 3:10")
    }
}
