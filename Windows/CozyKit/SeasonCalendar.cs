// Twin of Sources/CozyKit/SeasonCalendar.swift
namespace CozyKit;

/// The time of year, for "Seasons" mode: what falls from the sky.
public enum Season { winter, spring, summer, autumn }

public static class SeasonExtensions
{
    extension(Season s)
    {
        public string rawValue => s switch
        {
            Season.winter => "winter",
            Season.spring => "spring",
            Season.summer => "summer",
            _ => "autumn",
        };
    }

    extension(Season)
    {
        public static IReadOnlyList<Season> allCases => [Season.winter, Season.spring, Season.summer, Season.autumn];

        /// Meteorological seasons (whole months). In the southern hemisphere they are swapped.
        public static Season of(int month, bool southernHemisphere = false)
        {
            Season north = month switch
            {
                >= 3 and <= 5 => Season.spring,
                >= 6 and <= 8 => Season.summer,
                >= 9 and <= 11 => Season.autumn,
                _ => Season.winter,
            };
            if (!southernHemisphere) return north;
            return north switch
            {
                Season.winter => Season.summer,
                Season.summer => Season.winter,
                Season.spring => Season.autumn,
                _ => Season.spring,
            };
        }

        /// A guess at the hemisphere from a time zone identifier such as "Australia/Sydney".
        public static bool guessSouthernHemisphere(string timeZoneID)
        {
            string[] south = ["Australia/", "Pacific/Auckland", "Pacific/Chatham", "America/Argentina", "America/Sao_Paulo",
                              "America/Santiago", "America/Montevideo", "America/Asuncion", "America/La_Paz", "America/Lima",
                              "Africa/Johannesburg", "Africa/Maputo", "Africa/Harare", "Africa/Windhoek", "Indian/Mauritius",
                              "Antarctica/"];
            return south.Any(p => timeZoneID.StartsWith(p, StringComparison.Ordinal));
        }
    }

    /// Swift's `Season(rawValue:)`; nil for unknown text.
    public static Season? from(string rawValue) => rawValue switch
    {
        "winter" => Season.winter,
        "spring" => Season.spring,
        "summer" => Season.summer,
        "autumn" => Season.autumn,
        _ => null,
    };
}

/// Swift's `Calendar` stands in as a `TimeZoneInfo` with the Gregorian calendar (Windows/README.md, "Dates").
/// Dates are `DateTime`s in UTC; these turn them into the zone's wall-clock parts and back.
public static class CalendarExtensions
{
    extension(TimeZoneInfo zone)
    {
        /// The wall-clock time in this zone (Kind Unspecified).
        public DateTime local(DateTime date) => TimeZoneInfo.ConvertTimeFromUtc(asUtc(date), zone);

        /// `calendar.date(from: DateComponents(year:month:day:hour:minute:))`. Out-of-range days roll
        /// over as Swift's lenient calendar does (31 April is 1 May); a time in a clock-change gap moves on.
        public DateTime date(int year, int month, int day, int hour = 0, int minute = 0, int second = 0)
        {
            var wall = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Unspecified)
                .AddDays(day - 1).AddHours(hour).AddMinutes(minute).AddSeconds(second);
            while (zone.IsInvalidTime(wall)) wall = wall.AddMinutes(30);
            return TimeZoneInfo.ConvertTimeToUtc(wall, zone);
        }

        /// `calendar.startOfDay(for:)`.
        public DateTime startOfDay(DateTime date)
        {
            var d = zone.local(date);
            return zone.date(d.Year, d.Month, d.Day);
        }
    }

    internal static DateTime asUtc(DateTime d) => d.Kind switch
    {
        DateTimeKind.Utc => d,
        DateTimeKind.Local => d.ToUniversalTime(),
        _ => DateTime.SpecifyKind(d, DateTimeKind.Utc),
    };
}

/// Dates the app cares about: the Christmas countdown, the advent surprise, New Year, and the day
/// dressed folders go back to normal. All in the user's own calendar and time zone.
public struct SeasonCalendar
{
    private TimeZoneInfo? zone;

    public TimeZoneInfo calendar
    {
        readonly get => zone ?? TimeZoneInfo.Local;
        set => zone = value;
    }

    public SeasonCalendar(TimeZoneInfo? calendar = null)
    {
        zone = calendar ?? TimeZoneInfo.Local;
    }

    public SeasonCalendar() : this(null) { }

    /// The first moment of `month`/`day` that is not before the start of `date`'s day. So on the day
    /// itself it returns today.
    public readonly DateTime next(int month, int day, DateTime onOrAfter)
    {
        var today = calendar.startOfDay(onOrAfter);
        var year = calendar.local(today).Year;
        foreach (var candidateYear in new[] { year, year + 1 })
        {
            var candidate = calendar.date(candidateYear, month, day);
            if (candidate >= today) return candidate;
        }
        return today;
    }

    /// Whole days until Christmas Day: 0 on the 25th, 1 on Christmas Eve, about 364 on Boxing Day.
    public readonly int daysUntilChristmas(DateTime from)
    {
        var christmas = next(12, 25, from);
        var start = calendar.local(calendar.startOfDay(from)).Date;
        var end = calendar.local(christmas).Date;
        return (end - start).Days;
    }

    public readonly bool isChristmasDay(DateTime date)
    {
        var parts = calendar.local(date);
        return parts.Month == 12 && parts.Day == 25;
    }

    /// 1 on 1 December up to 24 on Christmas Eve; nil the rest of the year.
    public readonly int? adventDay(DateTime date)
    {
        var parts = calendar.local(date);
        if (!(parts.Month == 12 && parts.Day >= 1 && parts.Day <= 24)) return null;
        return parts.Day;
    }

    /// Seconds since midnight on New Year's Day, during the first `window` seconds of the year;
    /// nil otherwise. Drives the New Year sparkle.
    public readonly double? secondsIntoNewYear(DateTime date, double window = 15 * 60)
    {
        var parts = calendar.local(date);
        if (!(parts.Month == 1 && parts.Day == 1)) return null;
        var elapsed = (CalendarExtensions.asUtc(date) - calendar.startOfDay(date)).TotalSeconds;
        return elapsed < window ? elapsed : null;
    }

    /// A short line for the panel, e.g. "12 sleeps until Christmas".
    public readonly string countdownText(DateTime from)
    {
        var days = daysUntilChristmas(from);
        return days switch
        {
            0 => "Merry Christmas!",
            1 => "Christmas Eve: 1 sleep to go",
            _ => $"{days} sleeps until Christmas",
        };
    }
}

/// "Drift until Christmas" (docs/CHANGE_PLAN.md, 2.10): the drift along the bottom of the screen may
/// grow a little deeper each day from 1 December, reaching its full depth on Christmas Day.
public static class ChristmasDrift
{
    /// The share of the full depth on 1 December.
    public const double firstDay = 0.3;

    /// The ceiling for a date, or nil outside 1 to 25 December (the drift is its usual depth).
    public static double? ceiling(DateTime on, SeasonCalendar? calendar = null)
    {
        var cal = calendar ?? new SeasonCalendar();
        var parts = cal.calendar.local(on);
        if (!(parts.Month == 12 && parts.Day >= 1 && parts.Day <= 25)) return null;
        return firstDay + (1 - firstDay) * (parts.Day - 1) / 24.0;
    }

    /// The marker's words: "8 days to Christmas", "1 day to Christmas", "Christmas Day".
    public static string? markerText(DateTime on, SeasonCalendar? calendar = null)
    {
        var cal = calendar ?? new SeasonCalendar();
        if (ceiling(on, cal) is null) return null;
        var days = cal.daysUntilChristmas(on);
        return days switch
        {
            0 => "Christmas Day",
            1 => "1 day to Christmas",
            _ => $"{days} days to Christmas",
        };
    }
}

/// The menu bar icon's dot: today's advent surprise is out and the panel hasn't been opened since.
public static class SurpriseDot
{
    /// "2026-12-17": the day key stored when the panel is opened.
    public static string dayKey(DateTime date, TimeZoneInfo? calendar = null)
    {
        var parts = (calendar ?? TimeZoneInfo.Local).local(date);
        return $"{parts.Year:0000}-{parts.Month:00}-{parts.Day:00}";
    }

    public static bool shows(DateTime on, bool adventOn, string? seenDay, SeasonCalendar? calendar = null)
    {
        var cal = calendar ?? new SeasonCalendar();
        return adventOn && cal.adventDay(on) != null && seenDay != dayKey(on, cal.calendar);
    }
}
