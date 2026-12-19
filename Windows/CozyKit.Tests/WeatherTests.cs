// Twin of Tests/CozyKitTests/WeatherTests.swift
using System.Text;

namespace CozyKit.Tests;

public class WeatherTests
{
    [Fact]
    public void testSymbolsMapToWhatFalls()
    {
        XCTAssertEqual(ForecastReader.state("lightsnowshowers_day", 0.4, -2).precipitation, Precipitation.snow);
        XCTAssertEqual(ForecastReader.state("heavyrain", 6, 8).precipitation, Precipitation.rain);
        XCTAssertEqual(ForecastReader.state("rain", 1, 0).precipitation, Precipitation.snow);
        XCTAssertEqual(ForecastReader.state("clearsky_night", 0, -5).precipitation, Precipitation.none);
        XCTAssertEqual(ForecastReader.state("clearsky_night", 0, -5).summary, "Clear");
        var light = ForecastReader.state("lightsnow", 0.2, -1);
        var heavy = ForecastReader.state("heavysnow", 5, -1);
        XCTAssertLessThan(light.intensity, heavy.intensity);
        XCTAssertEqual(light.summary, "Light snow");
    }

    [Fact]
    public void testReadsCompactForecast()
    {
        var json = """
        {"type":"Feature","properties":{"timeseries":[{"time":"2026-12-13T10:00:00Z","data":{
          "instant":{"details":{"air_temperature":-3.1,"wind_speed":4.2}},
          "next_1_hours":{"summary":{"symbol_code":"snow"},"details":{"precipitation_amount":1.2}}}}]}}
        """;
        var state = XCTUnwrap(ForecastReader.current(Encoding.UTF8.GetBytes(json)));
        XCTAssertEqual(state.precipitation, Precipitation.snow);
        XCTAssertEqual(state.summary, "Snow");
        XCTAssertEqual(state.windSpeed, 4.2, 1e-9);
        XCTAssertNil(ForecastReader.current(Encoding.UTF8.GetBytes("{}")));
        XCTAssertEqual(ForecastReader.roundedCoordinate(59.91234), 59.91, 1e-9);
    }

    [Fact]
    public void testReadsOpenMeteoCurrent()
    {
        var json = """{"current":{"time":"2026-12-13T12:00","temperature_2m":-2.5,"weather_code":75,"wind_speed_10m":13.1}}""";
        var state = XCTUnwrap(ForecastReader.openMeteoCurrent(Encoding.UTF8.GetBytes(json)));
        XCTAssertEqual(state.precipitation, Precipitation.snow);
        XCTAssertGreaterThan(state.intensity, 0.8);
        XCTAssertEqual(state.windSpeed, 13.1, 0.001);
        XCTAssertEqual(state.summary, "Heavy snow, windy");

        var rain = XCTUnwrap(ForecastReader.openMeteoCurrent(Encoding.UTF8.GetBytes("""{"current":{"temperature_2m":8,"weather_code":61}}""")));
        XCTAssertEqual(rain.precipitation, Precipitation.rain);
        var clear = XCTUnwrap(ForecastReader.openMeteoCurrent(Encoding.UTF8.GetBytes("""{"current":{"weather_code":0}}""")));
        XCTAssertEqual(clear.precipitation, Precipitation.none);
        XCTAssertEqual(clear.summary, "Clear");
        XCTAssertNil(ForecastReader.openMeteoCurrent(Encoding.UTF8.GetBytes("<html>")));
    }

    [Fact]
    public void testGustsOnlyInAStorm()
    {
        var wind = new WindModel();
        var times = new List<double>();
        for (int i = 0; i * 0.25 <= 600; i++) times.Add(i * 0.25);
        var calm = times.Select(t => wind.velocity(t, storm: 0)).ToList();
        XCTAssertLessThan(calm.Select(Math.Abs).Max(), 40.0);
        var storm = times.Select(t => wind.velocity(t, storm: 1)).ToList();
        XCTAssertGreaterThan(storm.Max(), 300.0, "a blizzard has strong gusts");
        // Gusts come and go: much of the time the wind is well below a gust.
        XCTAssertGreaterThan(storm.Count(v => v < 120), storm.Count / 5);
        foreach (var t in times)
        {
            var b = wind.burst(t, 1);
            XCTAssert(b >= 0 && b <= 1);
        }
        XCTAssertEqual(WindModel.storm(0.3), 0.0);
        XCTAssertEqual(WindModel.storm(1), 1.0);
        XCTAssertEqual(WindModel.stormFromWindSpeed(20), 1.0);
    }
}
