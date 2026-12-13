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
          "instant":{"details":{"air_temperature":-3.1}},
          "next_1_hours":{"summary":{"symbol_code":"snow"},"details":{"precipitation_amount":1.2}}}}]}}
        """
        let state = try XCTUnwrap(ForecastReader.current(from: Data(json.utf8)))
        XCTAssertEqual(state.precipitation, .snow)
        XCTAssertEqual(state.summary, "Snow")
        XCTAssertNil(ForecastReader.current(from: Data("{}".utf8)))
        XCTAssertEqual(ForecastReader.roundedCoordinate(59.91234), 59.91, accuracy: 1e-9)
    }
}
