import XCTest
@testable import CozyKit

final class WeatherTests: XCTestCase {
    func testSymbolsMapToWhatFalls() {
        XCTAssertEqual(ForecastReader.state(symbol: "lightsnowshowers_day", amount: 0.4, temperature: -2).precipitation, .snow)
        XCTAssertEqual(ForecastReader.state(symbol: "heavyrain", amount: 6, temperature: 8).precipitation, .rain)
        XCTAssertEqual(ForecastReader.state(symbol: "rain", amount: 1, temperature: 0).precipitation, .snow)
        XCTAssertEqual(ForecastReader.state(symbol: "clearsky_night", amount: 0, temperature: -5).precipitation, .none)
        XCTAssertEqual(ForecastReader.state(symbol: "clearsky_night", amount: 0, temperature: -5).summary, "Clear")
        let light = ForecastReader.state(symbol: "lightsnow", amount: 0.2, temperature: -1)
        let heavy = ForecastReader.state(symbol: "heavysnow", amount: 5, temperature: -1)
        XCTAssertLessThan(light.intensity, heavy.intensity)
        XCTAssertEqual(light.summary, "Light snow")
    }

    func testReadsCompactForecast() throws {
        let json = """
        {"type":"Feature","properties":{"timeseries":[{"time":"2026-12-13T10:00:00Z","data":{
          "instant":{"details":{"air_temperature":-3.1,"wind_speed":4.2}},
          "next_1_hours":{"summary":{"symbol_code":"snow"},"details":{"precipitation_amount":1.2}}}}]}}
        """
        let state = try XCTUnwrap(ForecastReader.current(from: Data(json.utf8)))
        XCTAssertEqual(state.precipitation, .snow)
        XCTAssertEqual(state.summary, "Snow")
        XCTAssertEqual(state.windSpeed, 4.2, accuracy: 1e-9)
        XCTAssertNil(ForecastReader.current(from: Data("{}".utf8)))
        XCTAssertEqual(ForecastReader.roundedCoordinate(59.91234), 59.91, accuracy: 1e-9)
    }

    func testReadsOpenMeteoCurrent() throws {
        let json = #"{"current":{"time":"2026-12-13T12:00","temperature_2m":-2.5,"weather_code":75,"wind_speed_10m":13.1}}"#
        let state = try XCTUnwrap(ForecastReader.openMeteoCurrent(from: Data(json.utf8)))
        XCTAssertEqual(state.precipitation, .snow)
        XCTAssertGreaterThan(state.intensity, 0.8)
        XCTAssertEqual(state.windSpeed, 13.1, accuracy: 0.001)
        XCTAssertEqual(state.summary, "Heavy snow, windy")

        let rain = try XCTUnwrap(ForecastReader.openMeteoCurrent(from: Data(#"{"current":{"temperature_2m":8,"weather_code":61}}"#.utf8)))
        XCTAssertEqual(rain.precipitation, .rain)
        let clear = try XCTUnwrap(ForecastReader.openMeteoCurrent(from: Data(#"{"current":{"weather_code":0}}"#.utf8)))
        XCTAssertEqual(clear.precipitation, .none)
        XCTAssertEqual(clear.summary, "Clear")
        XCTAssertNil(ForecastReader.openMeteoCurrent(from: Data("<html>".utf8)))
    }

    func testGustsOnlyInAStorm() {
        let wind = WindModel()
        let times = stride(from: 0.0, through: 600, by: 0.25)
        let calm = times.map { wind.velocity(at: $0, storm: 0) }
        XCTAssertLessThan(calm.map(abs).max()!, 40)
        let storm = times.map { wind.velocity(at: $0, storm: 1) }
        XCTAssertGreaterThan(storm.max()!, 300, "a blizzard has strong gusts")
        // Gusts come and go: much of the time the wind is well below a gust.
        XCTAssertGreaterThan(storm.filter { $0 < 120 }.count, storm.count / 5)
        for t in times {
            let b = wind.burst(at: t, storm: 1)
            XCTAssert(b >= 0 && b <= 1)
        }
        XCTAssertEqual(WindModel.storm(intensity: 0.3), 0)
        XCTAssertEqual(WindModel.storm(intensity: 1), 1)
        XCTAssertEqual(WindModel.storm(windSpeed: 20), 1)
    }
}
