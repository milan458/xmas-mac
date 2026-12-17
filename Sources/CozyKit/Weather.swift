import Foundation

/// What is falling.
public enum Precipitation: String, Equatable, Sendable {
    case snow
    case rain
    case none
}

/// The weather to show: what falls and how hard (0...1, the same scale as the snowfall slider).
public struct WeatherState: Equatable, Sendable {
    public var precipitation: Precipitation
    public var intensity: Double
    /// Short description for the panel, e.g. "Light snow".
    public var summary: String
    /// Wind speed in metres per second (0 when unknown).
    public var windSpeed: Double
    /// Fog where you are: banks of it drift across the bottom of the screen.
    public var fog: Bool
    /// A thunderstorm: lightning now and then, and its thunder if sound is on.
    public var thunder: Bool

    public init(precipitation: Precipitation, intensity: Double, summary: String, windSpeed: Double = 0,
                fog: Bool = false, thunder: Bool = false) {
        self.precipitation = precipitation
        self.intensity = intensity
        self.summary = summary
        self.windSpeed = windSpeed
        self.fog = fog
        self.thunder = thunder
    }
}

/// Reads MET Norway's locationforecast "compact" answer (api.met.no/weatherdata/locationforecast/2.0).
public enum ForecastReader {
    /// The weather for the next hour from a compact forecast JSON document.
    public static func current(from data: Data) -> WeatherState? {
        guard let root = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
              let properties = root["properties"] as? [String: Any],
              let series = properties["timeseries"] as? [[String: Any]],
              let first = series.first,
              let entry = first["data"] as? [String: Any] else { return nil }
        let nextHour = entry["next_1_hours"] as? [String: Any]
        let symbol = (nextHour?["summary"] as? [String: Any])?["symbol_code"] as? String
        let amount = ((nextHour?["details"] as? [String: Any])?["precipitation_amount"] as? NSNumber)?.doubleValue
        let instant = (entry["instant"] as? [String: Any])?["details"] as? [String: Any]
        let temperature = (instant?["air_temperature"] as? NSNumber)?.doubleValue
        let wind = (instant?["wind_speed"] as? NSNumber)?.doubleValue ?? 0
        var result = state(symbol: symbol ?? "", amount: amount ?? 0, temperature: temperature)
        result.windSpeed = wind
        if wind >= 12, result.precipitation == .snow { result.summary += ", windy" }
        return result
    }

    /// Maps a MET symbol code (e.g. "lightsnowshowers_day", "heavyrain", "sleet") and the hour's
    /// precipitation in millimetres to what the app shows.
    public static func state(symbol: String, amount: Double, temperature: Double?) -> WeatherState {
        let code = symbol.split(separator: "_").first.map(String.init) ?? symbol
        var result = precipitationState(code: code, amount: amount, temperature: temperature)
        // "rainandthunder", "heavysnowshowersandthunder", ...
        if code.hasSuffix("andthunder") {
            result.thunder = true
            result.summary += " and thunder"
        }
        result.fog = code == "fog"
        return result
    }

    private static func precipitationState(code: String, amount: Double, temperature: Double?) -> WeatherState {
        let strength: Double
        let word: String
        if code.hasPrefix("light") { strength = 0.3; word = "Light" }
        else if code.hasPrefix("heavy") { strength = 0.9; word = "Heavy" }
        else { strength = 0.6; word = "" }
        // Precipitation amount nudges intensity: 0.5 mm/h is light, 4 mm/h and up is heavy.
        let fromAmount = min(1, max(0.15, amount / 4))
        let intensity = amount > 0 ? (strength + fromAmount) / 2 : strength

        func label(_ noun: String) -> String { word.isEmpty ? noun.capitalized : "\(word) \(noun)" }
        if code.contains("snow") { return WeatherState(precipitation: .snow, intensity: intensity, summary: label("snow")) }
        if code.contains("sleet") { return WeatherState(precipitation: .snow, intensity: intensity * 0.7, summary: label("sleet")) }
        if code.contains("rain") {
            // Near freezing, show snow: it reads better than rain on a winter desktop.
            if let temperature, temperature <= 0.5 {
                return WeatherState(precipitation: .snow, intensity: intensity, summary: label("snow"))
            }
            return WeatherState(precipitation: .rain, intensity: intensity, summary: label("rain"))
        }
        let calm: String
        switch code {
        case "clearsky": calm = "Clear"
        case "fair": calm = "Fair"
        case "partlycloudy": calm = "Partly cloudy"
        case "cloudy": calm = "Cloudy"
        case "fog": calm = "Fog"
        default: calm = "No snow"
        }
        return WeatherState(precipitation: .none, intensity: 0, summary: calm)
    }

    /// Reads Open-Meteo's "current" answer, asked for with
    /// `current=temperature_2m,weather_code,wind_speed_10m&wind_speed_unit=ms`. Used when MET
    /// Norway refuses the request. The WMO weather code is turned into the MET symbol it matches.
    public static func openMeteoCurrent(from data: Data) -> WeatherState? {
        guard let root = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
              let current = root["current"] as? [String: Any],
              let code = (current["weather_code"] as? NSNumber)?.intValue else { return nil }
        let temperature = (current["temperature_2m"] as? NSNumber)?.doubleValue
        let wind = (current["wind_speed_10m"] as? NSNumber)?.doubleValue ?? 0
        var result = state(symbol: metSymbol(wmo: code), amount: 0, temperature: temperature)
        result.windSpeed = wind
        if wind >= 12, result.precipitation == .snow { result.summary += ", windy" }
        return result
    }

    /// The MET symbol code for a WMO weather code (open-meteo.com/en/docs, "WMO Weather
    /// interpretation codes").
    public static func metSymbol(wmo code: Int) -> String {
        switch code {
        case 0: return "clearsky"
        case 1: return "fair"
        case 2: return "partlycloudy"
        case 3: return "cloudy"
        case 45, 48: return "fog"
        case 51, 61, 80: return "lightrain"
        case 53, 63, 81: return "rain"
        case 55, 65, 82: return "heavyrain"
        case 95: return "rainandthunder"
        case 96, 99: return "heavyrainandthunder"
        case 56, 66: return "lightsleet"
        case 57, 67: return "sleet"
        case 71, 85: return "lightsnow"
        case 73, 77: return "snow"
        case 75, 86: return "heavysnow"
        default: return ""
        }
    }

    /// Coordinates rounded to two decimals (about a kilometre), as sent to the forecast service.
    public static func roundedCoordinate(_ value: Double) -> Double {
        (value * 100).rounded() / 100
    }
}
