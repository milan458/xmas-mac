// Twin of Tests/CozyKitTests/PlayTests.swift

namespace CozyKit.Tests;

public class PlayTests
{
    [Fact]
    public void testSlowMovesAreNotFlicks()
    {
        XCTAssertNil(Throwing.launch(new Double2(200, 100)));
        var v = Throwing.launch(new Double2(3000, 0));
        XCTAssertNotNil(v);
        XCTAssertEqual(v!.Value.x, Throwing.maxSpeed, accuracy: 0.001);
    }

    [Fact]
    public void testAimedBallArrives()
    {
        Double2 a = new(100, 50), b = new(700, 80);
        var p = new Projectile(a, Throwing.aim(a, b, 1.2), 6, Projectile.Owner.pointer);
        // No drag in the aim, so allow a little shortfall from the slight air drag.
        for (int i = 0; i < 1200; i++) Throwing.step(ref p, 0.001);
        XCTAssertEqual(p.position.y, b.y, accuracy: 4);
        XCTAssertEqual(p.position.x, b.x, accuracy: 70);
    }

    [Fact]
    public void testHitTest()
    {
        var p = new Projectile(new Double2(105, 50), Double2.zero, 6, Projectile.Owner.pointer);
        XCTAssertTrue(Throwing.hits(p, minX: 110, minY: 0, width: 50, height: 100));
        XCTAssertFalse(Throwing.hits(p, minX: 120, minY: 0, width: 50, height: 100));
    }

    [Fact]
    public void testFoxStealsTheScarfAndLeaves()
    {
        var fox = new FoxRun(targetX: 300, screenMinX: 0, screenMaxX: 1000);
        // The snowman is on the left, so the fox comes from the right.
        XCTAssertGreaterThan(fox.x, 1000);
        var events = new List<FoxRun.Event>();
        for (int i = 0; i < 4000; i++)
        {
            if (fox.step(1.0 / 60, 300) is { } e)
            {
                events.Add(e);
                if (e is FoxRun.Event.Escaped) break;
            }
        }
        XCTAssertEqual(events, new[] { FoxRun.Event.grabbedScarf, FoxRun.Event.escaped(true) });
    }

    [Fact]
    public void testFoxReachesTheSnowmanQuickly()
    {
        // A wide screen: the snowman far from where the fox comes in.
        var fox = new FoxRun(targetX: 200, screenMinX: 0, screenMaxX: 3000);
        var time = 0.0;
        while (fox.phase == FoxRun.Phase.sneaking && time < 30)
        {
            _ = fox.step(1.0 / 60, 200);
            time += 1.0 / 60;
        }
        XCTAssertLessThanOrEqual(time, FoxRun.maxSneakTime + 0.1);
        XCTAssertGreaterThanOrEqual(fox.sneakPace, FoxRun.sneakSpeed);
    }

    [Fact]
    public void testHitFoxDropsTheScarf()
    {
        var fox = new FoxRun(targetX: 300, screenMinX: 0, screenMaxX: 1000);
        while (fox.step(1.0 / 60, 300) != FoxRun.Event.grabbedScarf) { }
        XCTAssertTrue(fox.carryingScarf);
        XCTAssertEqual(fox.hit(), FoxRun.Event.droppedScarf);
        XCTAssertNil(fox.hit());
        FoxRun.Event? last = null;
        for (int i = 0; i < 2000; i++)
        {
            if (fox.step(1.0 / 60, 300) is { } e) { last = e; break; }
        }
        XCTAssertEqual(last, FoxRun.Event.escaped(false));
    }

    [Fact]
    public void testGingerbreadManIsCaughtAfterThreeTouches()
    {
        var man = new GingerbreadRun(minX: 0, maxX: 1200);
        var size = new Double2(50, 64);
        var caught = false;
        for (int i = 0; i < 6000; i++)
        {
            // Chase him: keep the pointer on him.
            var pointer = new Double2(man.x, 20 + man.lift + 30);
            if (man.step(1.0 / 60, pointer, baseY: 20, size: size) == GingerbreadRun.Event.caught) { caught = true; break; }
        }
        XCTAssertTrue(caught);
    }

    [Fact]
    public void testGingerbreadManStaysOnScreenThenLeaves()
    {
        var man = new GingerbreadRun(minX: 0, maxX: 800);
        var left = false;
        for (int i = 0; i < (int)(GingerbreadRun.life * 60 + 60 * 20); i++)
        {
            if (man.step(1.0 / 60, null, baseY: 0, size: new Double2(50, 64)) == GingerbreadRun.Event.left) { left = true; break; }
            if ((double)i / 60 > 3 && !man.leaving) XCTAssert(R.closed(0.0, 800.0).contains(man.x));
        }
        XCTAssertTrue(left);
    }

    [Fact]
    public void testIciclesGrowWhileAwayAndMelt()
    {
        var g = 0.0;
        for (int i = 0; i < 100; i++) g = Icicles.step(growth: g, idleSeconds: 10, dt: 1);
        XCTAssertEqual(g, 0.0);
        for (int i = 0; i < (int)Icicles.growTime; i++) g = Icicles.step(growth: g, idleSeconds: 200, dt: 1);
        XCTAssertEqual(g, 1, accuracy: 0.01);
        for (int i = 0; i < (int)Icicles.meltTime + 1; i++) g = Icicles.step(growth: g, idleSeconds: 0, dt: 1);
        XCTAssertEqual(g, 0.0);
    }

    [Fact]
    public void testIcicleLayoutIsStableAndInside()
    {
        var a = Icicles.layout(width: 900, maxHeight: 60, seed: 4);
        XCTAssertEqual(a, Icicles.layout(width: 900, maxHeight: 60, seed: 4));
        XCTAssertGreaterThan(a.Count, 6);
        foreach (var spot in a)
        {
            XCTAssert(R.closed(0.0, 900.0).contains(spot.x));
            XCTAssertEqual(Icicles.size(spot, growth: 1), 1, accuracy: 1e-9);
            XCTAssertEqual(Icicles.size(spot, growth: 0), 0.0);
        }
    }

    [Fact]
    public void testSkatersStayOnTheRinkAndArePushed()
    {
        var rink = new Rink(width: 600, kinds: 4, seed: 7);
        for (int i = 0; i < 3000; i++)
        {
            rink.step(1.0 / 60, width: 600, pointerX: null, pointerVelocityX: 0, skaterWidth: 40);
            foreach (var s in rink.skaters) XCTAssert(R.closed(0.0, 600.0).contains(s.x));
        }
        var first = rink.skaters[0];
        rink.step(1.0 / 60, width: 600, pointerX: first.x, pointerVelocityX: first.velocity > 0 ? -500 : 500, skaterWidth: 40);
        XCTAssertGreaterThan(Math.Abs(rink.skaters[0].velocity), 300);
    }

    [Fact]
    public void testLightShowLevelsAreInRangeAndChange()
    {
        var seen = new HashSet<int>();
        // Swift's stride(from: 0.0, to: 120, by: 0.37): each value is start + i * step.
        for (int k = 0; ; k++)
        {
            var t = 0.0 + k * 0.37;
            if (!(t < 120)) break;
            seen.Add(LightShow.pattern(t));
            for (int i = 0; i < 20; i++)
            {
                var v = LightShow.level(index: i, count: 20, time: t);
                XCTAssert(R.closed(0f, 1f).contains(v));
            }
        }
        XCTAssertEqual(seen.Count, LightShow.patternCount);
    }

    [Fact]
    public void testDressUpFiles()
    {
        XCTAssertEqual(SnowmanScarf.red.file, "scarf");
        XCTAssertEqual(SnowmanScarf.blue.file, "scarf_blue");
        XCTAssertNil(SnowmanScarf.none.file);
        XCTAssertNil(SnowmanHolding.nothing.file);
    }

    [Fact]
    public void testNewSnowmenSpreadOut()
    {
        var rng = new SplitMix64(3);
        XCTAssertEqual(SnowmanSpot.fraction(new List<double>(), ref rng), SnowmanSpot.preferred);
        var taken = new List<double>();
        for (int n = 0; n < 4; n++)
        {
            var spot = SnowmanSpot.fraction(taken, ref rng);
            XCTAssertGreaterThanOrEqual(spot, SnowmanSpot.edge);
            XCTAssertLessThanOrEqual(spot, 1 - SnowmanSpot.edge);
            foreach (var other in taken) XCTAssertGreaterThan(Math.Abs(spot - other), 0.15);
            taken.Add(spot);
        }
        // The second goes well away from the first, not next to it.
        XCTAssertGreaterThan(Math.Abs(taken[1] - taken[0]), 0.4);
    }
}

public class RopeVisitTests
{
    [Fact]
    public void testSantaComesDownGivesAPresentAndLeaves()
    {
        var visit = new RopeVisit(x: 500, top: 1000, stop: 600);
        var released = 0;
        var lowest = double.PositiveInfinity;
        for (int i = 0; i < 60 * 60; i++)
        {
            if (visit.step(1.0 / 60) == RopeVisit.Event.releasePresent) released += 1;
            if (visit.santaTop is double h) lowest = Math.Min(lowest, h);
            XCTAssertLessThanOrEqual(visit.ropeEnd, 1000);
            if (visit.phase == RopeVisit.Phase.done) break;
        }
        XCTAssertEqual(visit.phase, RopeVisit.Phase.done);
        XCTAssertEqual(released, 1);
        XCTAssertEqual(lowest, 600, accuracy: 0.001);
        XCTAssertNil(visit.santaTop);
    }
}
