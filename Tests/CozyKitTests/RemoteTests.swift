import XCTest
@testable import CozyKit

final class RemoteTests: XCTestCase {
    private func parse(_ s: String) -> RemoteCommand? { RemoteCommand.parse(URL(string: s)!) }

    func testLinksParse() {
        XCTAssertEqual(parse("skydrift://snow/on"), .snow(true))
        XCTAssertEqual(parse("skydrift://snow/off"), .snow(false))
        XCTAssertEqual(parse("skydrift://snow"), .snow(nil))
        XCTAssertEqual(parse("SkyDrift://Weather/Rain"), .weather("rain"))
        XCTAssertEqual(parse("skydrift://intensity/blizzard"), .intensity(1.0))
        XCTAssertEqual(parse("skydrift://intensity/0.5"), .intensity(0.5))
        XCTAssertEqual(parse("skydrift://intensity/30"), .intensity(0.3))
        XCTAssertEqual(parse("skydrift://toy/santa"), .toy(.santa))
        XCTAssertEqual(parse("skydrift://dig-out"), .toy(.digout))
        XCTAssertEqual(parse("skydrift://focus/start"), .focus(true))
        XCTAssertEqual(parse("skydrift://open/toys"), .open("toys"))
        XCTAssertEqual(parse("skydrift://"), .open(nil))
        XCTAssertEqual(parse("skydrift://intensity/whiteout"), .intensity(1.5))
        XCTAssertEqual(parse("skydrift://intensity/1.2"), .intensity(1.2))
        XCTAssertEqual(parse("skydrift://intensity/120"), .intensity(1.2))
        XCTAssertEqual(parse("skydrift://preset/quiet-night"), .preset("quiet-night"))
    }

    func testBadLinksAreRefused() {
        XCTAssertNil(parse("https://snow/on"))
        XCTAssertNil(parse("skydrift://snow/maybe"))
        XCTAssertNil(parse("skydrift://weather/hail"))
        XCTAssertNil(parse("skydrift://intensity/lots"))
        XCTAssertNil(parse("skydrift://toy/dragon"))
        XCTAssertNil(parse("skydrift://format-disk"))
        XCTAssertNil(parse("skydrift://preset/hail"))
    }

    func testEveryCommandRoundTrips() {
        var commands: [RemoteCommand] = [.snow(true), .snow(false), .snow(nil), .focus(true), .focus(nil),
                                         .intensity(0.4), .intensity(0.55), .open(nil), .open("scenes")]
        commands += RemoteCommand.weathers.map { .weather($0) }
        commands += RemoteCommand.Toy.allCases.map { .toy($0) }
        commands += WeatherPreset.all.map { .preset($0.id) }
        for command in commands {
            XCTAssertEqual(RemoteCommand.parse(command.url), command, command.url.absoluteString)
        }
    }

    func testHotKeyLetters() {
        XCTAssertEqual(HotKeyLetters.all.count, 36)
        XCTAssertEqual(HotKeyLetters.all.first, "A")
        XCTAssertEqual(HotKeyLetters.all.last, "9")
        XCTAssertEqual(Set(HotKeyLetters.keyCodes.values).count, 36)
    }

    func testChosenKeysWinAndFreeTheirDefaults() {
        let defaults = ["santa": "S", "snow": "X", "fox": "F"]
        // Santa moves to X: the snow shortcut loses X and is off until given another.
        XCTAssertEqual(HotKeyLetters.resolve(defaults: defaults, chosen: ["santa": "X"]),
                       ["santa": "X", "fox": "F"])
        // Turning the fox off.
        XCTAssertEqual(HotKeyLetters.resolve(defaults: defaults, chosen: ["fox": ""]),
                       ["santa": "S", "snow": "X"])
        XCTAssertEqual(HotKeyLetters.resolve(defaults: defaults, chosen: [:]), defaults)
    }
}
