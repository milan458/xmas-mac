// Twin of Sources/CozyKit/Weather.swift
using System.Globalization;
using System.Text.Json.Nodes;

namespace CozyKit;

/// What is falling.
public enum Precipitation { snow, rain, none }

public static class PrecipitationExtensions
{
    extension(Precipitation p)
    {
        public string rawValue => p switch
        {
            Precipitation.snow => "snow",
            Precipitation.rain => "rain",
            _ => "none",
        };
    }

    /// Swift's `Precipitation(rawValue:)`; nil for unknown text.
    public static Precipitation? from(string rawValue) => rawValue switch
    {
        "snow" => Precipitation.snow,
        "rain" => Precipitation.rain,
        "none" => Precipitation.none,
        _ => null,
    };
}

/// The weather to show: what falls and how hard (0...1, the same scale as the snowfall slider).
public record struct WeatherState
{
    public Precipitation precipitation;
    public double intensity;
    /// Short description for the panel, e.g. "Light snow".
    public string summary;
    /// Wind speed in metres per second (0 when unknown).
    public double windSpeed;
    /// Fog where you are: banks of it drift across the bottom of the screen.
    public bool fog;
    /// A thunderstorm: lightning now and then, and its thunder if sound is on.
    public bool thunder;

    public WeatherState(Precipitation precipitation, double intensity, string summary, double windSpeed = 0,
                        bool fog = false, bool thunder = false)
    {
        this.precipitation = precipitation;
        this.intensity = intensity;
        this.summary = summary;
        this.windSpeed = windSpeed;
        this.fog = fog;
        this.thunder = thunder;
    }
}

/// Reads MET Norway's locationforecast "compact" answer (api.met.no/weatherdata/locationforecast/2.0).
public static class ForecastReader
{
    /// The weather for the next hour from a compact forecast JSON document.
    public static WeatherState? current(byte[] from)
    {
        if (parseObject(from) is not JsonObject root
            || root["properties"] as JsonObject is not { } properties
            || properties["timeseries"] as JsonArray is not { } series
            || series.Count == 0 || series[0] as JsonObject is not { } first
            || first["data"] as JsonObject is not { } entry) return null;
        var nextHour = entry["next_1_hours"] as JsonObject;
        var symbol = string_((nextHour?["summary"] as JsonObject)?["symbol_code"]);
        var amount = number((nextHour?["details"] as JsonObject)?["precipitation_amount"]);
        var instant = (entry["instant"] as JsonObject)?["details"] as JsonObject;
        var temperature = number(instant?["air_temperature"]);
        var wind = number(instant?["wind_speed"]) ?? 0;
        var result = state(symbol ?? "", amount ?? 0, temperature);
        result.windSpeed = wind;
        if (wind >= 12 && result.precipitation == Precipitation.snow) result.summary += ", windy";
        return result;
    }

    /// Maps a MET symbol code (e.g. "lightsnowshowers_day", "heavyrain", "sleet") and the hour's
    /// precipitation in millimetres to what the app shows.
    public static WeatherState state(string symbol, double amount, double? temperature)
    {
        // Swift's split drops empty pieces.
        var code = symbol.Split('_', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? symbol;
        var result = precipitationState(code, amount, temperature);
        // "rainandthunder", "heavysnowshowersandthunder", ...
        if (code.EndsWith("andthunder", StringComparison.Ordinal))
        {
            result.thunder = true;
            result.summary += " and thunder";
        }
        result.fog = code == "fog";
        return result;
    }

    private static WeatherState precipitationState(string code, double amount, double? temperature)
    {
        double strength;
        string word;
        if (code.StartsWith("light", StringComparison.Ordinal)) { strength = 0.3; word = "Light"; }
        else if (code.StartsWith("heavy", StringComparison.Ordinal)) { strength = 0.9; word = "Heavy"; }
        else { strength = 0.6; word = ""; }
        // Precipitation amount nudges intensity: 0.5 mm/h is light, 4 mm/h and up is heavy.
        var fromAmount = Math.Min(1, Math.Max(0.15, amount / 4));
        var intensity = amount > 0 ? (strength + fromAmount) / 2 : strength;

        string label(string noun) => word.Length == 0 ? capitalized(noun) : $"{word} {noun}";
        if (code.Contains("snow")) return new WeatherState(Precipitation.snow, intensity, label("snow"));
        if (code.Contains("sleet")) return new WeatherState(Precipitation.snow, intensity * 0.7, label("sleet"));
        if (code.Contains("rain"))
        {
            // Near freezing, show snow: it reads better than rain on a winter desktop.
            if (temperature is { } t && t <= 0.5)
                return new WeatherState(Precipitation.snow, intensity, label("snow"));
            return new WeatherState(Precipitation.rain, intensity, label("rain"));
        }
        var calm = code switch
        {
            "clearsky" => "Clear",
            "fair" => "Fair",
            "partlycloudy" => "Partly cloudy",
            "cloudy" => "Cloudy",
            "fog" => "Fog",
            _ => "No snow",
        };
        return new WeatherState(Precipitation.none, 0, calm);
    }

    /// Reads Open-Meteo's "current" answer, asked for with
    /// `current=temperature_2m,weather_code,wind_speed_10m&wind_speed_unit=ms`. Used when MET
    /// Norway refuses the request. The WMO weather code is turned into the MET symbol it matches.
    public static WeatherState? openMeteoCurrent(byte[] from)
    {
        if (parseObject(from) is not JsonObject root
            || root["current"] as JsonObject is not { } current
            || number(current["weather_code"]) is not double codeValue) return null;
        var code = (int)codeValue;
        var temperature = number(current["temperature_2m"]);
        var wind = number(current["wind_speed_10m"]) ?? 0;
        var result = state(metSymbol(code), 0, temperature);
        result.windSpeed = wind;
        if (wind >= 12 && result.precipitation == Precipitation.snow) result.summary += ", windy";
        return result;
    }

    /// The MET symbol code for a WMO weather code (open-meteo.com/en/docs, "WMO Weather
    /// interpretation codes").
    public static string metSymbol(int wmo) => wmo switch
    {
        0 => "clearsky",
        1 => "fair",
        2 => "partlycloudy",
        3 => "cloudy",
        45 or 48 => "fog",
        51 or 61 or 80 => "lightrain",
        53 or 63 or 81 => "rain",
        55 or 65 or 82 => "heavyrain",
        95 => "rainandthunder",
        96 or 99 => "heavyrainandthunder",
        56 or 66 => "lightsleet",
        57 or 67 => "sleet",
        71 or 85 => "lightsnow",
        73 or 77 => "snow",
        75 or 86 => "heavysnow",
        _ => "",
    };

    /// Coordinates rounded to two decimals (about a kilometre), as sent to the forecast service.
    public static double roundedCoordinate(double value) => (value * 100).rounded() / 100;

    // JSONSerialization stand-ins: a top-level object or nil, and numbers as NSNumber reads them.
    private static JsonObject? parseObject(byte[] data)
    {
        try { return JsonNode.Parse(data) as JsonObject; }
        catch (Exception) { return null; }
    }

    private static double? number(JsonNode? node)
    {
        if (node is JsonValue v && v.GetValueKind() == System.Text.Json.JsonValueKind.Number && v.TryGetValue<double>(out var d)) return d;
        return null;
    }

    private static string? string_(JsonNode? node)
        => node is JsonValue v && v.GetValueKind() == System.Text.Json.JsonValueKind.String ? v.GetValue<string>() : null;

    // Foundation's `capitalized`: the first letter of each word upper-case, the rest lower-case.
    private static string capitalized(string s)
        => string.Join(" ", s.Split(' ').Select(w => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant()));
}
