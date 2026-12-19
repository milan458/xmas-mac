// Twin of the CompanionTests class in Tests/CozyKitTests/CompanionTests.swift
using Activity = CozyKit.Companion.Activity;
using Event = CozyKit.Companion.Event;
using Gesture = CozyKit.Companion.Gesture;
using Heist = CozyKit.Companion.Heist;
using PlayMode = CozyKit.Companion.PlayMode;

namespace CozyKit.Tests;

public class CompanionTests
{
    readonly CompanionSurface floor = new(id: -1, y: 0, spans: [R.closed(0.0, 1440.0)], minX: 0, isWindow: false);

    CompanionSurface window(int id, double minX, double y, double width = 700, Double2 velocity = default)
        => new(id: id, y: y, spans: [R.closed(minX, minX + width)], minX: minX, isWindow: true, velocity: velocity);

    [Fact]
    public void testArrivesSittingOnTheFloor()
    {
        var fox = new Companion(size: 90, seed: 1);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor]));
        XCTAssertTrue(fox.placed);
        XCTAssertEqual(fox.surfaceID, -1);
        XCTAssertEqual(fox.position.y, 0.0);
        XCTAssertEqual(fox.wantsWhole, FoxWholePose.sit);
    }

    [Fact]
    public void testRidesAWindowThatMoves()
    {
        var fox = new Companion(size: 90, seed: 2);
        var w = window(5, minX: 200, y: 500, velocity: new Double2(100, 0));
        fox.put(w, x: 500);
        for (var i = 0; i < 120; i++)
        {
            w.minX += 100.0 / 60;
            w.spans = [R.closed(w.minX, w.minX + 700)];
            fox.step(dt: 1.0 / 60, input: new(surfaces: [floor, w]));
        }
        XCTAssertEqual(fox.surfaceID, 5);
        XCTAssertEqual(fox.position.x, 700, accuracy: 0.5);
        XCTAssertEqual(fox.position.y, 500.0);
    }

    [Fact]
    public void testFallsToTheFloorWhenHisWindowCloses()
    {
        var fox = new Companion(size: 90, seed: 3);
        var w = window(5, minX: 200, y: 500);
        fox.put(w, x: 500);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor, w]));
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor]));
        XCTAssertTrue(fox.isAirborne);
        var t = 0.0;
        while (fox.isAirborne && t < 3) { fox.step(dt: 1.0 / 60, input: new(surfaces: [floor])); t += 1.0 / 60; }
        XCTAssertFalse(fox.isAirborne);
        XCTAssertEqual(fox.surfaceID, -1);
        XCTAssertEqual(fox.position.y, 0.0);
        XCTAssertLessThan(t, 1);
    }

    [Fact]
    public void testLandsOnAWindowBelowOnTheWayDown()
    {
        var fox = new Companion(size: 90, seed: 4);
        var top = window(5, minX: 200, y: 700);
        var below = window(6, minX: 100, y: 300, width: 900);
        fox.put(top, x: 500);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor, top, below]));
        for (var i = 0; i < 120; i++) fox.step(dt: 1.0 / 60, input: new(surfaces: [floor, below]));
        XCTAssertEqual(fox.surfaceID, 6);
        XCTAssertEqual(fox.position.y, 300.0);
    }

    [Fact]
    public void testIsThrownOffAWindowFlungFast()
    {
        var fox = new Companion(size: 90, seed: 5);
        var w = window(5, minX: 200, y: 500);
        fox.put(w, x: 500);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor, w]));
        w.velocity = new Double2(2000, 0);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor, w]));
        XCTAssertTrue(fox.isAirborne);
        XCTAssertNil(fox.surfaceID);
    }

    [Fact]
    public void testFallsWhenHisSpotIsCovered()
    {
        var fox = new Companion(size: 90, seed: 6);
        var w = window(5, minX: 200, y: 500);
        fox.put(w, x: 500);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor, w]));
        w.spans = [R.closed(200.0, 300.0), R.closed(800.0, 900.0)];
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor, w]));
        XCTAssertTrue(fox.isAirborne);
    }

    [Fact]
    public void testLeavesTheFrontWindow()
    {
        var fox = new Companion(size: 90, seed: 7);
        var front = window(5, minX: 200, y: 600);
        var other = window(6, minX: 300, y: 400);
        fox.put(front, x: 500);
        var left = false;
        for (var i = 0; i < 60 * 4; i++)
        {
            fox.step(dt: 1.0 / 60, input: new(surfaces: [floor, front, other], frontWindow: 5));
            if (fox.surfaceID != null && fox.surfaceID != 5) { left = true; break; }
        }
        XCTAssertTrue(left);
    }

    [Fact]
    public void testStaysOnTheFrontWindowWhenYouSetHimDownThere()
    {
        var fox = new Companion(size: 90, seed: 7);
        var front = window(5, minX: 200, y: 600);
        var other = window(6, minX: 300, y: 400);
        fox.put(floor, x: 500);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor, front, other], frontWindow: 5));
        // Picked up, carried over the front window and let go just above it.
        for (var k = 0; k < 30; k++)
        {
            fox.step(dt: 1.0 / 60, input: new(surfaces: [floor, front, other], frontWindow: 5,
                                              heldAt: new Double2(500, 300 + (double)k * 15)));
        }
        for (var i = 0; i < 20; i++) fox.step(dt: 1.0 / 60, input: new(surfaces: [floor, front, other], frontWindow: 5, heldAt: new Double2(500, 760)));
        var landed = false;
        for (var i = 0; i < 60 * 6; i++)
        {
            fox.step(dt: 1.0 / 60, input: new(surfaces: [floor, front, other], frontWindow: 5));
            if (fox.surfaceID == 5) landed = true;
            if (landed && fox.activity is Activity.Crouch) { XCTFail("hops off the window he was put on"); break; }
            if (landed && fox.surfaceID != 5 && !fox.isAirborne) { XCTFail("left the window he was put on"); break; }
        }
        XCTAssertTrue(landed);
    }

    // MARK: The snowman's scarf

    /// Runs him with one snowman, keeping its scarf in step with his events. Returns the events.
    List<Event> runHeist(Companion fox, List<CompanionSurface> surfaces, double seconds,
                         ref bool hasScarf, double groundY = 0, int? surface = null,
                         Func<Companion, bool>? until = null)
    {
        var done = until ?? (_ => false);
        var seen = new List<Event>();
        var t = 0.0;
        while (t < seconds)
        {
            var man = new Companion.Snowman(id: 1, ground: new Double2(900, groundY), radius: 30, hasScarf: hasScarf, surface: surface);
            fox.step(dt: 1.0 / 60, input: new(surfaces: surfaces, world: new(snowmen: [man])));
            foreach (var e in fox.events)
            {
                seen.Add(e);
                if (e is Event.TookScarf) hasScarf = false;
                if (e is Event.GaveScarfBack) hasScarf = true;
            }
            if (done(fox)) break;
            t += 1.0 / 60;
        }
        return seen;
    }

    [Fact]
    public void testSneaksUpOnASnowmanAndRunsOffWithItsScarf()
    {
        var fox = new Companion(size: 90, seed: 21);
        fox.put(floor, x: 300, sitting: 0);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor]));
        XCTAssertTrue(fox.stealScarf(from: 1));
        var scarfOn = true;
        bool crept = false, grinned = false;
        var events = runHeist(fox, surfaces: [floor], seconds: 15, hasScarf: ref scarfOn, until: f =>
        {
            if (f.activity is Activity.Heist { phase: Heist.Sneak } && f.speed > 1) crept = true;
            if (f.activity is Activity.Heist { phase: Heist.Gloat }) grinned = true;
            return false;
        });
        XCTAssertTrue(crept);
        XCTAssertTrue(grinned);
        XCTAssertTrue(events.Contains(Event.tookScarf(snowman: 1)));
        XCTAssertEqual(fox.scarf, 1);
        XCTAssertFalse(scarfOn);
        // Well away from the snowman with it.
        XCTAssertGreaterThan(Math.Abs(fox.position.x - 900), 90.0 * 3);
        // A snowball: he lets go of it and it goes back.
        var hit = fox.hit(at: fox.position + new Double2(0, 40));
        XCTAssertTrue(hit);
        XCTAssertEqual(fox.events.Last(), Event.gaveScarfBack(snowman: 1));
        XCTAssertNil(fox.scarf);
    }

    [Fact]
    public void testComesDownFromAWindowForTheScarf()
    {
        var fox = new Companion(size: 90, seed: 22);
        var w = window(5, minX: 100, y: 500);
        fox.put(w, x: 400, sitting: 0);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor, w]));
        XCTAssertTrue(fox.stealScarf(from: 1));
        var scarfOn = true;
        var events = runHeist(fox, surfaces: [floor, w], seconds: 20, hasScarf: ref scarfOn, until: f => f.scarf != null);
        XCTAssertEqual(fox.surfaceID, -1);
        XCTAssertTrue(events.Contains(Event.tookScarf(snowman: 1)));
    }

    [Fact]
    public void testFindsASnowmanStandingOnDeepSnow()
    {
        var fox = new Companion(size: 90, seed: 25);
        var w = window(5, minX: 100, y: 500);
        fox.put(w, x: 400, sitting: 0);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor, w]));
        XCTAssertTrue(fox.stealScarf(from: 1));
        var scarfOn = true;
        var events = runHeist(fox, surfaces: [floor, w], seconds: 20, hasScarf: ref scarfOn, groundY: 30, surface: -1, until: f => f.scarf != null);
        XCTAssertEqual(fox.surfaceID, -1);
        XCTAssertTrue(events.Contains(Event.tookScarf(snowman: 1)));
    }

    [Fact]
    public void testGetsBoredOfTheScarfAndItGoesBack()
    {
        var fox = new Companion(size: 90, seed: 23);
        fox.put(floor, x: 300, sitting: 0);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor]));
        _ = fox.stealScarf(from: 1);
        var scarfOn = true;
        var events = runHeist(fox, surfaces: [floor], seconds: 200, hasScarf: ref scarfOn,
                              until: f => f.scarf == null && f.events.Count > 0 && f.events.Contains(Event.gaveScarfBack(snowman: 1)));
        XCTAssertTrue(events.Contains(Event.tookScarf(snowman: 1)));
        XCTAssertTrue(events.Contains(Event.gaveScarfBack(snowman: 1)));
        XCTAssertTrue(scarfOn);
    }

    [Fact]
    public void testPickedUpHeDropsTheScarf()
    {
        var fox = new Companion(size: 90, seed: 24);
        fox.put(floor, x: 300, sitting: 0);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor]));
        _ = fox.stealScarf(from: 1);
        var scarfOn = true;
        _ = runHeist(fox, surfaces: [floor], seconds: 15, hasScarf: ref scarfOn, until: f => f.scarf != null);
        XCTAssertEqual(fox.scarf, 1);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor], heldAt: fox.position + new Double2(0, 120)));
        XCTAssertNil(fox.scarf);
        XCTAssertTrue(fox.events.Contains(Event.gaveScarfBack(snowman: 1)));
    }

    [Fact]
    public void testNapsWhileYouWorkAndWakesWhenYouStop()
    {
        var fox = new Companion(size: 90, seed: 8);
        fox.put(floor, x: 700, sitting: 5);
        var t = 0.0;
        while (!fox.isAsleep && t < 400)
        {
            fox.step(dt: 0.05, input: new(surfaces: [floor], idleSeconds: 1));
            t += 0.05;
        }
        XCTAssertTrue(fox.isAsleep);
        XCTAssertGreaterThan(t, Companion.napAfterBusy);
        fox.step(dt: 0.05, input: new(surfaces: [floor], idleSeconds: 30));
        XCTAssertFalse(fox.isAsleep);
    }

    [Fact]
    public void testWandersAndStaysOnHisEdge()
    {
        var fox = new Companion(size: 90, seed: 9);
        var w = window(5, minX: 200, y: 500);
        fox.put(w, x: 500, sitting: 0);
        var moved = false;
        for (var i = 0; i < 60 * 120; i++)
        {
            fox.step(dt: 1.0 / 60, input: new(surfaces: [floor, w], idleSeconds: 60));
            if (Math.Abs(fox.position.x - 500) > 20) moved = true;
            if (fox.surfaceID is int id && new[] { floor, w }.Where(x => x.id == id).Cast<CompanionSurface?>().FirstOrDefault() is CompanionSurface s)
            {
                XCTAssertEqual(fox.position.y, s.y);
                XCTAssertNotNil(s.span(containing: fox.position.x));
            }
        }
        XCTAssertTrue(moved);
    }

    [Fact]
    public void testTurnsToThePointerBehindHim()
    {
        var fox = new Companion(size: 90, seed: 10);
        fox.put(floor, x: 700);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor]));
        var facing = fox.facing;
        var behind = new Double2(700 - facing * 150, 60);
        for (var i = 0; i < 60; i++) fox.step(dt: 1.0 / 60, input: new(surfaces: [floor], pointer: behind));
        XCTAssertEqual(fox.facing, -facing);
    }

    [Fact]
    public void testPouncesOnAFlick()
    {
        var fox = new Companion(size: 90, seed: 11);
        fox.put(floor, x: 700);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor]));
        var target = new Double2(700 + fox.facing * 180, 20);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor], pointer: target, pointerVelocity: new Double2(2500, 0)));
        for (var i = 0; i < 10; i++) fox.step(dt: 1.0 / 60, input: new(surfaces: [floor]));
        XCTAssertGreaterThan(fox.crouch, 0.0);
        var t = 0.0;
        var flew = false;
        while (t < 2)
        {
            fox.step(dt: 1.0 / 60, input: new(surfaces: [floor]));
            if (fox.isAirborne) flew = true;
            t += 1.0 / 60;
        }
        XCTAssertTrue(flew);
        XCTAssertEqual(fox.position.x, target.x, accuracy: 2);
        XCTAssertEqual(fox.surfaceID, -1);
    }

    // MARK: Picked up, stroked, greeted

    [Fact]
    public void testHangsWhenPickedUpAndIsThrownWhenLetGo()
    {
        var fox = new Companion(size: 90, seed: 12);
        fox.put(floor, x: 700);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor]));
        XCTAssertTrue(fox.contains(new Double2(700, 40)));
        var p = new Double2(700.0, 300);
        for (var i = 0; i < 30; i++) fox.step(dt: 1.0 / 60, input: new(surfaces: [floor], heldAt: p));
        XCTAssertTrue(fox.isHeld);
        XCTAssertNil(fox.surfaceID);
        XCTAssertGreaterThan(fox.position.y, 100.0);
        // He swings nose up, then settles back towards his hang.
        XCTAssertLessThan(fox.swing, 0.0);
        // A quick sweep to the right and let go: thrown, he flies right and lands on the floor.
        for (var i = 0; i < 6; i++)
        {
            p.x += 15;
            fox.step(dt: 1.0 / 60, input: new(surfaces: [floor], heldAt: p));
        }
        var letGo = fox.position.x;
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor]));
        XCTAssertTrue(fox.isAirborne);
        var t = 0.0;
        while (fox.isAirborne && t < 3)
        {
            fox.step(dt: 1.0 / 60, input: new(surfaces: [floor]));
            t += 1.0 / 60;
        }
        XCTAssertEqual(fox.surfaceID, -1);
        XCTAssertEqual(fox.position.y, 0.0);
        XCTAssertGreaterThan(fox.position.x, letGo + 50);
    }

    [Fact]
    public void testThrownHardHeBouncesOffTheEndOfTheScreen()
    {
        var fox = new Companion(size: 90, seed: 13);
        fox.put(floor, x: 1300);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor]));
        var p = new Double2(1300.0, 400);
        for (var i = 0; i < 10; i++)
        {
            p.x += 40;
            fox.step(dt: 1.0 / 60, input: new(surfaces: [floor], heldAt: p));
        }
        for (var i = 0; i < 240; i++)
        {
            fox.step(dt: 1.0 / 60, input: new(surfaces: [floor]));
            XCTAssertLessThanOrEqual(fox.position.x, 1440.0);
        }
        XCTAssertEqual(fox.surfaceID, -1);
    }

    [Fact]
    public void testLeansIntoBeingStroked()
    {
        var fox = new Companion(size: 90, seed: 14);
        fox.put(floor, x: 700, sitting: 0);
        for (var i = 0; i < 5; i++) fox.step(dt: 1.0 / 60, input: new(surfaces: [floor], idleSeconds: 60));
        for (var i = 0; i < 30; i++) fox.step(dt: 1.0 / 60, input: new(surfaces: [floor], idleSeconds: 0, petting: true));
        XCTAssertTrue(fox.expression.eyesClosed);
        XCTAssertGreaterThan(fox.expression.wag, 0.5);
        XCTAssertEqual(fox.speed, 0.0);
        // Stops stroking: he opens his eyes again soon after.
        for (var i = 0; i < 120; i++) fox.step(dt: 1.0 / 60, input: new(surfaces: [floor], idleSeconds: 60));
        if (fox.activity is Activity.Gesture { kind: Gesture.petted }) XCTFail("still being petted");
    }

    [Fact]
    public void testGreetsYouWhenYouComeBack()
    {
        var fox = new Companion(size: 90, seed: 15);
        fox.put(floor, x: 300);
        for (var i = 0; i < 10; i++) fox.step(dt: 0.1, input: new(surfaces: [floor], idleSeconds: 300));
        // Back: he trots to where the pointer is.
        var reached = false;
        for (var i = 0; i < 60 * 8; i++)
        {
            fox.step(dt: 1.0 / 60, input: new(surfaces: [floor], pointer: new Double2(900, 400), idleSeconds: 0.5));
            if (Math.Abs(fox.position.x - 900) < 60) reached = true;
        }
        XCTAssertTrue(reached);
    }

    [Fact]
    public void testThunderMakesHimJump()
    {
        var fox = new Companion(size: 90, seed: 16);
        fox.put(floor, x: 700);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor]));
        var flew = false;
        for (var i = 0; i < 60; i++)
        {
            fox.step(dt: 1.0 / 60, input: new(surfaces: [floor], world: new(thunder: 1)));
            if (fox.isAirborne) flew = true;
        }
        XCTAssertTrue(flew);
        XCTAssertEqual(fox.surfaceID, -1);
    }

    [Fact]
    public void testShakesHimselfDryWhenTheRainStops()
    {
        var fox = new Companion(size: 90, seed: 17);
        fox.put(floor, x: 700);
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor], world: new(raining: true)));
        fox.step(dt: 1.0 / 60, input: new(surfaces: [floor], world: new(raining: false)));
        XCTAssertTrue(fox.events.Any(e => e is Event.Burst { kind: Companion.Burst.water }));
        for (var i = 0; i < 15; i++) fox.step(dt: 1.0 / 60, input: new(surfaces: [floor]));
        XCTAssertGreaterThan(fox.expression.shake, 0.5);
    }

    // MARK: The seasons

    /// Runs him for a while, idle, in a world, and collects what he did.
    void live(Companion fox, Companion.World world, double seconds, List<CompanionSurface>? surfaces = null,
              Action<Companion>? each = null)
    {
        var t = 0.0;
        while (t < seconds)
        {
            fox.step(dt: 1.0 / 30, input: new(surfaces: surfaces ?? [floor], idleSeconds: 60, world: world));
            each?.Invoke(fox);
            t += 1.0 / 30;
        }
    }

    [Fact]
    public void testDivesIntoDeepSnow()
    {
        var fox = new Companion(size: 90, seed: 18);
        fox.put(floor, x: 700, sitting: 0);
        var world = new Companion.World(season: Season.winter, cover: (_, _) => (snow: 20, leaves: 0));
        bool buried = false, burst = false;
        live(fox, world: world, seconds: 240, each: f =>
        {
            if (f.activity is Activity.Buried { cover: Companion.Cover.snow }) buried = true;
            if (f.events.Any(e => e is Event.Burst { kind: Companion.Burst.snow })) burst = true;
            XCTAssertEqual(f.isAirborne ? 0 : f.position.y, 0.0);
        });
        XCTAssertTrue(buried);
        XCTAssertTrue(burst);
    }

    [Fact]
    public void testDivesIntoFallenLeavesAndCarriesOneUp()
    {
        var fox = new Companion(size: 90, seed: 19);
        var w = window(5, minX: 400, y: 160);
        fox.put(floor, x: 700, sitting: 0);
        var world = new Companion.World(season: Season.autumn, cover: (id, _) => (snow: 0, leaves: id < 0 ? 6 : 0));
        bool dived = false, picked = false, carriedUp = false, putDown = false;
        live(fox, world: world, seconds: 600, surfaces: [floor, w], each: f =>
        {
            if (f.activity is Activity.Buried { cover: Companion.Cover.leaves }) dived = true;
            if (f.events.Contains(Event.pickedUp(Companion.Thing.Kind.leaf))) picked = true;
            if (f.carrying == Companion.Thing.Kind.leaf && f.surfaceID == 5) carriedUp = true;
            if (f.events.Any(e => e is Event.PutDown { kind: Companion.Thing.Kind.leaf })) putDown = true;
        });
        XCTAssertTrue(dived);
        XCTAssertTrue(picked);
        XCTAssertTrue(carriedUp);
        XCTAssertTrue(putDown);
    }

    [Fact]
    public void testChasesAButterflyAndLeapsAtIt()
    {
        var fox = new Companion(size: 90, seed: 20);
        fox.put(floor, x: 300, sitting: 0);
        bool leapt = false, chased = false;
        var t = 0.0;
        while (t < 120 && !leapt)
        {
            // The butterfly drifts slowly right, a little above him.
            var fly = new Companion.Thing(id: 7, kind: Companion.Thing.Kind.butterfly, position: new Double2(500 + 20 * t.truncatingRemainder(20), 150));
            fox.step(dt: 1.0 / 30, input: new(surfaces: [floor], idleSeconds: 60,
                                              world: new(season: Season.summer, things: [fly], hour: 10)));
            if (fox.activity is Activity.Chase { thing: 7 }) chased = true;
            if (chased && fox.isAirborne) leapt = true;
            t += 1.0 / 30;
        }
        XCTAssertTrue(chased);
        XCTAssertTrue(leapt);
    }

    [Fact]
    public void testNapsByTheCampfire()
    {
        var fox = new Companion(size: 90, seed: 21);
        fox.put(floor, x: 300, sitting: 1);
        var t = 0.0;
        while (!fox.isAsleep && t < 400)
        {
            fox.step(dt: 0.05, input: new(surfaces: [floor], idleSeconds: 1,
                                          world: new(season: Season.winter, campfire: new Double2(900, 0))));
            t += 0.05;
        }
        XCTAssertTrue(fox.isAsleep);
        XCTAssertEqual(Math.Abs(fox.position.x - 900), 90 * 1.25, accuracy: 5);
        XCTAssertEqual(fox.facing, 1.0);
    }

    [Fact]
    public void testWakesWithAYawnAndAStretch()
    {
        var fox = new Companion(size: 90, seed: 22);
        fox.put(floor, x: 700, sitting: 0);
        var t = 0.0;
        while (!fox.isAsleep && t < 400)
        {
            fox.step(dt: 0.05, input: new(surfaces: [floor], idleSeconds: 1));
            t += 0.05;
        }
        XCTAssertTrue(fox.isAsleep);
        bool yawned = false, stretched = false;
        for (var i = 0; i < 30 * 6; i++)
        {
            fox.step(dt: 1.0 / 30, input: new(surfaces: [floor], idleSeconds: 30));
            if (fox.activity is Activity.Gesture { kind: Gesture.yawn }) yawned = true;
            if (fox.activity is Activity.Gesture { kind: Gesture.stretch }) stretched = true;
        }
        XCTAssertTrue(yawned);
        XCTAssertTrue(stretched);
    }

    [Fact]
    public void testStaysOnHisEdgesWhateverTheSeason()
    {
        var w = window(5, minX: 200, y: 400);
        var seasons = new[] { Season.winter, Season.spring, Season.summer, Season.autumn };
        for (var i = 0; i < seasons.Length; i++)
        {
            var season = seasons[i];
            var fox = new Companion(size: 90, seed: 30 + (ulong)i);
            fox.put(floor, x: 700, sitting: 0);
            List<Companion.Thing> things = [new Companion.Thing(id: 1, kind: season == Season.summer ? Companion.Thing.Kind.butterfly : Companion.Thing.Kind.leaf, position: new Double2(800, 200))];
            var world = new Companion.World(season: season, snowing: season == Season.winter, things: things,
                                            cover: (_, _) => (snow: season == Season.winter ? 15 : 0, leaves: season == Season.autumn ? 5 : 0));
            live(fox, world: world, seconds: 300, surfaces: [floor, w], each: f =>
            {
                if (f.surfaceID is int id && !f.isAirborne && new[] { floor, w }.Where(x => x.id == id).Cast<CompanionSurface?>().FirstOrDefault() is CompanionSurface s)
                {
                    XCTAssertEqual(f.position.y, s.y);
                    XCTAssertNotNil(s.span(containing: f.position.x));
                }
                XCTAssertGreaterThan(f.position.y, -1.0);
            });
        }
    }

    [Fact]
    public void testStaysPlayfulWhileYouUseTheMouse()
    {
        // The pointer moving about all the time, no typing: he does the season's things and does not
        // settle into a nap after two minutes.
        var fox = new Companion(size: 90, seed: 40);
        fox.put(floor, x: 700, sitting: 0);
        var world = new Companion.World(season: Season.autumn, cover: (id, _) => (snow: 0, leaves: id < 0 ? 6 : 0));
        var moods = 0; var asleepFor = 0.0;
        Activity? last = null;
        var t = 0.0;
        while (t < 300)
        {
            fox.step(dt: 1.0 / 30, input: new(surfaces: [floor], idleSeconds: 0.2, typingIdle: 600, world: world));
            if (fox.activity != last)
            {
                if (fox.activity is Activity.Buried) moods += 1;
                if (fox.activity is Activity.Gesture { kind: Gesture.listen }) moods += 1;
                last = fox.activity;
            }
            if (fox.isAsleep) asleepFor += 1.0 / 30;
            t += 1.0 / 30;
        }
        XCTAssertGreaterThan(moods, 2);
        XCTAssertLessThan(asleepFor, 200.0);
    }

    [Fact]
    public void testTypingStillSendsHimToSleep()
    {
        var fox = new Companion(size: 90, seed: 41);
        fox.put(floor, x: 700, sitting: 5);
        var t = 0.0;
        while (!fox.isAsleep && t < 400)
        {
            fox.step(dt: 0.05, input: new(surfaces: [floor], idleSeconds: 0.5, typingIdle: 1));
            t += 0.05;
        }
        XCTAssertTrue(fox.isAsleep);
        // Stops typing but keeps the mouse moving: he wakes after a while.
        for (var i = 0; i < 20 * 25; i++) fox.step(dt: 0.05, input: new(surfaces: [floor], idleSeconds: 0.5, typingIdle: 25));
        XCTAssertFalse(fox.isAsleep);
    }

    // MARK: Snow play

    /// The fox and real snowballs on one floor: the fox's events go to the balls, the balls go back
    /// to the fox as what lies about.
    sealed class Yard
    {
        public Companion fox;
        public SnowballSystem balls = new();
        public readonly LandingSurface edge = new(id: -1, minX: 0, y: 0, cellWidth: 4, cellCount: 360, visible: [R.halfOpen(0, 360)]);
        public double snow;
        public List<Event> events = new();

        public Yard(ulong seed, double snow)
        {
            fox = new Companion(size: 90, seed: seed);
            this.snow = snow;
        }

        public void step(double dt = 1.0 / 30)
        {
            var floor = new CompanionSurface(edge, isWindow: false);
            var loose = balls.balls.Where(b => balls.isLoose(b.id)).Select(b =>
            {
                int? on = null;
                if (b.support is Snowball.Support.Surface s) on = s.id;
                return new Companion.Ball(id: b.id, position: b.position, radius: b.radius, velocity: b.velocity, surface: on);
            }).ToList();
            var depth = snow;
            fox.step(dt: dt, input: new(surfaces: [floor], idleSeconds: 0.3, typingIdle: 600,
                                        world: new(season: Season.winter, cover: (_, _) => (snow: depth, leaves: 0), balls: loose)));
            foreach (var e in fox.events)
            {
                events.Add(e);
                switch (e)
                {
                    case Event.MakeBall m: _ = balls.add(at: m.at, radius: m.radius, seed: 0.5f); break;
                    case Event.Bat b: balls.bat(id: b.id, velocity: b.velocity); break;
                    case Event.Shove s: balls.shove(id: s.id, toX: s.toX, speed: s.speed); break;
                    case Event.Cradle c: balls.cradle(id: c.id, at: c.at); break;
                    default: break;
                }
            }
            var height = (float)snow;
            balls.step(dt: dt, surfaces: [edge], surfaceTop: (_, _) => height, pointer: null, pointerVelocity: Double2.zero,
                       floorY: -100, collect: (_, from, to) => height > 2 ? (float)(to - from) * 4 * 1.2f : 0);
        }
    }

    [Fact]
    public void testPlaysWithASnowballLikeACat()
    {
        var yard = new Yard(seed: 50, snow: 0);
        yard.fox.put(yard.edge.asCompanionSurface(), x: 600, sitting: 0);
        var id = yard.balls.add(at: new Double2(800, 30), radius: 14, seed: 0.3f);
        yard.step();
        yard.fox.playWith(ball: id);
        bool stalked = false, swiped = false;
        double lowest = 9999.0, highest = -9999.0;
        for (var i = 0; i < 30 * 25; i++)
        {
            yard.step();
            if (yard.fox.activity is Activity.Play { mode: PlayMode.Stalk }) stalked = true;
            if (yard.fox.expression.swipe > 0.5) swiped = true;
            if (yard.balls.balls.Where(x => x.id == id).Cast<Snowball?>().FirstOrDefault() is Snowball b)
            {
                lowest = Math.Min(lowest, b.position.x);
                highest = Math.Max(highest, b.position.x);
            }
            XCTAssertGreaterThanOrEqual(yard.fox.position.y, -0.01);
        }
        var bats = yard.events.Count(e => e is Event.Bat bat && bat.velocity.x != 0);
        XCTAssertTrue(stalked);
        XCTAssertTrue(swiped);
        XCTAssertGreaterThanOrEqual(bats, 3);
        // The ball went places, and stayed on the screen.
        XCTAssertGreaterThan(highest - lowest, 150.0);
        XCTAssertNotNil(yard.balls.balls.Where(x => x.id == id).Cast<Snowball?>().FirstOrDefault());
        XCTAssertGreaterThan(lowest, 0.0);
        XCTAssertLessThan(highest, 1440.0);
    }

    [Fact]
    public void testLiesOnHisBackHuggingTheSnowballAndKicksIt()
    {
        // Whether he flops over is up to him: play with a few foxes until one does, then watch it through.
        var done = false;
        for (ulong seed = 60; seed < 72 && !done; seed++)
        {
            var yard = new Yard(seed: seed, snow: 0);
            yard.fox.put(yard.edge.asCompanionSurface(), x: 600, sitting: 0);
            var id = yard.balls.add(at: new Double2(760, 30), radius: 16, seed: 0.3f);
            yard.step();
            yard.fox.playWith(ball: id);
            double? start = null;
            var held = 0; var overHim = false; double onBack = 0.0, bellyMax = 0.0, clock = 0.0;
            for (var i = 0; i < 30 * 40; i++)
            {
                yard.step();
                clock += 1.0 / 30;
                if (yard.fox.activity is not Activity.Play { mode: PlayMode.OnBack })
                {
                    if (start != null) break;
                    continue;
                }
                start ??= clock;
                onBack = clock - start!.Value;
                bellyMax = Math.Max(bellyMax, yard.fox.belly);
                XCTAssertEqual(yard.fox.doing, "Kicking a snowball on his back");
                if (yard.balls.balls.Where(x => x.id == id).Cast<Snowball?>().FirstOrDefault() is Snowball b && b.support == Snowball.Support.fox)
                {
                    held += 1;
                    // On his chest, close over him, up off the snow.
                    if (Math.Abs(b.position.x - yard.fox.position.x) < 45 && b.bottom > 15) overHim = true;
                }
            }
            if (start == null) continue;
            done = true;
            XCTAssertEqual(bellyMax, 2, accuracy: 0.01);
            XCTAssertGreaterThan(onBack, 3.0);
            XCTAssertGreaterThan(held, 60);
            XCTAssertTrue(overHim);
            // He sends it off at the end (a kick into the air or a roll down his tummy) and is up after it.
            XCTAssertTrue(yard.events.Any(e => e is Event.Bat bat && bat.id == id && bat.velocity.y >= 60));
            for (var i = 0; i < 30; i++) yard.step();
            XCTAssertEqual(yard.fox.belly, 0.0);
            XCTAssertNotEqual(yard.balls.balls.Where(x => x.id == id).Cast<Snowball?>().FirstOrDefault()?.support, Snowball.Support.fox);
        }
        XCTAssertTrue(done, "no fox lay on his back with the ball");
    }

    [Fact]
    public void testMakesASnowballAndPushesItUntilItGrows()
    {
        var yard = new Yard(seed: 51, snow: 12);
        yard.fox.put(yard.edge.asCompanionSurface(), x: 700, sitting: 0);
        var made = false; var grew = 0.0;
        for (var i = 0; i < 30 * 240; i++)
        {
            yard.step();
            if (yard.events.Any(e => e is Event.MakeBall)) made = true;
            grew = Math.Max(grew, yard.balls.balls.Count > 0 ? yard.balls.balls.Max(b => b.radius) : 0);
            if (grew > 16) break;
        }
        XCTAssertTrue(made);
        XCTAssertGreaterThan(grew, 16.0);
    }

    [Fact]
    public void testRollsOverInTheSnow()
    {
        var yard = new Yard(seed: 52, snow: 10);
        yard.fox.put(yard.edge.asCompanionSurface(), x: 700, sitting: 0);
        yard.step();
        yard.fox.rollOver();
        double over = 0.0, rocked = 0.0; var drawn = false;
        for (var i = 0; i < 30 * 5; i++)
        {
            yard.step();
            over = Math.Max(over, yard.fox.belly);
            rocked = Math.Max(rocked, Math.Abs(yard.fox.tilt));
            // He rolls as the puppet, not as a spinning picture.
            if (yard.fox.wantsWhole != null && yard.fox.belly > 0) drawn = true;
        }
        XCTAssertEqual(over, 2, accuracy: 0.01);
        XCTAssertGreaterThan(rocked, 0.1);
        XCTAssertFalse(drawn);
        XCTAssertTrue(yard.events.Any(e => e is Event.Flatten));
        XCTAssertEqual(yard.fox.belly, 0.0);
    }

    [Fact]
    public void testNapsAndWakesWhenAsked()
    {
        var fox = new Companion(size: 90, seed: 53);
        fox.put(floor, x: 700);
        fox.step(dt: 1.0 / 30, input: new(surfaces: [floor], idleSeconds: 0.3, typingIdle: 600));
        fox.napNow();
        for (var i = 0; i < 30 * 3; i++) fox.step(dt: 1.0 / 30, input: new(surfaces: [floor], idleSeconds: 0.3, typingIdle: 600));
        XCTAssertTrue(fox.isAsleep);
        XCTAssertEqual(fox.doing, "Asleep");
        fox.wake();
        XCTAssertFalse(fox.isAsleep);
    }
}

static class LandingSurfaceCompanionExtensions
{
    public static CompanionSurface asCompanionSurface(this LandingSurface s) => new(s, isWindow: false);
}
