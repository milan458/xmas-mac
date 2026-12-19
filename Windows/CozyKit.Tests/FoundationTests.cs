using System.Globalization;

namespace CozyKit.Tests;

/// The C# stand-ins for Swift's standard library must behave like it, so seeded behaviour matches the Mac.
public class FoundationTests
{
    [Fact]
    public void testSeededRandomMatchesSwift()
    {
        // Printed by real Swift 6 with the same SplitMix64, seed 42 (see Windows/README.md).
        var g = new SplitMix64(42);
        var d = (string s) => double.Parse(s, CultureInfo.InvariantCulture);
        var f = (string s) => float.Parse(s, CultureInfo.InvariantCulture);
        XCTAssertEqual(SwiftRandom.random(R.closed(60.0, 180.0), ref g), d("148.98778545261882"));
        XCTAssertEqual(SwiftRandom.random(R.closed(60.0, 180.0), ref g), d("79.18924714523041"));
        XCTAssertEqual(SwiftRandom.random(R.closed(60.0, 180.0), ref g), d("93.43213563061666"));
        XCTAssertEqual(SwiftRandom.random(R.halfOpen(0.0, 1.0), ref g), d("0.9025874404097629"));
        XCTAssertEqual(SwiftRandom.random(R.halfOpen(0.0, 1.0), ref g), d("0.8857851704243542"));
        XCTAssertEqual(SwiftRandom.random(R.halfOpen(0.0, 1.0), ref g), d("0.13110076729830733"));
        XCTAssertEqual(SwiftRandom.random(R.closed(1.2f, 2.2f), ref g), f("1.470377"));
        XCTAssertEqual(SwiftRandom.random(R.closed(1.2f, 2.2f), ref g), f("1.8196013"));
        XCTAssertEqual(SwiftRandom.random(R.closed(1.2f, 2.2f), ref g), f("1.243907"));
        XCTAssertEqual(SwiftRandom.random(R.halfOpen(0f, 1f), ref g), f("0.49791992"));
        XCTAssertEqual(SwiftRandom.random(R.halfOpen(0f, 1f), ref g), f("0.3558616"));
        XCTAssertEqual(SwiftRandom.random(R.halfOpen(0f, 1f), ref g), f("0.08716953"));
        XCTAssertEqual(new[] { SwiftRandom.random(R.closed(3, 9), ref g), SwiftRandom.random(R.closed(3, 9), ref g), SwiftRandom.random(R.closed(3, 9), ref g) }, new[] { 6, 6, 7 });
        XCTAssertEqual(new[] { SwiftRandom.random(R.halfOpen(0, 7), ref g), SwiftRandom.random(R.halfOpen(0, 7), ref g), SwiftRandom.random(R.halfOpen(0, 7), ref g) }, new[] { 1, 0, 3 });
        XCTAssertEqual(new[] { SwiftRandom.randomBool(ref g), SwiftRandom.randomBool(ref g), SwiftRandom.randomBool(ref g) }, new[] { true, false, true });
        XCTAssertEqual(SwiftRandom.shuffled(Enumerable.Range(0, 10), ref g), new[] { 0, 6, 1, 3, 5, 8, 9, 2, 7, 4 });
        XCTAssertEqual(SwiftRandom.randomElement(new[] { 1, 2, 3, 4 }, ref g), 4);
        XCTAssertEqual(SwiftRandom.random(R.closed(0UL, ulong.MaxValue), ref g), 15504792434803289182UL);
        XCTAssertEqual(SwiftRandom.random(R.closed(5UL, 1000UL), ref g), 649UL);
    }

    [Fact]
    public void testRoundedMatchesSwift()
    {
        XCTAssertEqual(2.5.rounded(), 3.0);
        XCTAssertEqual((-2.5).rounded(), -3.0);
        XCTAssertEqual((-7.5).truncatingRemainder(2), -1.5);
    }

    [Fact]
    public void testRectMatchesCGRect()
    {
        var r = new Rect(0, 0, 10, 10);
        XCTAssertTrue(r.contains(new Double2(0, 0)));
        XCTAssertFalse(r.contains(new Double2(10, 5)));
        XCTAssertTrue(r.intersects(new Rect(5, 5, 10, 10)));
        XCTAssertEqual(r.union(new Rect(20, 20, 5, 5)), new Rect(0, 0, 25, 25));
        XCTAssertTrue(Rect.@null.isEmpty);
    }
}
