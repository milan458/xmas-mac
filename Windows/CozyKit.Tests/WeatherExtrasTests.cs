// Twin of Tests/CozyKitTests/WeatherExtrasTests.swift
namespace CozyKit.Tests;

public class WeatherExtrasTests
{
    [Fact]
    public void testFogAndThunderFromMETSymbols()
    {
        var fog = ForecastReader.state("fog", 0, 4);
        XCTAssertTrue(fog.fog);
        XCTAssertFalse(fog.thunder);
        XCTAssertEqual(fog.precipitation, Precipitation.none);
        XCTAssertEqual(fog.summary, "Fog");

        var storm = ForecastReader.state("heavyrainandthunder", 5, 18);
        XCTAssertTrue(storm.thunder);
        XCTAssertEqual(storm.precipitation, Precipitation.rain);
        XCTAssertEqual(storm.summary, "Heavy rain and thunder");

        var snowStorm = ForecastReader.state("lightssnowshowersandthunder_night", 0.4, -3);
        XCTAssertTrue(snowStorm.thunder);
        XCTAssertEqual(snowStorm.precipitation, Precipitation.snow);

        var plain = ForecastReader.state("heavyrain", 6, 8);
        XCTAssertFalse(plain.thunder || plain.fog);
    }

    [Fact]
    public void testOpenMeteoThunderstormCodes()
    {
        XCTAssertEqual(ForecastReader.metSymbol(95), "rainandthunder");
        XCTAssertEqual(ForecastReader.metSymbol(99), "heavyrainandthunder");
        XCTAssertEqual(ForecastReader.metSymbol(45), "fog");
        XCTAssertTrue(ForecastReader.state(ForecastReader.metSymbol(96), 0, 20).thunder);
    }

    [Fact]
    public void testPresets()
    {
        XCTAssertEqual(WeatherPreset.all.Select(p => p.id).ToHashSet().Count, WeatherPreset.all.Count);
        foreach (var preset in WeatherPreset.all)
        {
            XCTAssertTrue(new[] { "snow", "rain", "seasons" }.Contains(preset.weather), preset.id);
            XCTAssertTrue(R.closed(0.05, SnowPreset.maxIntensity).contains(preset.intensity), preset.id);
            XCTAssertEqual(preset.weather == "seasons", preset.season != null, preset.id);
            // The scenes are checked when the tests run inside the repository.
            if (preset.scene is { } scene && repo is { } root && Directory.Exists(Path.Combine(root, "Assets", "SaverScenes")))
            {
                XCTAssertTrue(File.Exists(Path.Combine(root, "Assets", "SaverScenes", scene + ".jpg")), scene);
            }
        }
        XCTAssertEqual(WeatherPreset.named("quiet-night")?.title, "Quiet night");
        XCTAssertNil(WeatherPreset.named("hail"));
    }

    [Fact]
    public void testThunderIsOccasional()
    {
        var rng = new SplitMix64(7);
        var time = 0.0;
        for (int i = 0; i < 100; i++)
        {
            var next = Thunder.nextStrike(time, ref rng);
            XCTAssertGreaterThanOrEqual(next - time, 14.0);
            time = next;
        }
        XCTAssertEqual(Thunder.flashKeyTimes.Count, Thunder.flashOpacity.Count);
        // Never a full white-out: a flash, not a strobe.
        XCTAssertLessThanOrEqual(Thunder.flashOpacity.Max(), 0.35);
    }

    [Fact]
    public void testFogStaysLowAndFaint()
    {
        foreach (var bank in FogBank.banks)
        {
            XCTAssertLessThanOrEqual(bank.height, 0.5);
            XCTAssertLessThanOrEqual(bank.opacity, 0.25);
            XCTAssertGreaterThanOrEqual(bank.period, 60.0);
        }
    }

    // The repository root: the folder above Windows/ that holds Assets/, found from the test binary.
    private static readonly string? repo = findRepo();

    private static string? findRepo()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "Assets")) && Directory.Exists(Path.Combine(dir.FullName, "Windows")))
                return dir.FullName;
        return null;
    }
}
