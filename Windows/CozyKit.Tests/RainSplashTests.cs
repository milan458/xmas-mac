// Twin of Tests/CozyKitTests/RainSplashTests.swift
namespace CozyKit.Tests;

public class RainSplashTests
{
    [Fact]
    public void testRainSplashesAlongTheEdgesAndDripsOffTheCorners()
    {
        var splashes = new RainSplashes(seed: 1);
        var edge = new RainSplashes.Edge(minX: 100, maxX: 900, y: 500, dripsLeft: true, dripsRight: true);
        var dripXs = new HashSet<int>();
        for (int n = 0; n < 120; n++)
        {
            splashes.step(dt: 1.0 / 60, edges: [edge], intensity: 1, raining: true, floorY: -20);
            foreach (var drop in splashes.droplets)
            {
                if (drop.isDrip)
                {
                    dripXs.Add(drop.position.x < 500 ? 0 : 1);
                    XCTAssertLessThanOrEqual(drop.position.y, 500.0);
                }
                else
                {
                    // Thrown up from the edge, never below it.
                    XCTAssertGreaterThanOrEqual(drop.position.y, 499.0);
                    XCTAssertTrue(R.closed(60.0, 940.0).contains(drop.position.x));
                }
            }
            XCTAssertTrue(splashes.rings.All(r => r.position.y == 500 && R.closed(100.0, 900.0).contains(r.position.x)));
        }
        XCTAssertFalse(splashes.rings.Count == 0);
        XCTAssertFalse(splashes.droplets.Count == 0);
        XCTAssertEqual(dripXs, new[] { 0, 1 }, "water runs off both ends");
    }

    [Fact]
    public void testSplashesStopAndClearWhenTheRainStops()
    {
        var splashes = new RainSplashes(seed: 2);
        var edge = new RainSplashes.Edge(minX: 0, maxX: 1000, y: 0);
        for (int n = 0; n < 30; n++) splashes.step(dt: 1.0 / 60, edges: [edge], intensity: 1, raining: true, floorY: -20);
        XCTAssertFalse(splashes.isEmpty);
        for (int n = 0; n < 240; n++) splashes.step(dt: 1.0 / 60, edges: [edge], intensity: 1, raining: false, floorY: -20);
        XCTAssertTrue(splashes.isEmpty);
    }

    [Fact]
    public void testHeavierRainSplashesMore()
    {
        int rings(double intensity)
        {
            var splashes = new RainSplashes(seed: 3);
            var total = 0;
            var edge = new RainSplashes.Edge(minX: 0, maxX: 2000, y: 0);
            // Rings last about the same time whatever the rain, so the number showing tracks the rate.
            for (int n = 0; n < 600; n++)
            {
                splashes.step(dt: 1.0 / 60, edges: [edge], intensity: intensity, raining: true, floorY: -20);
                total += splashes.rings.Count;
            }
            return total;
        }
        XCTAssertGreaterThan(rings(1), rings(0.3) * 2);
    }

    [Fact]
    public void testEdgesFollowTheVisibleRunsAndOnlyWindowCornersDrip()
    {
        var window = new LandingSurface(id: 12, minX: 100, y: 400, cellWidth: 2, cellCount: 100, visible: [R.halfOpen(0, 30), R.halfOpen(60, 100)]);
        var ground = new LandingSurface(id: -1, minX: 0, y: 0, cellWidth: 2, cellCount: 500, visible: [R.halfOpen(0, 500)]);
        var edges = RainSplashes.edges(from: [window, ground], isWindow: id => id >= 0);
        XCTAssertEqual(edges, new[] {
            new RainSplashes.Edge(minX: 100, maxX: 160, y: 400, dripsLeft: true, dripsRight: false),
            new RainSplashes.Edge(minX: 220, maxX: 300, y: 400, dripsLeft: false, dripsRight: true),
            new RainSplashes.Edge(minX: 0, maxX: 1000, y: 0),
        });
    }
}
