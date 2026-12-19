// Twin of Tests/CozyKitTests/ChristmasDriftTests.swift
namespace CozyKit.Tests;

public class ChristmasDriftTests
{
    private SeasonCalendar calendar => new SeasonCalendar(calendar: TimeZoneInfo.FindSystemTimeZoneById("Europe/London"));

    /// Noon (or `hour`) on a 2026 day in London, as a UTC instant (Swift's `Date`).
    private DateTime date(int month, int day, int hour = 12)
        => TimeZoneInfo.ConvertTimeToUtc(new DateTime(2026, month, day, hour, 0, 0, DateTimeKind.Unspecified), calendar.calendar);

    [Fact]
    public void testDriftGrowsThroughDecember()
    {
        XCTAssertNil(ChristmasDrift.ceiling(on: date(11, 30), calendar: calendar));
        XCTAssertEqual(ChristmasDrift.ceiling(on: date(12, 1), calendar: calendar)!.Value, 0.3, accuracy: 1e-9);
        XCTAssertEqual(ChristmasDrift.ceiling(on: date(12, 25), calendar: calendar)!.Value, 1, accuracy: 1e-9);
        XCTAssertNil(ChristmasDrift.ceiling(on: date(12, 26), calendar: calendar));
        var last = 0.0;
        for (int day = 1; day <= 25; day++)
        {
            var value = ChristmasDrift.ceiling(on: date(12, day), calendar: calendar)!.Value;
            XCTAssertGreaterThan(value, last);
            last = value;
        }
    }

    [Fact]
    public void testMarker()
    {
        XCTAssertEqual(ChristmasDrift.markerText(on: date(12, 17), calendar: calendar), "8 days to Christmas");
        XCTAssertEqual(ChristmasDrift.markerText(on: date(12, 24), calendar: calendar), "1 day to Christmas");
        XCTAssertEqual(ChristmasDrift.markerText(on: date(12, 25), calendar: calendar), "Christmas Day");
        XCTAssertNil(ChristmasDrift.markerText(on: date(1, 5), calendar: calendar));
    }

    [Fact]
    public void testSurpriseDot()
    {
        var today = date(12, 17);
        var key = SurpriseDot.dayKey(today, calendar: calendar.calendar);
        XCTAssertEqual(key, "2026-12-17");
        XCTAssertTrue(SurpriseDot.shows(on: today, adventOn: true, seenDay: null, calendar: calendar));
        XCTAssertTrue(SurpriseDot.shows(on: today, adventOn: true, seenDay: "2026-12-16", calendar: calendar));
        XCTAssertFalse(SurpriseDot.shows(on: today, adventOn: true, seenDay: key, calendar: calendar));
        XCTAssertFalse(SurpriseDot.shows(on: today, adventOn: false, seenDay: null, calendar: calendar));
        XCTAssertFalse(SurpriseDot.shows(on: date(12, 25), adventOn: true, seenDay: null, calendar: calendar));
    }

    [Fact]
    public void testPileCeilingTrimsAndRestores()
    {
        var pile = new SnowPile(width: 400, maxHeight: 80, cornerRadius: 0, seed: 1);
        for (int n = 0; n < 2000; n++) pile.accumulate(dt: 0.1f, rate: 20, visible: [R.halfOpen(0, pile.heights.Count)]);
        XCTAssertGreaterThan(pile.heights.Max(), 50f);
        pile.setCeiling(scale: 0.5f);
        XCTAssertLessThanOrEqual(pile.heights.Max(), 40.001f);
        pile.resize(toWidth: 300, anchor: SnowPile.ResizeAnchor.leading);
        XCTAssertLessThanOrEqual(pile.caps.Max(), 40.001f);
        pile.setCeiling(scale: 1);
        XCTAssertGreaterThan(pile.caps.Max(), 60f);
    }
}
