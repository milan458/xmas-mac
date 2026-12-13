import Foundation

/// The time of year, for "Seasons" mode: what falls from the sky.
public enum Season: String, CaseIterable, Sendable {
    case winter, spring, summer, autumn

    /// Meteorological seasons (whole months). In the southern hemisphere they are swapped.
    public static func of(month: Int, southernHemisphere: Bool = false) -> Season {
        let north: Season
        switch month {
        case 3...5: north = .spring
        case 6...8: north = .summer
        case 9...11: north = .autumn
        default: north = .winter
        }
        guard southernHemisphere else { return north }
        switch north {
        case .winter: return .summer
        case .summer: return .winter
        case .spring: return .autumn
        case .autumn: return .spring
        }
    }

    /// A guess at the hemisphere from a time zone identifier such as "Australia/Sydney".
    public static func guessSouthernHemisphere(timeZoneID: String) -> Bool {
        let south = ["Australia/", "Pacific/Auckland", "Pacific/Chatham", "America/Argentina", "America/Sao_Paulo",
                     "America/Santiago", "America/Montevideo", "America/Asuncion", "America/La_Paz", "America/Lima",
                     "Africa/Johannesburg", "Africa/Maputo", "Africa/Harare", "Africa/Windhoek", "Indian/Mauritius",
                     "Antarctica/"]
        return south.contains { timeZoneID.hasPrefix($0) }
    }
}

/// Dates the app cares about: the Christmas countdown, the advent surprise, New Year, and the day
/// dressed folders go back to normal. All in the user's own calendar and time zone.
public struct SeasonCalendar: Sendable {
    public var calendar: Calendar

    public init(calendar: Calendar = .current) {
        self.calendar = calendar
    }

    /// The first moment of `month`/`day` that is not before the start of `date`'s day. So on the day
    /// itself it returns today.
    public func next(month: Int, day: Int, onOrAfter date: Date) -> Date {
        let today = calendar.startOfDay(for: date)
        let year = calendar.component(.year, from: today)
        for candidateYear in [year, year + 1] {
            if let candidate = calendar.date(from: DateComponents(year: candidateYear, month: month, day: day)),
               candidate >= today {
                return candidate
            }
        }
        return today
    }

    /// Whole days until Christmas Day: 0 on the 25th, 1 on Christmas Eve, about 364 on Boxing Day.
    public func daysUntilChristmas(from date: Date) -> Int {
        let christmas = next(month: 12, day: 25, onOrAfter: date)
        return calendar.dateComponents([.day], from: calendar.startOfDay(for: date), to: christmas).day ?? 0
    }

    public func isChristmasDay(_ date: Date) -> Bool {
        let parts = calendar.dateComponents([.month, .day], from: date)
        return parts.month == 12 && parts.day == 25
    }

    /// 1 on 1 December up to 24 on Christmas Eve; nil the rest of the year.
    public func adventDay(_ date: Date) -> Int? {
        let parts = calendar.dateComponents([.month, .day], from: date)
        guard parts.month == 12, let day = parts.day, (1...24).contains(day) else { return nil }
        return day
    }

    /// Seconds since midnight on New Year's Day, during the first `window` seconds of the year;
    /// nil otherwise. Drives the New Year sparkle.
    public func secondsIntoNewYear(_ date: Date, window: TimeInterval = 15 * 60) -> TimeInterval? {
        let parts = calendar.dateComponents([.month, .day], from: date)
        guard parts.month == 1, parts.day == 1 else { return nil }
        let elapsed = date.timeIntervalSince(calendar.startOfDay(for: date))
        return elapsed < window ? elapsed : nil
    }

    /// A short line for the panel, e.g. "12 sleeps until Christmas".
    public func countdownText(from date: Date) -> String {
        let days = daysUntilChristmas(from: date)
        switch days {
        case 0: return "Merry Christmas!"
        case 1: return "Christmas Eve: 1 sleep to go"
        default: return "\(days) sleeps until Christmas"
        }
    }
}
