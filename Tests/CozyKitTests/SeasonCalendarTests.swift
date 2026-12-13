import XCTest
@testable import CozyKit

final class SeasonCalendarTests: XCTestCase {
    private var calendar: SeasonCalendar = {
        var gregorian = Calendar(identifier: .gregorian)
        gregorian.timeZone = TimeZone(identifier: "Asia/Kolkata")!
        return SeasonCalendar(calendar: gregorian)
    }()

    private func date(_ year: Int, _ month: Int, _ day: Int, _ hour: Int = 12, _ minute: Int = 0) -> Date {
        calendar.calendar.date(from: DateComponents(year: year, month: month, day: day, hour: hour, minute: minute))!
    }

    func testHemisphereGuess() {
        XCTAssertTrue(Season.guessSouthernHemisphere(timeZoneID: "Australia/Sydney"))
        XCTAssertTrue(Season.guessSouthernHemisphere(timeZoneID: "America/Argentina/Buenos_Aires"))
        XCTAssertFalse(Season.guessSouthernHemisphere(timeZoneID: "Asia/Kolkata"))
        XCTAssertFalse(Season.guessSouthernHemisphere(timeZoneID: "Europe/London"))
    }

    func testChristmasCountdown() {
        XCTAssertEqual(calendar.daysUntilChristmas(from: date(2026, 12, 13)), 12)
        XCTAssertEqual(calendar.daysUntilChristmas(from: date(2026, 12, 24, 23, 59)), 1)
        XCTAssertEqual(calendar.daysUntilChristmas(from: date(2026, 12, 25, 0, 1)), 0)
        XCTAssertEqual(calendar.daysUntilChristmas(from: date(2026, 12, 26)), 364)
        XCTAssertEqual(calendar.countdownText(from: date(2026, 12, 25)), "Merry Christmas!")
        XCTAssertEqual(calendar.countdownText(from: date(2026, 12, 13)), "12 sleeps until Christmas")
    }

    func testAdventDays() {
        XCTAssertNil(calendar.adventDay(date(2026, 11, 30)))
        XCTAssertEqual(calendar.adventDay(date(2026, 12, 1)), 1)
        XCTAssertEqual(calendar.adventDay(date(2026, 12, 24)), 24)
        XCTAssertNil(calendar.adventDay(date(2026, 12, 25)))
    }

    func testNextOccurrenceRollsToNextYear() {
        let restore = calendar.next(month: 1, day: 6, onOrAfter: date(2026, 12, 13))
        XCTAssertEqual(calendar.calendar.dateComponents([.year, .month, .day], from: restore),
                       DateComponents(year: 2027, month: 1, day: 6))
        let sameDay = calendar.next(month: 1, day: 6, onOrAfter: date(2027, 1, 6, 18))
        XCTAssertEqual(calendar.calendar.component(.year, from: sameDay), 2027)
    }

    func testNewYearWindow() {
        XCTAssertNil(calendar.secondsIntoNewYear(date(2026, 12, 31, 23, 59)))
        XCTAssertEqual(calendar.secondsIntoNewYear(date(2027, 1, 1, 0, 2)) ?? -1, 120, accuracy: 0.5)
        XCTAssertNil(calendar.secondsIntoNewYear(date(2027, 1, 1, 1, 0)))
    }

    func testSeasonsSwapInTheSouth() {
        XCTAssertEqual(Season.of(month: 12), .winter)
        XCTAssertEqual(Season.of(month: 4), .spring)
        XCTAssertEqual(Season.of(month: 7), .summer)
        XCTAssertEqual(Season.of(month: 10), .autumn)
        XCTAssertEqual(Season.of(month: 12, southernHemisphere: true), .summer)
        XCTAssertEqual(Season.of(month: 10, southernHemisphere: true), .spring)
    }
}
