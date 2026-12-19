// Twin of Tests/CozyKitTests/ChunkTests.swift
namespace CozyKit.Tests;

public class ChunkTests
{
    static float sum(IEnumerable<float> values) { float t = 0; foreach (var v in values) t += v; return t; }

    private SnowPile fullPile(double width = 200)
    {
        var pile = new SnowPile(width: width, maxHeight: 5, cornerRadius: 0, seed: 9);
        for (int n = 0; n < 600; n++) pile.accumulate(dt: 0.1f, rate: 1, visible: [R.halfOpen(0, pile.heights.Count)]);
        return pile;
    }

    [Fact]
    public void testTakingEverythingEmptiesThePileAndKeepsTheSnow()
    {
        var pile = fullPile();
        var before = sum(pile.heights) * pile.cellWidth;
        var clumps = pile.takeClumps(from: [R.halfOpen(0, pile.heights.Count)], fraction: 1);
        XCTAssertEqual(sum(pile.heights), 0f);
        XCTAssertFalse(clumps.Count == 0);
        XCTAssertEqual(sum(clumps.Select(c => c.volume)), before, accuracy: before * 0.02);
        foreach (var clump in clumps) XCTAssert(R.closed(0f, (float)pile.heights.Count).contains(clump.centre));
    }

    [Fact]
    public void testTakingAFractionLeavesMostOfIt()
    {
        var pile = fullPile();
        var before = pile.meanHeight;
        _ = pile.takeClumps(from: [R.halfOpen(0, pile.heights.Count)], fraction: 0.05f);
        XCTAssertGreaterThan(pile.meanHeight, before * 0.8f);
    }

    [Fact]
    public void testDepositAddsSnowUpToTheCeiling()
    {
        var pile = new SnowPile(width: 100, maxHeight: 80, cornerRadius: 0, seed: 1);
        pile.deposit(at: 25, volume: 20);
        XCTAssertGreaterThan(pile.heights[25], 0f);
        XCTAssertTrue(pile.hasRoom(at: 25));
        for (int n = 0; n < 2000; n++) pile.deposit(at: 25, volume: 50);
        foreach (var (h, cap) in pile.heights.Zip(pile.caps)) XCTAssertLessThanOrEqual(h, cap + 1e-3f);
        XCTAssertFalse(pile.hasRoom(at: 25));
    }

    [Fact]
    public void testClumpFallsAndLandsOnTheHighestSurfaceBelow()
    {
        var lower = new LandingSurface(id: 1, minX: 0, y: 0, cellWidth: 2, cellCount: 500, visible: [R.halfOpen(0, 500)]);
        var upper = new LandingSurface(id: 2, minX: 100, y: 300, cellWidth: 2, cellCount: 100, visible: [R.halfOpen(0, 100)]);
        var system = new ChunkSystem();
        system.add(new SnowChunk(position: new Double2(150, 600), velocity: Double2.zero, radius: 3, seed: 0.5f, volume: 12, source: null));
        var landings = new List<Landing>();
        for (int n = 0; n < 240; n++)
        {
            if (landings.Count > 0) continue;
            landings = system.step(dt: 1.0 / 60, surfaces: [lower, upper], surfaceTop: (_, _) => 0f, floorY: -100);
        }
        XCTAssertEqual(landings, new[] { new Landing(surface: 2, cell: 25, volume: 12) });
        XCTAssertTrue(system.isEmpty);
    }

    [Fact]
    public void testClumpSkipsItsSourceAndFullSurfaces()
    {
        var ground = new LandingSurface(id: 1, minX: 0, y: 0, cellWidth: 2, cellCount: 500, visible: [R.halfOpen(0, 500)]);
        var source = new LandingSurface(id: 2, minX: 0, y: 400, cellWidth: 2, cellCount: 500, visible: [R.halfOpen(0, 500)]);
        var full = new LandingSurface(id: 3, minX: 0, y: 200, cellWidth: 2, cellCount: 500, visible: [R.halfOpen(0, 500)]);
        var system = new ChunkSystem();
        system.add(new SnowChunk(position: new Double2(100, 404), velocity: new Double2(0, 50), radius: 3, seed: 0, volume: 5, source: 2));
        var landings = new List<Landing>();
        for (int n = 0; n < 240; n++)
        {
            if (landings.Count > 0) continue;
            landings = system.step(dt: 1.0 / 60, surfaces: [ground, source, full],
                                   surfaceTop: (id, _) => id == 3 ? null : 0f, floorY: -100);
        }
        XCTAssertEqual(landings.Select(l => l.surface), new[] { 1 });
    }

    [Fact]
    public void testClumpsOffEverySurfaceAreRemoved()
    {
        var system = new ChunkSystem();
        system.add(new SnowChunk(position: new Double2(0, 100), velocity: Double2.zero, radius: 2, seed: 0, volume: 1, source: null));
        for (int n = 0; n < 120; n++) _ = system.step(dt: 1.0 / 60, surfaces: [], surfaceTop: (_, _) => 0f, floorY: -50);
        XCTAssertTrue(system.isEmpty);
    }

    [Fact]
    public void testOccludedCellsDoNotCatch()
    {
        var surface = new LandingSurface(id: 1, minX: 0, y: 0, cellWidth: 2, cellCount: 100, visible: [R.halfOpen(0, 10), R.halfOpen(50, 100)]);
        XCTAssertEqual(surface.cell(at: 5), 2);
        XCTAssertNil(surface.cell(at: 50));
        XCTAssertEqual(surface.cell(at: 101), 50);
        XCTAssertNil(surface.cell(at: -1));
        XCTAssertNil(surface.cell(at: 250));
    }
}
