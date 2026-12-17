import XCTest
@testable import CozyKit

final class TrialTests: XCTestCase {
    private let start = Date(timeIntervalSince1970: 1_800_000_000)
    private let hour: TimeInterval = 3600
    private let day: TimeInterval = 86400

    private func key(validated: Date) -> LicenceRecord {
        LicenceRecord(key: "1a2b3c4d-1a2b-1a2b-1a2b-1a2b3c4d5e6f", instanceID: "lki_1", productID: "pdt_x",
                      plan: .personal, customerEmail: nil, activatedAt: validated, lastValidated: validated)
    }

    func testNotStartedWithoutARecord() {
        XCTAssertEqual(Trial.state(now: start, record: nil), .notStarted)
        XCTAssertEqual(Trial.state(now: start, startedAt: nil), .notStarted)
    }

    func testStartsWithThreeDays() {
        let record = Trial.Record(startedAt: start, latestSeen: start)
        XCTAssertEqual(Trial.state(now: start, record: record), .running(remaining: 3 * day))
        XCTAssertEqual(record.endsAt, start.addingTimeInterval(3 * day))
    }

    func testRemainingTimeCountsDown() {
        let record = Trial.Record(startedAt: start, latestSeen: start)
        XCTAssertEqual(Trial.state(now: start.addingTimeInterval(30 * hour), record: record),
                       .running(remaining: 42 * hour))
        XCTAssertEqual(Trial.state(now: start, startedAt: start.addingTimeInterval(-day)),
                       .running(remaining: 2 * day))
    }

    func testEndsAfterThreeDays() {
        let record = Trial.Record(startedAt: start, latestSeen: start)
        XCTAssertEqual(Trial.state(now: start.addingTimeInterval(3 * day), record: record), .ended)
        XCTAssertEqual(Trial.state(now: start.addingTimeInterval(40 * day), record: record), .ended)
    }

    func testClockMovedBackGivesNoTimeBack() {
        // Seen two days in, then the clock is set back a week.
        let record = Trial.Record(startedAt: start, latestSeen: start).seen(start.addingTimeInterval(2 * day))
        let back = start.addingTimeInterval(-7 * day)
        XCTAssertEqual(Trial.state(now: back, record: record), .running(remaining: day))
        XCTAssertEqual(record.seen(back), record, "the latest time never moves backwards")
        // Seen after the end, then set back into the trial: still ended.
        let over = record.seen(start.addingTimeInterval(4 * day))
        XCTAssertEqual(Trial.state(now: start.addingTimeInterval(day), record: over), .ended)
    }

    func testCopiesMergeToTheEarlierStartAndLaterClock() {
        let defaults = Trial.Record(startedAt: start.addingTimeInterval(2 * day), latestSeen: start.addingTimeInterval(2 * day))
        let keychain = Trial.Record(startedAt: start, latestSeen: start.addingTimeInterval(hour))
        let merged = Trial.Record.merged([defaults, keychain])
        XCTAssertEqual(merged?.startedAt, start, "deleting the app's preferences doesn't restart it")
        XCTAssertEqual(merged?.latestSeen, start.addingTimeInterval(2 * day))
        XCTAssertEqual(Trial.Record.merged([nil, keychain]), keychain)
        XCTAssertNil(Trial.Record.merged([nil, nil]))
    }

    func testReminderComesInTheLastDay() {
        let record = Trial.Record(startedAt: start, latestSeen: start)
        XCTAssertFalse(Trial.reminderDue(now: start.addingTimeInterval(47 * hour), record: record))
        XCTAssertTrue(Trial.reminderDue(now: start.addingTimeInterval(48 * hour), record: record))
        XCTAssertFalse(Trial.reminderDue(now: start.addingTimeInterval(3 * day), record: record))
        XCTAssertFalse(Trial.reminderDue(now: start, record: nil))
    }

    func testRemainingText() {
        XCTAssertEqual(Trial.remainingText(3 * day), "3 days left")
        XCTAssertEqual(Trial.remainingText(2 * day - 1), "2 days left")
        XCTAssertEqual(Trial.remainingText(25 * hour), "2 days left")
        XCTAssertEqual(Trial.remainingText(24 * hour), "24 hours left")
        XCTAssertEqual(Trial.remainingText(90 * 60), "2 hours left")
        XCTAssertEqual(Trial.remainingText(hour), "less than an hour left")
    }

    // MARK: Trial and licence together

    func testTrialRunsWithoutAKey() {
        let record = Trial.Record(startedAt: start, latestSeen: start)
        let now = start.addingTimeInterval(day)
        XCTAssertEqual(Entitlement.decide(licence: nil, now: now, trial: record), .trial(endsAt: record.endsAt))
        XCTAssertTrue(Entitlement.decide(licence: nil, now: now, trial: record).runs)
    }

    func testKeyActivatedMidTrialWins() {
        let record = Trial.Record(startedAt: start, latestSeen: start)
        let now = start.addingTimeInterval(day)
        XCTAssertEqual(Entitlement.decide(licence: key(validated: now), now: now, trial: record), .licensed)
        // And keeps running after the trial would have ended.
        let later = start.addingTimeInterval(5 * day)
        XCTAssertEqual(Entitlement.decide(licence: key(validated: now), now: later, trial: record), .licensed)
    }

    func testTrialEndedStopsTheSnow() {
        let record = Trial.Record(startedAt: start, latestSeen: start)
        let state = Entitlement.decide(licence: nil, now: start.addingTimeInterval(3 * day + 1), trial: record)
        XCTAssertEqual(state, .trialEnded)
        XCTAssertFalse(state.runs)
    }

    func testRefundedKeyAfterTheTrialStops() {
        // A key is removed (refund) once the trial is long over: LicenceManager forgets the key, and
        // what's left is an ended trial.
        let record = Trial.Record(startedAt: start, latestSeen: start)
        let now = start.addingTimeInterval(20 * day)
        XCTAssertEqual(Entitlement.decide(licence: key(validated: start.addingTimeInterval(day)), now: now,
                                          trial: record), .licensed)
        XCTAssertEqual(Entitlement.decide(licence: nil, now: now, trial: record), .trialEnded)
    }

    func testStaleKeyNeedsACheck() {
        let now = start.addingTimeInterval(40 * day)
        let state = Entitlement.decide(licence: key(validated: start), now: now, trial: nil)
        XCTAssertEqual(state, .needsCheck)
        XCTAssertFalse(state.runs)
    }

    // MARK: Checkout links

    func testCheckoutLinksCarryTheRef() {
        let live = LicenceMode.live.checkoutURL(.personal, ref: "app-trial").absoluteString
        XCTAssertEqual(live, "https://checkout.dodopayments.com/buy/pdt_0Nu3uEIG4IaBDBlscnsF0?quantity=1"
                       + "&redirect_url=https://skydriftmac.app/thanks&metadata_ref=app-trial")
        let family = LicenceMode.live.checkoutURL(.family, ref: "app").absoluteString
        XCTAssertTrue(family.contains("pdt_0Nu3uEEN53MWUJ5Qkht3J"))
        let test = LicenceMode.test.checkoutURL(.personal, ref: "app-trial")
        XCTAssertEqual(test.host, "test.checkout.dodopayments.com")
        XCTAssertEqual(LicencePlan.personal.price, "$9.99")
        XCTAssertEqual(LicencePlan.family.price, "$19.99")
    }
}
