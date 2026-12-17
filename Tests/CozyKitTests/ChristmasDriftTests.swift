import XCTest
@testable import CozyKit

final class ChristmasDriftTests: XCTestCase {
    private var calendar: SeasonCalendar {
        var gregorian = Calendar(identifier: .gregorian)
        gregorian.timeZone = TimeZone(identifier: "Europe/London")!
        return SeasonCalendar(calendar: gregorian)
    }

    private func date(_ month: Int, _ day: Int, hour: Int = 12) -> Date {
        calendar.calendar.date(from: DateComponents(year: 2026, month: month, day: day, hour: hour))!
    }

    func testDriftGrowsThroughDecember() {
        XCTAssertNil(ChristmasDrift.ceiling(on: date(11, 30), calendar: calendar))
        XCTAssertEqual(ChristmasDrift.ceiling(on: date(12, 1), calendar: calendar)!, 0.3, accuracy: 1e-9)
        XCTAssertEqual(ChristmasDrift.ceiling(on: date(12, 25), calendar: calendar)!, 1, accuracy: 1e-9)
        XCTAssertNil(ChristmasDrift.ceiling(on: date(12, 26), calendar: calendar))
        var last = 0.0
        for day in 1...25 {
            let value = ChristmasDrift.ceiling(on: date(12, day), calendar: calendar)!
            XCTAssertGreaterThan(value, last)
            last = value
        }
    }

    func testMarker() {
        XCTAssertEqual(ChristmasDrift.markerText(on: date(12, 17), calendar: calendar), "8 days to Christmas")
        XCTAssertEqual(ChristmasDrift.markerText(on: date(12, 24), calendar: calendar), "1 day to Christmas")
        XCTAssertEqual(ChristmasDrift.markerText(on: date(12, 25), calendar: calendar), "Christmas Day")
        XCTAssertNil(ChristmasDrift.markerText(on: date(1, 5), calendar: calendar))
    }

    func testSurpriseDot() {
        let today = date(12, 17)
        let key = SurpriseDot.dayKey(today, calendar: calendar.calendar)
        XCTAssertEqual(key, "2026-12-17")
        XCTAssertTrue(SurpriseDot.shows(on: today, adventOn: true, seenDay: nil, calendar: calendar))
        XCTAssertTrue(SurpriseDot.shows(on: today, adventOn: true, seenDay: "2026-12-16", calendar: calendar))
        XCTAssertFalse(SurpriseDot.shows(on: today, adventOn: true, seenDay: key, calendar: calendar))
        XCTAssertFalse(SurpriseDot.shows(on: today, adventOn: false, seenDay: nil, calendar: calendar))
        XCTAssertFalse(SurpriseDot.shows(on: date(12, 25), adventOn: true, seenDay: nil, calendar: calendar))
    }

    func testPileCeilingTrimsAndRestores() {
        var pile = SnowPile(width: 400, maxHeight: 80, cornerRadius: 0, seed: 1)
        for _ in 0..<2000 { pile.accumulate(dt: 0.1, rate: 20, visible: [0..<pile.heights.count]) }
        XCTAssertGreaterThan(pile.heights.max()!, 50)
        pile.setCeiling(scale: 0.5)
        XCTAssertLessThanOrEqual(pile.heights.max()!, 40.001)
        pile.resize(toWidth: 300, anchor: .leading)
        XCTAssertLessThanOrEqual(pile.caps.max()!, 40.001)
        pile.setCeiling(scale: 1)
        XCTAssertGreaterThan(pile.caps.max()!, 60)
    }
}
