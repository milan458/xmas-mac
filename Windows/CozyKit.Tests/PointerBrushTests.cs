// Twin of Tests/CozyKitTests/PointerBrushTests.swift
namespace CozyKit.Tests;

public class PointerBrushTests
{
    [Fact]
    public void testAMoveAcrossTheBandGivesWhereItCrossed()
    {
        var span = PointerBrush.span(from: new Double2(100, 0), to: new Double2(120, 40), minY: 10, maxY: 20);
        XCTAssertEqual(span?.lowerBound ?? 0, 105, accuracy: 1e-9);
        XCTAssertEqual(span?.upperBound ?? 0, 110, accuracy: 1e-9);
        XCTAssertNil(PointerBrush.span(from: new Double2(100, 30), to: new Double2(300, 50), minY: 10, maxY: 20));
        var along = PointerBrush.span(from: new Double2(300, 15), to: new Double2(100, 15), minY: 10, maxY: 20);
        XCTAssertEqual(along, R.closed(100.0, 300.0));
    }

    [Fact]
    public void testPassingThroughAWindowTopKnocksOffTheSnowUnderThePointer()
    {
        // A window top at y 500 from x 100, 2-point cells; the pointer comes up through it at x 150.
        var cells = PointerBrush.cells(from: new Double2(150, 480), to: new Double2(150, 530), edgeMinX: 100, edgeY: 500,
                                       cellWidth: 2, cellCount: 200, snowHeight: 5, visible: [R.halfOpen(0, 200)]);
        XCTAssertEqual(cells, new[] { R.halfOpen(20, 30) });
        // Only the parts no window in front covers.
        var hidden = PointerBrush.cells(from: new Double2(150, 480), to: new Double2(150, 530), edgeMinX: 100, edgeY: 500,
                                        cellWidth: 2, cellCount: 200, snowHeight: 5, visible: [R.halfOpen(0, 24), R.halfOpen(28, 200)]);
        XCTAssertEqual(hidden, new[] { R.halfOpen(20, 24), R.halfOpen(28, 30) });
        // Moving past well above or below it touches nothing.
        XCTAssertTrue(PointerBrush.cells(from: new Double2(120, 560), to: new Double2(180, 560), edgeMinX: 100, edgeY: 500,
                                         cellWidth: 2, cellCount: 200, snowHeight: 5, visible: [R.halfOpen(0, 200)]).Count == 0);
        XCTAssertTrue(PointerBrush.cells(from: new Double2(120, 480), to: new Double2(180, 470), edgeMinX: 100, edgeY: 500,
                                         cellWidth: 2, cellCount: 200, snowHeight: 5, visible: [R.halfOpen(0, 200)]).Count == 0);
        // Off the end of the edge.
        XCTAssertTrue(PointerBrush.cells(from: new Double2(40, 480), to: new Double2(40, 530), edgeMinX: 100, edgeY: 500,
                                         cellWidth: 2, cellCount: 200, snowHeight: 5, visible: [R.halfOpen(0, 200)]).Count == 0);
    }

    [Fact]
    public void testASweepKicksOnlyWhereThePointerIsInTheDrift()
    {
        var heights = Enumerable.Repeat(30f, 100).ToList();
        for (int i = 60; i < 100; i++) heights[i] = 0;
        var kicked = PointerBrush.kickCells(pointer: new Double2(100, 20), edgeMinX: 0, edgeY: 0, cellWidth: 2,
                                            heights: heights, visible: [R.halfOpen(0, 100)]);
        XCTAssertEqual(kicked, new[] { R.halfOpen(43, 57) });
        XCTAssertTrue(PointerBrush.kickCells(pointer: new Double2(100, 60), edgeMinX: 0, edgeY: 0, cellWidth: 2,
                                             heights: heights, visible: [R.halfOpen(0, 100)]).Count == 0);
        // Where the drift ends, so does the kick.
        XCTAssertEqual(PointerBrush.kickCells(pointer: new Double2(118, 10), edgeMinX: 0, edgeY: 0, cellWidth: 2,
                                              heights: heights, visible: [R.halfOpen(0, 100)]), new[] { R.halfOpen(52, 60) });
    }

    [Fact]
    public void testSkimmingTakesTheTopOfTheDriftAndKeepsTheSnow()
    {
        var pile = new SnowPile(width: 200, maxHeight: 80, cornerRadius: 0, seed: 3);
        for (int n = 0; n < 400; n++) pile.accumulate(dt: 0.1f, rate: 4, visible: [R.halfOpen(0, pile.heights.Count)]);
        var before = new List<float>(pile.heights);
        var clumps = pile.skim(R.halfOpen(40, 52), depth: 5);
        float removed = 0;
        foreach (var (b, a) in before.Zip(pile.heights)) removed += b - a;
        removed *= pile.cellWidth;
        XCTAssertGreaterThan(removed, 0f);
        float volume = 0;
        foreach (var c in clumps) volume += c.volume;
        XCTAssertEqual(volume, removed, accuracy: removed * 0.05f);
        foreach (var clump in clumps) XCTAssert(R.closed(40f, 52f).contains(clump.centre));
        for (int i = 40; i < 52; i++) XCTAssertLessThanOrEqual(before[i] - pile.heights[i], 5 + 0.5f);
    }

    [Fact]
    public void testASnowmanPopsIn()
    {
        XCTAssertEqual(SnowmanAppear.scale(age: 0), 0, accuracy: 1e-6f);
        XCTAssertEqual(SnowmanAppear.scale(age: SnowmanAppear.duration), 1, accuracy: 1e-6f);
        XCTAssertEqual(SnowmanAppear.scale(age: 10), 1, accuracy: 1e-6f);
        XCTAssertGreaterThan(SnowmanAppear.scale(age: SnowmanAppear.duration * 0.7), 1f);
    }
}
