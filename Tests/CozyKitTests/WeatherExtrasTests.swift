import XCTest
@testable import CozyKit

final class WeatherExtrasTests: XCTestCase {
    func testFogAndThunderFromMETSymbols() {
        let fog = ForecastReader.state(symbol: "fog", amount: 0, temperature: 4)
        XCTAssertTrue(fog.fog)
        XCTAssertFalse(fog.thunder)
        XCTAssertEqual(fog.precipitation, .none)
        XCTAssertEqual(fog.summary, "Fog")

        let storm = ForecastReader.state(symbol: "heavyrainandthunder", amount: 5, temperature: 18)
        XCTAssertTrue(storm.thunder)
        XCTAssertEqual(storm.precipitation, .rain)
        XCTAssertEqual(storm.summary, "Heavy rain and thunder")

        let snowStorm = ForecastReader.state(symbol: "lightssnowshowersandthunder_night", amount: 0.4, temperature: -3)
        XCTAssertTrue(snowStorm.thunder)
        XCTAssertEqual(snowStorm.precipitation, .snow)

        let plain = ForecastReader.state(symbol: "heavyrain", amount: 6, temperature: 8)
        XCTAssertFalse(plain.thunder || plain.fog)
    }

    func testOpenMeteoThunderstormCodes() {
        XCTAssertEqual(ForecastReader.metSymbol(wmo: 95), "rainandthunder")
        XCTAssertEqual(ForecastReader.metSymbol(wmo: 99), "heavyrainandthunder")
        XCTAssertEqual(ForecastReader.metSymbol(wmo: 45), "fog")
        XCTAssertTrue(ForecastReader.state(symbol: ForecastReader.metSymbol(wmo: 96), amount: 0, temperature: 20).thunder)
    }

    func testPresets() {
        XCTAssertEqual(Set(WeatherPreset.all.map(\.id)).count, WeatherPreset.all.count)
        for preset in WeatherPreset.all {
            XCTAssertTrue(["snow", "rain", "seasons"].contains(preset.weather), preset.id)
            XCTAssertTrue((0.05...SnowPreset.maxIntensity).contains(preset.intensity), preset.id)
            XCTAssertEqual(preset.weather == "seasons", preset.season != nil, preset.id)
            // The scenes are checked when the tests run inside the repository.
            if let scene = preset.scene, FileManager.default.fileExists(atPath: Self.repo + "/Assets/SaverScenes") {
                XCTAssertTrue(FileManager.default.fileExists(atPath: Self.repo + "/Assets/SaverScenes/\(scene).jpg"), scene)
            }
        }
        XCTAssertEqual(WeatherPreset.named("quiet-night")?.title, "Quiet night")
        XCTAssertNil(WeatherPreset.named("hail"))
    }

    func testThunderIsOccasional() {
        var rng = SplitMix64(seed: 7)
        var time = 0.0
        for _ in 0..<100 {
            let next = Thunder.nextStrike(after: time, using: &rng)
            XCTAssertGreaterThanOrEqual(next - time, 14)
            time = next
        }
        XCTAssertEqual(Thunder.flashKeyTimes.count, Thunder.flashOpacity.count)
        // Never a full white-out: a flash, not a strobe.
        XCTAssertLessThanOrEqual(Thunder.flashOpacity.max()!, 0.35)
    }

    func testFogStaysLowAndFaint() {
        for bank in FogBank.banks {
            XCTAssertLessThanOrEqual(bank.height, 0.5)
            XCTAssertLessThanOrEqual(bank.opacity, 0.25)
            XCTAssertGreaterThanOrEqual(bank.period, 60)
        }
    }

    private static let repo = URL(fileURLWithPath: #filePath).deletingLastPathComponent()
        .deletingLastPathComponent().deletingLastPathComponent().path
}
