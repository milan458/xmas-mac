// Twin of Tests/CozyKitTests/RemoteTests.swift
namespace CozyKit.Tests;

public class RemoteTests
{
    private RemoteCommand? parse(string s) => RemoteCommand.parse(new Uri(s));

    [Fact]
    public void testLinksParse()
    {
        XCTAssertEqual(parse("skydrift://snow/on"), RemoteCommand.snow(true));
        XCTAssertEqual(parse("skydrift://snow/off"), RemoteCommand.snow(false));
        XCTAssertEqual(parse("skydrift://snow"), RemoteCommand.snow(null));
        XCTAssertEqual(parse("SkyDrift://Weather/Rain"), RemoteCommand.weather("rain"));
        XCTAssertEqual(parse("skydrift://intensity/blizzard"), RemoteCommand.intensity(1.0));
        XCTAssertEqual(parse("skydrift://intensity/0.5"), RemoteCommand.intensity(0.5));
        XCTAssertEqual(parse("skydrift://intensity/30"), RemoteCommand.intensity(0.3));
        XCTAssertEqual(parse("skydrift://toy/santa"), RemoteCommand.toy(RemoteCommand.Toy.santa));
        XCTAssertEqual(parse("skydrift://dig-out"), RemoteCommand.toy(RemoteCommand.Toy.digout));
        XCTAssertEqual(parse("skydrift://focus/start"), RemoteCommand.focus(true));
        XCTAssertEqual(parse("skydrift://open/toys"), RemoteCommand.open("toys"));
        XCTAssertEqual(parse("skydrift://"), RemoteCommand.open(null));
        XCTAssertEqual(parse("skydrift://intensity/whiteout"), RemoteCommand.intensity(1.5));
        XCTAssertEqual(parse("skydrift://intensity/1.2"), RemoteCommand.intensity(1.2));
        XCTAssertEqual(parse("skydrift://intensity/120"), RemoteCommand.intensity(1.2));
        XCTAssertEqual(parse("skydrift://preset/quiet-night"), RemoteCommand.preset("quiet-night"));
    }

    [Fact]
    public void testBadLinksAreRefused()
    {
        XCTAssertNil(parse("https://snow/on"));
        XCTAssertNil(parse("skydrift://snow/maybe"));
        XCTAssertNil(parse("skydrift://weather/hail"));
        XCTAssertNil(parse("skydrift://intensity/lots"));
        XCTAssertNil(parse("skydrift://toy/dragon"));
        XCTAssertNil(parse("skydrift://format-disk"));
        XCTAssertNil(parse("skydrift://preset/hail"));
    }

    [Fact]
    public void testEveryCommandRoundTrips()
    {
        var commands = new List<RemoteCommand> { RemoteCommand.snow(true), RemoteCommand.snow(false), RemoteCommand.snow(null),
                                                 RemoteCommand.focus(true), RemoteCommand.focus(null),
                                                 RemoteCommand.intensity(0.4), RemoteCommand.intensity(0.55),
                                                 RemoteCommand.open(null), RemoteCommand.open("scenes") };
        commands.AddRange(RemoteCommand.weathers.Select(RemoteCommand.weather));
        commands.AddRange(RemoteCommand.allToys.Select(RemoteCommand.toy));
        commands.AddRange(WeatherPreset.all.Select(p => RemoteCommand.preset(p.id)));
        foreach (var command in commands)
        {
            XCTAssertEqual(RemoteCommand.parse(command.url), command, command.url.AbsoluteUri);
        }
    }

    [Fact]
    public void testHotKeyLetters()
    {
        XCTAssertEqual(HotKeyLetters.all.Count, 36);
        XCTAssertEqual(HotKeyLetters.all.First(), "A");
        XCTAssertEqual(HotKeyLetters.all.Last(), "9");
        XCTAssertEqual(HotKeyLetters.keyCodes.Values.ToHashSet().Count, 36);
    }

    [Fact]
    public void testChosenKeysWinAndFreeTheirDefaults()
    {
        var defaults = new Dictionary<string, string> { ["santa"] = "S", ["snow"] = "X", ["fox"] = "F" };
        // Santa moves to X: the snow shortcut loses X and is off until given another.
        XCTAssertEqual(HotKeyLetters.resolve(defaults, new Dictionary<string, string> { ["santa"] = "X" }),
                       new Dictionary<string, string> { ["santa"] = "X", ["fox"] = "F" });
        // Turning the fox off.
        XCTAssertEqual(HotKeyLetters.resolve(defaults, new Dictionary<string, string> { ["fox"] = "" }),
                       new Dictionary<string, string> { ["santa"] = "S", ["snow"] = "X" });
        XCTAssertEqual(HotKeyLetters.resolve(defaults, new Dictionary<string, string>()), defaults);
    }
}
