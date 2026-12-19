// Twin of Tests/CozyKitTests/PileTests.swift
using System.Runtime.CompilerServices;

namespace CozyKit.Tests;

public class PileTests
{
    static float sum(IEnumerable<float> values) { float t = 0; foreach (var v in values) t += v; return t; }

    [Fact]
    public void testLayoutsMatchShader()
    {
        XCTAssertEqual(Unsafe.SizeOf<PileVertex>(), 16);
        XCTAssertEqual(Unsafe.SizeOf<PileUniforms>(), 16);
    }

    [Fact]
    public void testAccumulatesUpToCapsAndTapersCorners()
    {
        var pile = new SnowPile(width: 400, maxHeight: 5, cornerRadius: 12, seed: 1);
        XCTAssertEqual(pile.heights.Count, 200);
        for (int n = 0; n < 3000; n++)
            pile.accumulate(dt: 0.1f, rate: 1, visible: [R.halfOpen(0, pile.heights.Count)]);
        foreach (var (h, cap) in pile.heights.Zip(pile.caps))
        {
            XCTAssertLessThanOrEqual(h, cap + 1e-4f);
            XCTAssertLessThanOrEqual(h, 5f);
        }
        XCTAssertGreaterThan(pile.meanHeight, 3f);
        // Ends taper to (almost) nothing over rounded corners.
        XCTAssertLessThan(pile.heights[0], 0.5f);
        XCTAssertLessThan(pile.heights[^1], 0.5f);
        // The top stays irregular.
        var middle = pile.heights.GetRange(20, 160);
        XCTAssertGreaterThan(middle.Max() - middle.Min(), 0.3f);
    }

    [Fact]
    public void testSnowOnlyLandsOnVisibleCells()
    {
        var pile = new SnowPile(width: 200, maxHeight: 5, cornerRadius: 0, seed: 2);
        for (int n = 0; n < 50; n++)
            pile.accumulate(dt: 0.1f, rate: 1, visible: [R.halfOpen(0, 40)]);
        XCTAssertGreaterThan(sum(pile.heights.GetRange(10, 25)), 0f);
        // Slumping may spread a little past the edge of the visible run, but not far.
        XCTAssertEqual(sum(pile.heights.Skip(60)), 0f);
    }

    [Fact]
    public void testGrowthIsGradual()
    {
        var pile = new SnowPile(width: 600, maxHeight: 5, cornerRadius: 12, seed: 3);
        pile.accumulate(dt: 0.1f, rate: 0.27f, visible: [R.halfOpen(0, pile.heights.Count)]);
        XCTAssertLessThan(pile.meanHeight, 0.2f);
        for (int n = 0; n < 40; n++) pile.accumulate(dt: 0.1f, rate: 0.27f, visible: [R.halfOpen(0, pile.heights.Count)]);
        XCTAssertGreaterThan(pile.meanHeight, 0.4f); // visible within a few seconds
    }

    [Fact]
    public void testResizeKeepsTheAnchoredEnd()
    {
        var pile = new SnowPile(width: 100, maxHeight: 5, cornerRadius: 0, seed: 4);
        for (int n = 0; n < 500; n++) pile.accumulate(dt: 0.1f, rate: 1, visible: [R.halfOpen(0, 50)]);
        var before = new List<float>(pile.heights);
        var leading = pile.copy();
        leading.resize(toWidth: 200, anchor: SnowPile.ResizeAnchor.leading);
        XCTAssertEqual(leading.heights.Count, 100);
        XCTAssertEqual(sum(leading.heights.Skip(50)), 0f);
        var trailing = pile.copy();
        trailing.resize(toWidth: 60, anchor: SnowPile.ResizeAnchor.trailing);
        XCTAssertEqual(trailing.heights.Count, 30);
        for (int i = 0; i < 30; i++)
            XCTAssertLessThanOrEqual(trailing.heights[i], before[i + 20] + 1e-4f);
    }

    [Fact]
    public void testOccludersHideCells()
    {
        // Edge from x 0 to 100 at y 500, cells 2 pt wide.
        var front = new Rect(x: 30, y: 300, width: 40, height: 202); // reaches just above the edge
        var below = new Rect(x: 0, y: 100, width: 100, height: 300);  // entirely below the edge
        var above = new Rect(x: 0, y: 520, width: 100, height: 50);   // entirely above the pile band
        var runs = EdgeVisibility.visibleCells(edgeMinX: 0, edgeY: 500, cellCount: 50, cellWidth: 2,
                                               bandHeight: 5, occluders: [front, below, above]);
        XCTAssertEqual(runs, new[] { R.halfOpen(0, 15), R.halfOpen(35, 50) });
        XCTAssertEqual(EdgeVisibility.visibleCells(edgeMinX: 0, edgeY: 500, cellCount: 50, cellWidth: 2,
                                                   bandHeight: 5, occluders: []), new[] { R.halfOpen(0, 50) });
        var covering = new Rect(x: -10, y: 400, width: 200, height: 200);
        XCTAssertEqual(EdgeVisibility.visibleCells(edgeMinX: 0, edgeY: 500, cellCount: 50, cellWidth: 2,
                                                   bandHeight: 5, occluders: [covering]), Array.Empty<HalfOpenRange<int>>());
    }

    [Fact]
    public void testStripGeometry()
    {
        var vertices = new List<PileVertex>();
        List<float> heights = [1, 3, 5, 3];
        var count = PileGeometry.appendStrip(heights: heights, segment: R.halfOpen(1, 3), originX: 10, baselineY: 100,
                                             cellWidth: 2, into: vertices);
        XCTAssertEqual(count, 6); // three boundaries, two vertices each
        XCTAssertEqual(vertices[0], new PileVertex(x: 12, y: 100 - PileGeometry.shadowDepth,
                                                   localY: -PileGeometry.shadowDepth, height: 3));
        XCTAssertEqual(vertices[3].p.w, 4f); // between cells 1 and 2: (3 + 5) / 2
        XCTAssertEqual(vertices[3].p.y, 100 + 4 + PileGeometry.feather);
        XCTAssertEqual(vertices[5].p.x, 16f);
    }

    [Fact]
    public void testMeltingMakesASoftHollow()
    {
        var pile = new SnowPile(width: 200, maxHeight: 80, cornerRadius: 0, seed: 3);
        for (int n = 0; n < 400; n++) pile.accumulate(dt: 0.1f, rate: 2, visible: [R.halfOpen(0, pile.heights.Count)]);
        var before = new List<float>(pile.heights);
        pile.melt(around: 50, radius: 10, amount: 1000);
        XCTAssertEqual(pile.heights[50], 0f);
        XCTAssertEqual(pile.heights[30], before[30]); // outside the radius
        XCTAssertLessThan(pile.heights[45], before[45]);
        XCTAssertGreaterThanOrEqual(pile.heights[58], 0f);
        // Edges are safe.
        pile.melt(around: 0, radius: 5, amount: 1);
        pile.melt(around: pile.heights.Count + 10, radius: 5, amount: 1);
    }
}
