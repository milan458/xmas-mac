// Twin of Tests/CozyKitTests/TrialTests.swift
namespace CozyKit.Tests;

public class TrialTests
{
    private readonly DateTime start = DateTime.UnixEpoch.AddSeconds(1_800_000_000);
    private const double hour = 3600;
    private const double day = 86400;

    private LicenceRecord key(DateTime validated) =>
        new LicenceRecord(key: "1a2b3c4d-1a2b-1a2b-1a2b-1a2b3c4d5e6f", instanceID: "lki_1", productID: "pdt_x",
                          plan: LicencePlan.personal, customerEmail: null, activatedAt: validated, lastValidated: validated);

    [Fact]
    public void testNotStartedWithoutARecord()
    {
        XCTAssertEqual(Trial.state(now: start, record: null), Trial.State.notStarted);
        XCTAssertEqual(Trial.state(now: start, startedAt: null), Trial.State.notStarted);
    }

    [Fact]
    public void testStartsWithThreeDays()
    {
        var record = new Trial.Record(startedAt: start, latestSeen: start);
        XCTAssertEqual(Trial.state(now: start, record: record), Trial.State.running(remaining: 3 * day));
        XCTAssertEqual(record.endsAt, start.AddSeconds(3 * day));
    }

    [Fact]
    public void testRemainingTimeCountsDown()
    {
        var record = new Trial.Record(startedAt: start, latestSeen: start);
        XCTAssertEqual(Trial.state(now: start.AddSeconds(30 * hour), record: record),
                       Trial.State.running(remaining: 42 * hour));
        XCTAssertEqual(Trial.state(now: start, startedAt: start.AddSeconds(-day)),
                       Trial.State.running(remaining: 2 * day));
    }

    [Fact]
    public void testEndsAfterThreeDays()
    {
        var record = new Trial.Record(startedAt: start, latestSeen: start);
        XCTAssertEqual(Trial.state(now: start.AddSeconds(3 * day), record: record), Trial.State.ended);
        XCTAssertEqual(Trial.state(now: start.AddSeconds(40 * day), record: record), Trial.State.ended);
    }

    [Fact]
    public void testClockMovedBackGivesNoTimeBack()
    {
        // Seen two days in, then the clock is set back a week.
        var record = new Trial.Record(startedAt: start, latestSeen: start).seen(start.AddSeconds(2 * day));
        var back = start.AddSeconds(-7 * day);
        XCTAssertEqual(Trial.state(now: back, record: record), Trial.State.running(remaining: day));
        XCTAssertEqual(record.seen(back), record, "the latest time never moves backwards");
        // Seen after the end, then set back into the trial: still ended.
        var over = record.seen(start.AddSeconds(4 * day));
        XCTAssertEqual(Trial.state(now: start.AddSeconds(day), record: over), Trial.State.ended);
    }

    [Fact]
    public void testCopiesMergeToTheEarlierStartAndLaterClock()
    {
        var defaults = new Trial.Record(startedAt: start.AddSeconds(2 * day), latestSeen: start.AddSeconds(2 * day));
        var keychain = new Trial.Record(startedAt: start, latestSeen: start.AddSeconds(hour));
        var merged = Trial.Record.merged([defaults, keychain]);
        XCTAssertEqual(merged?.startedAt, start, "deleting the app's preferences doesn't restart it");
        XCTAssertEqual(merged?.latestSeen, start.AddSeconds(2 * day));
        XCTAssertEqual(Trial.Record.merged([null, keychain]), keychain);
        XCTAssertNil(Trial.Record.merged([null, null]));
    }

    [Fact]
    public void testReminderComesInTheLastDay()
    {
        var record = new Trial.Record(startedAt: start, latestSeen: start);
        XCTAssertFalse(Trial.reminderDue(now: start.AddSeconds(47 * hour), record: record));
        XCTAssertTrue(Trial.reminderDue(now: start.AddSeconds(48 * hour), record: record));
        XCTAssertFalse(Trial.reminderDue(now: start.AddSeconds(3 * day), record: record));
        XCTAssertFalse(Trial.reminderDue(now: start, record: null));
    }

    [Fact]
    public void testRemainingText()
    {
        XCTAssertEqual(Trial.remainingText(3 * day), "3 days left");
        XCTAssertEqual(Trial.remainingText(2 * day - 1), "2 days left");
        XCTAssertEqual(Trial.remainingText(25 * hour), "2 days left");
        XCTAssertEqual(Trial.remainingText(24 * hour), "24 hours left");
        XCTAssertEqual(Trial.remainingText(90 * 60), "2 hours left");
        XCTAssertEqual(Trial.remainingText(hour), "less than an hour left");
    }

    // MARK: Trial and licence together

    [Fact]
    public void testTrialRunsWithoutAKey()
    {
        var record = new Trial.Record(startedAt: start, latestSeen: start);
        var now = start.AddSeconds(day);
        XCTAssertEqual(Entitlement.decide(licence: null, now: now, trial: record), Entitlement.trial(endsAt: record.endsAt));
        XCTAssertTrue(Entitlement.decide(licence: null, now: now, trial: record).runs);
    }

    [Fact]
    public void testKeyActivatedMidTrialWins()
    {
        var record = new Trial.Record(startedAt: start, latestSeen: start);
        var now = start.AddSeconds(day);
        XCTAssertEqual(Entitlement.decide(licence: key(validated: now), now: now, trial: record), Entitlement.licensed);
        // And keeps running after the trial would have ended.
        var later = start.AddSeconds(5 * day);
        XCTAssertEqual(Entitlement.decide(licence: key(validated: now), now: later, trial: record), Entitlement.licensed);
    }

    [Fact]
    public void testTrialEndedStopsTheSnow()
    {
        var record = new Trial.Record(startedAt: start, latestSeen: start);
        var state = Entitlement.decide(licence: null, now: start.AddSeconds(3 * day + 1), trial: record);
        XCTAssertEqual(state, Entitlement.trialEnded);
        XCTAssertFalse(state.runs);
    }

    [Fact]
    public void testRefundedKeyAfterTheTrialStops()
    {
        // A key is removed (refund) once the trial is long over: LicenceManager forgets the key, and
        // what's left is an ended trial.
        var record = new Trial.Record(startedAt: start, latestSeen: start);
        var now = start.AddSeconds(20 * day);
        XCTAssertEqual(Entitlement.decide(licence: key(validated: start.AddSeconds(day)), now: now,
                                          trial: record), Entitlement.licensed);
        XCTAssertEqual(Entitlement.decide(licence: null, now: now, trial: record), Entitlement.trialEnded);
    }

    [Fact]
    public void testStaleKeyNeedsACheck()
    {
        var now = start.AddSeconds(40 * day);
        var state = Entitlement.decide(licence: key(validated: start), now: now, trial: null);
        XCTAssertEqual(state, Entitlement.needsCheck);
        XCTAssertFalse(state.runs);
    }

    // MARK: Checkout links

    [Fact]
    public void testCheckoutLinksCarryTheRef()
    {
        var live = LicenceMode.live.checkoutURL(LicencePlan.personal, @ref: "app-trial").AbsoluteUri;
        XCTAssertEqual(live, "https://checkout.dodopayments.com/buy/pdt_0Nu3uEIG4IaBDBlscnsF0?quantity=1"
                       + "&redirect_url=https://skydriftmac.app/thanks&metadata_ref=app-trial");
        var family = LicenceMode.live.checkoutURL(LicencePlan.family, @ref: "app").AbsoluteUri;
        XCTAssertTrue(family.Contains("pdt_0Nu3uEEN53MWUJ5Qkht3J"));
        var test = LicenceMode.test.checkoutURL(LicencePlan.personal, @ref: "app-trial");
        XCTAssertEqual(test.Host, "test.checkout.dodopayments.com");
        XCTAssertEqual(LicencePlan.personal.price, "$9.99");
        XCTAssertEqual(LicencePlan.family.price, "$19.99");
    }
}
