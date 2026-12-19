// Twin of Tests/CozyKitTests/EffectTests.swift
using System.Runtime.CompilerServices;

namespace CozyKit.Tests;

public class EffectTests
{
    [Fact]
    public void testSpriteLayouts()
    {
        XCTAssertEqual(Unsafe.SizeOf<SpriteInstance>(), 64);
        XCTAssertEqual(Unsafe.SizeOf<SpriteUniforms>(), 16);
        var s = new SpriteInstance(center: new Float2(10, 20), size: new Float2(30, 40), mode: SpriteInstance.Mode.glow);
        XCTAssertEqual(s.rect, new Float4(10, 20, 15, 20));
        s.flipX();
        XCTAssertEqual(s.uv, new Float4(1, 0, 0, 1));
    }

    [Fact]
    public void testBuryTimelineRunsInOrder()
    {
        var timeline = new BuryTimeline();
        XCTAssertEqual(timeline.phase(at: 0), new BuryTimeline.Phase.Rising(progress: 0));
        XCTAssertEqual(timeline.phase(at: BuryTimeline.riseDuration + 0.1), BuryTimeline.Phase.whiteout);
        var clearingStart = BuryTimeline.riseDuration + BuryTimeline.whiteoutDuration;
        XCTAssertEqual(timeline.phase(at: clearingStart + 0.1), BuryTimeline.Phase.clearing);
        XCTAssertEqual(timeline.phase(at: BuryTimeline.duration + 1), BuryTimeline.Phase.done);
        XCTAssertLessThan(BuryTimeline.duration, 14.0);
        // Middle band clears first, right to left; the top band has not started yet.
        var middle = timeline.bandProgress(1, at: clearingStart + BuryTimeline.bandDuration / 2);
        XCTAssertTrue(middle.rightToLeft);
        XCTAssertEqual(middle.progress, 0.5, accuracy: 0.01);
        XCTAssertEqual(timeline.bandProgress(0, at: clearingStart + 1).progress, 0.0);
        XCTAssertEqual(BuryTimeline.coveredRange(width: 100, progress: 0.25, rightToLeft: true), R.closed(0.0, 75.0));
        XCTAssertEqual(BuryTimeline.coveredRange(width: 100, progress: 0.25, rightToLeft: false), R.closed(25.0, 100.0));
        XCTAssertNil(BuryTimeline.coveredRange(width: 100, progress: 1, rightToLeft: false));
    }

    [Fact]
    public void testFrostScrapesSoftly()
    {
        var mask = new FrostMask(screenSize: new Double2(400, 300));
        XCTAssertEqual(mask.coverage, 1, accuracy: 1e-9);
        mask.scrape(from: new Double2(50, 150), to: new Double2(350, 150), radius: 20);
        XCTAssertLessThan(mask.coverage, 0.95);
        XCTAssertGreaterThan(mask.coverage, 0.7);
        // Centre of the stroke is clear; well away from it is untouched.
        var row = mask.height - (int)(150 / mask.cellSize) - 1;
        XCTAssertEqual(mask.values[row * mask.width + (int)(200 / mask.cellSize)], 0);
        XCTAssertEqual(mask.values[0], 255);
    }

    [Fact]
    public void testTwinkleStaysInRangeAndVaries()
    {
        var levels = new List<float>();
        for (int i = 0; i < 600; i++) levels.Add(Twinkle.level(time: (double)i * 0.05, seed: 0.37f));
        XCTAssertGreaterThanOrEqual(levels.Min(), 0.08f);
        XCTAssertLessThanOrEqual(levels.Max(), 1f);
        XCTAssertGreaterThan(levels.Max() - levels.Min(), 0.4f);
        XCTAssertNotEqual(Twinkle.level(time: 3, seed: 0.1f), Twinkle.level(time: 3, seed: 0.9f));
    }

    [Fact]
    public void testWireSags()
    {
        var points = Catenary.points(from: new Float2(0, 100), to: new Float2(40, 100), sag: 6, count: 5);
        XCTAssertEqual(points.Count, 5);
        XCTAssertEqual(points[2].y, 94, accuracy: 1e-4f);
        XCTAssertEqual(points[0], new Float2(0, 100));
        XCTAssertEqual(points[^1], new Float2(40, 100));
    }

    [Fact(Skip = "Metal: see step 2")]
    public void testSpriteShaderCompiles() { }
}

public class LightStringTests
{
    [Fact]
    public void testLightsHangAlongTheTopEdge()
    {
        var lights = LightString.make(width: 800, seed: 7);
        XCTAssertEqual(lights.wire.Count > 0 ? lights.wire[0].x : 0, LightString.hookInset, accuracy: 1e-3f);
        XCTAssertEqual(lights.wire.Count > 0 ? lights.wire[^1].x : 0, 800 - LightString.hookInset, accuracy: 1e-3f);
        XCTAssertTrue(lights.wire.All(w => w.y <= -LightString.wireDrop + 1e-4f && w.y >= -LightString.wireDrop - LightString.sag - 1e-4f));
        // About one bulb per spacing of wire, never two the same colour in a row.
        XCTAssertGreaterThan(lights.bulbs.Count, 28);
        XCTAssertLessThan(lights.bulbs.Count, 36);
        for (int i = 1; i < lights.bulbs.Count; i++) XCTAssertNotEqual(lights.bulbs[i].colour, lights.bulbs[i - 1].colour);
        XCTAssertEqual(lights, LightString.make(width: 800, seed: 7));
        XCTAssertTrue(LightString.make(width: 30, seed: 1).bulbs.Count == 0);
    }

    [Fact]
    public void testLineSprite()
    {
        var line = SpriteInstance.line(from: new Float2(0, 0), to: new Float2(10, 0), width: 2, color: new Float4(1, 1, 1, 1));
        XCTAssertEqual(line.center, new Float2(5, 0));
        XCTAssertEqual(line.rect.z, 5.5f, accuracy: 1e-5f);
        XCTAssertEqual(line.@params.x, SpriteInstance.Mode.line.rawValue);
    }
}
