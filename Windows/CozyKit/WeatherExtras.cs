// Twin of Sources/CozyKit/WeatherExtras.swift
namespace CozyKit;

/// A ready-made mood: weather, snowfall, fog, thunder, sound and a desktop scene in one click
/// (docs/CHANGE_PLAN.md, 2.9).
/// - weather: "snow", "rain" or "seasons" (AppSettings.Weather).
/// - season: for "seasons", the season to show.
/// - scene: a desktop scene (Wallpapers.scenes), or nil to leave the desktop alone.
public readonly record struct WeatherPreset(string id, string title, string weather, Season? season, double intensity,
                                            bool fog, bool thunder, bool sound, string? scene)
{
    public static readonly IReadOnlyList<WeatherPreset> all = new List<WeatherPreset>
    {
        new("quiet-night", "Quiet night", "snow", null, 0.2, false, false, true, "winter_lake"),
        new("blizzard", "Blizzard", "snow", null, 1.3, true, false, true, "winter_valley"),
        new("spring-rain", "Spring rain", "rain", null, 0.45, true, false, true, "spring_lake"),
        new("summer-storm", "Summer storm", "rain", null, 0.9, false, true, true, "summer_meadow"),
        new("golden-autumn", "Golden autumn", "seasons", Season.autumn, 0.5, false, false, false, "autumn_lane"),
    };

    public static WeatherPreset? named(string id)
    {
        foreach (var p in all) if (p.id == id) return p;
        return null;
    }
}

/// When lightning strikes and when its thunder is heard.
public static class Thunder
{
    /// Seconds from one strike to the next: now and then, never a strobe.
    public static readonly ClosedRange<double> interval = R.closed(14.0, 40.0);
    /// Seconds from the flash to the sound: the storm is a few kilometres away.
    public static readonly ClosedRange<double> soundDelay = R.closed(0.8, 3.5);
    /// The flash's brightness over its 0.6 seconds: a bright stroke, a dip, a weaker return stroke.
    public static readonly IReadOnlyList<double> flashKeyTimes = [0, 0.08, 0.2, 0.32, 1];
    public static readonly IReadOnlyList<double> flashOpacity = [0, 0.32, 0.06, 0.2, 0];
    public const double flashDuration = 0.6;

    public static double nextStrike<G>(double after, ref G rng) where G : struct, IRandomNumberGenerator
        => after + SwiftRandom.random(interval, ref rng);
}

/// The slow, translucent banks of fog drifting across the bottom of the screen.
/// - height: centre height as a fraction of the screen height, from the bottom.
/// - thickness: bank height as a fraction of the screen height.
/// - opacity: peak opacity at full fog.
/// - period: seconds for one drift across and back.
/// - drift: how far it drifts, as a fraction of the screen width.
public record struct FogBank(double height, double thickness, double opacity, double period, double drift)
{
    public static readonly IReadOnlyList<FogBank> banks = new List<FogBank>
    {
        new(0.08, 0.35, 0.22, 140, 0.25),
        new(0.22, 0.4, 0.14, 200, 0.3),
        new(0.4, 0.45, 0.08, 260, 0.35),
    };
}
