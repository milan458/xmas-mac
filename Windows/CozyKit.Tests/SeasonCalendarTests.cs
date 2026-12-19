// Twin of Tests/CozyKitTests/SeasonCalendarTests.swift
namespace CozyKit.Tests;

public class SeasonCalendarTests
{
    private SeasonCalendar calendar = new(TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"));

    private DateTime date(int year, int month, int day, int hour = 12, int minute = 0)
        => calendar.calendar.date(year, month, day, hour, minute);

    [Fact]
    public void testHemisphereGuess()
    {
        XCTAssertTrue(Season.guessSouthernHemisphere("Australia/Sydney"));
        XCTAssertTrue(Season.guessSouthernHemisphere("America/Argentina/Buenos_Aires"));
        XCTAssertFalse(Season.guessSouthernHemisphere("Asia/Kolkata"));
        XCTAssertFalse(Season.guessSouthernHemisphere("Europe/London"));
    }

    [Fact]
    public void testChristmasCountdown()
    {
        XCTAssertEqual(calendar.daysUntilChristmas(date(2026, 12, 13)), 12);
        XCTAssertEqual(calendar.daysUntilChristmas(date(2026, 12, 24, 23, 59)), 1);
        XCTAssertEqual(calendar.daysUntilChristmas(date(2026, 12, 25, 0, 1)), 0);
        XCTAssertEqual(calendar.daysUntilChristmas(date(2026, 12, 26)), 364);
        XCTAssertEqual(calendar.countdownText(date(2026, 12, 25)), "Merry Christmas!");
        XCTAssertEqual(calendar.countdownText(date(2026, 12, 13)), "12 sleeps until Christmas");
    }

    [Fact]
    public void testAdventDays()
    {
        XCTAssertNil(calendar.adventDay(date(2026, 11, 30)));
        XCTAssertEqual(calendar.adventDay(date(2026, 12, 1)), 1);
        XCTAssertEqual(calendar.adventDay(date(2026, 12, 24)), 24);
        XCTAssertNil(calendar.adventDay(date(2026, 12, 25)));
    }

    [Fact]
    public void testNextOccurrenceRollsToNextYear()
    {
        var restore = calendar.next(1, 6, date(2026, 12, 13));
        var parts = calendar.calendar.local(restore);
        XCTAssertEqual((parts.Year, parts.Month, parts.Day), (2027, 1, 6));
        var sameDay = calendar.next(1, 6, date(2027, 1, 6, 18));
        XCTAssertEqual(calendar.calendar.local(sameDay).Year, 2027);
    }

    [Fact]
    public void testNewYearWindow()
    {
        XCTAssertNil(calendar.secondsIntoNewYear(date(2026, 12, 31, 23, 59)));
        XCTAssertEqual(calendar.secondsIntoNewYear(date(2027, 1, 1, 0, 2)) ?? -1, 120, 0.5);
        XCTAssertNil(calendar.secondsIntoNewYear(date(2027, 1, 1, 1, 0)));
    }

    [Fact]
    public void testSeasonsSwapInTheSouth()
    {
        XCTAssertEqual(Season.of(12), Season.winter);
        XCTAssertEqual(Season.of(4), Season.spring);
        XCTAssertEqual(Season.of(7), Season.summer);
        XCTAssertEqual(Season.of(10), Season.autumn);
        XCTAssertEqual(Season.of(12, southernHemisphere: true), Season.summer);
        XCTAssertEqual(Season.of(10, southernHemisphere: true), Season.spring);
    }
}
