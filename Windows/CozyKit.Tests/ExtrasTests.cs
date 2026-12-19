// Twin of Tests/CozyKitTests/ExtrasTests.swift
namespace CozyKit.Tests;

public class ExtrasTests
{
    [Fact]
    public void testAdventHasOneItemPerDay()
    {
        XCTAssertEqual(Advent.items.Count, 24);
        XCTAssertEqual(Advent.items.Select(i => i.file).ToHashSet().Count, 24);
        XCTAssertEqual(Advent.item(day: 24)?.file, "reindeer");
        XCTAssertNil(Advent.item(day: 0));
        XCTAssertNil(Advent.item(day: 25));
    }

    [Fact]
    public void testCursorPushPartsFlakes()
    {
        var cursor = new Float4(100, 100, 70, 1);
        var near = CursorPush.offset(flake: new Float2(110, 100), cursor: cursor);
        XCTAssertGreaterThan(near.x, 10f);
        XCTAssertEqual(near.y, 0, accuracy: 0.001f);
        XCTAssertEqual(CursorPush.offset(flake: new Float2(200, 100), cursor: cursor), Float2.zero);
        XCTAssertEqual(CursorPush.offset(flake: new Float2(110, 100), cursor: new Float4(100, 100, 70, 0)), Float2.zero);
        XCTAssertEqual(CursorPush.strength(speed: 100), 0f);
        XCTAssertEqual(CursorPush.strength(speed: 5000), 1f);
    }

    [Fact]
    public void testLeavesFallLandAndFade()
    {
        var fall = new FlutterFall(maxCount: 20, kinds: 8, sizes: R.closed(20.0, 30.0), fallSpeed: 60, seed: 7);
        for (int n = 0; n < 600; n++) fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 10, density: 1);
        XCTAssertFalse(fall.particles.Count == 0);
        XCTAssertLessThanOrEqual(fall.particles.Count(p => p.restingFor == null), 21);
        XCTAssertTrue(fall.particles.All(p => p.kind >= 0 && p.kind < 8));
        // Long enough for the first ones to reach the floor.
        XCTAssertTrue(fall.particles.Any(p => p.restingFor != null));
        for (int n = 0; n < 3000; n++) fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0);
        XCTAssertTrue(fall.particles.Count == 0);
    }

    [Fact]
    public void testLeafBlowerSendsLeavesAway()
    {
        var fall = new FlutterFall(maxCount: 30, kinds: 8, sizes: R.closed(20.0, 30.0), fallSpeed: 55, seed: 11);
        // Let leaves fall and settle, then stop new ones.
        for (int n = 0; n < 900; n++) fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 1);
        for (int n = 0; n < 60; n++) fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0);
        var resting = fall.particles.Where(p => p.restingFor != null).ToList();
        XCTAssertFalse(resting.Count == 0);
        // Nothing behind the nozzle is touched.
        var behind = fall.particles.Count(p => p.position.x < 300);
        var caught = fall.blow(nozzle: new Double2(400, 10), direction: 1, reach: 160, strength: 260);
        XCTAssertEqual(caught, fall.particles.Count(p => p.blown));
        XCTAssertTrue(fall.particles.Where(p => p.blown).All(p => p.restingFor == null && p.gust.x > 0 && p.gust.y > 0));
        XCTAssertEqual(fall.particles.Count(p => p.position.x < 300 && !p.blown), behind);
        // Keep blowing along the floor to the right edge: the leaves end up off the screen, not wrapped round.
        var x = 400.0;
        for (int n = 0; n < 600; n++)
        {
            fall.blow(nozzle: new Double2(x, 10), direction: 1, reach: 160, strength: 260);
            fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0);
            x = Math.Min(900, x + 4);
        }
        XCTAssertFalse(fall.particles.Any(p => p.blown && p.position.x > 0 && p.position.x < 400));
    }

    // MARK: Leaves on window tops and the Dock

    /// A window top 400 points wide at y 300, from x 200, in 4-point cells.
    private FlutterFall.Ledge windowTop(int id = 7, double minX = 200, double y = 300, List<HalfOpenRange<int>>? visible = null,
                                       double catches = 1, Double2 velocity = default)
        => new FlutterFall.Ledge(surface: new LandingSurface(id: id, minX: minX, y: y, cellWidth: 4, cellCount: 100,
                                                             visible: visible ?? [R.halfOpen(0, 100)]),
                                 catches: catches, velocity: velocity);

    /// Leaves falling for `seconds` over an 800 x 600 screen, then no new ones for a second.
    private FlutterFall settled(List<FlutterFall.Ledge> on, double seconds = 20, ulong seed = 5)
    {
        var ledges = on;
        var fall = new FlutterFall(maxCount: 40, kinds: 8, sizes: R.closed(20.0, 30.0), fallSpeed: 55, seed: seed);
        for (int n = 0; n < (int)(seconds * 30); n++) fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 1, ledges: ledges);
        for (int n = 0; n < 30; n++) fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0, ledges: ledges);
        return fall;
    }

    [Fact]
    public void testLeavesSettleOnAWindowTopAndRideAlongWithIt()
    {
        var fall = settled(on: [windowTop()]);
        var perched = fall.particles.Where(p => p.perch == 7).ToList();
        XCTAssertFalse(perched.Count == 0);
        foreach (var p in perched)
        {
            XCTAssertEqual(p.position.y, 300 + p.size * 0.2, accuracy: 0.001);
            XCTAssertTrue(R.halfOpen(200.0, 600.0).contains(p.position.x));
            XCTAssertNotNil(p.restingFor);
        }
        // None of them stands in mid-air under the window top.
        XCTAssertFalse(fall.particles.Any(p => p.restingFor != null && p.perch == null && p.position.y > 20));

        // The window moves 50 points right: its leaves go with it.
        var before = fall.particles.Select((p, i) => (p, i)).Where(t => t.p.perch == 7)
            .ToDictionary(t => t.i, t => t.p.position.x);
        fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0, ledges: [windowTop(minX: 250)]);
        foreach (var (index, x) in before)
        {
            XCTAssertEqual(fall.particles[index].perch, 7);
            XCTAssertEqual(fall.particles[index].position.x, x + 50, accuracy: 0.001);
        }

        // Another window in front hides the top: the leaves stay but are not drawn.
        fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0, ledges: [windowTop(minX: 250, visible: [])]);
        XCTAssertTrue(fall.particles.Where(p => p.perch == 7).All(p => p.covered));
        XCTAssertEqual(fall.particles.Count(p => p.perch == 7), before.Count);

        // The window closes: they fall.
        fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0, ledges: []);
        XCTAssertFalse(fall.particles.Any(p => p.perch != null));
        XCTAssertEqual(fall.particles.Count(p => p.fromLedge == 7 && p.restingFor == null), before.Count);
    }

    [Fact]
    public void testOnlySomeLeavesStayOnAWindowTop()
    {
        var some = settled(on: [windowTop(catches: 0.5)], seconds: 30);
        var all = settled(on: [windowTop(catches: 1)], seconds: 30);
        var none = settled(on: [windowTop(catches: 0)], seconds: 30);
        XCTAssertFalse(none.particles.Any(p => p.perch != null));
        XCTAssertGreaterThan(some.particles.Count(p => p.perch != null), 0);
        XCTAssertGreaterThan(all.particles.Count(p => p.perch != null), some.particles.Count(p => p.perch != null));
        // With some passing it, leaves still reach the floor under the window.
        XCTAssertTrue(some.particles.Any(p => p.restingFor != null && p.perch == null && R.halfOpen(200.0, 600.0).contains(p.position.x)));
    }

    [Fact]
    public void testThePointerKnocksLeavesOffAWindowTop()
    {
        var ledge = windowTop();
        var fall = settled(on: [ledge]);
        var perched = fall.particles.Count(p => p.perch == 7);
        XCTAssertGreaterThan(perched, 0);

        // Along the title bar, under the top edge: nothing moves.
        XCTAssertEqual(fall.brush(from: new Double2(150, 285), to: new Double2(650, 285), velocity: new Double2(300, 0), fast: false), 0);
        XCTAssertEqual(fall.particles.Count(p => p.perch == 7), perched);

        // Slowly along the top of the window, through the leaves: every one of them falls.
        var knocked = Enumerable.Range(0, fall.particles.Count).Where(i => fall.particles[i].perch == 7).ToList();
        XCTAssertEqual(fall.brush(from: new Double2(150, 304), to: new Double2(650, 304), velocity: new Double2(120, 0), fast: false), perched);
        XCTAssertFalse(fall.particles.Any(p => p.perch != null));
        foreach (var i in knocked)
        {
            XCTAssertEqual(fall.particles[i].fromLedge, 7);
            XCTAssertNil(fall.particles[i].restingFor);
            XCTAssertGreaterThan(fall.particles[i].gust.y, 0.0);
        }

        // They fall past the window they came off and end up on the floor. (No new leaves come, and
        // none has rested long enough to fade, so they keep their places in the list.)
        for (int n = 0; n < 30 * 12; n++) fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0, ledges: [ledge]);
        foreach (var i in knocked)
        {
            XCTAssertNil(fall.particles[i].perch);
            XCTAssertNotNil(fall.particles[i].restingFor);
            XCTAssertLessThan(fall.particles[i].position.y, 20.0);
        }
    }

    [Fact]
    public void testAQuickSweepKicksUpFallenLeaves()
    {
        var fall = settled(on: []);
        var fallen = Enumerable.Range(0, fall.particles.Count)
            .Where(i => fall.particles[i].restingFor != null && R.halfOpen(100.0, 700.0).contains(fall.particles[i].position.x)).ToList();
        XCTAssertFalse(fallen.Count == 0);
        // A slow pass along the floor leaves them lying.
        XCTAssertEqual(fall.brush(from: new Double2(100, 8), to: new Double2(700, 8), velocity: new Double2(150, 0), fast: false), 0);
        // A quick one kicks every one it passes up and along.
        fall.brush(from: new Double2(100, 8), to: new Double2(700, 8), velocity: new Double2(900, 0), fast: true);
        foreach (var i in fallen)
        {
            XCTAssertNil(fall.particles[i].restingFor);
            XCTAssertGreaterThanOrEqual(fall.particles[i].gust.y, 150.0);
        }
        XCTAssertGreaterThan(fallen.Count(i => fall.particles[i].gust.x > 0), fallen.Count / 2);
        // They come back down.
        for (int n = 0; n < 30 * 10; n++) fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0);
        foreach (var i in fallen)
            XCTAssertNotNil(fall.particles[i].restingFor);
    }

    [Fact]
    public void testDraggingAWindowQuicklyShakesItsLeavesOff()
    {
        var fall = settled(on: [windowTop()]);
        var perched = fall.particles.Count(p => p.perch == 7);
        XCTAssertGreaterThan(perched, 0);
        // A gentle drag: they ride along.
        fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0,
                  ledges: [windowTop(minX: 205, velocity: new Double2(150, 0))]);
        XCTAssertEqual(fall.particles.Count(p => p.perch == 7), perched);
        // A fling: every leaf lets go and is thrown the way the window went.
        fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 0,
                  ledges: [windowTop(minX: 280, velocity: new Double2(2400, 0))]);
        XCTAssertFalse(fall.particles.Any(p => p.perch != null));
        XCTAssertTrue(fall.particles.Where(p => p.fromLedge == 7).All(p => p.gust.x > 0));
    }

    [Fact]
    public void testLeavesLandOnTheDockNotInFrontOfIt()
    {
        // The floor holds leaves only either side of the Dock (x 200...600); the Dock's top is at y 70.
        var floor = new LandingSurface(id: -1, minX: 0, y: 0, cellWidth: 4, cellCount: 200, visible: [R.halfOpen(0, 50), R.halfOpen(150, 200)]);
        var dock = new FlutterFall.Ledge(surface: new LandingSurface(id: -1000, minX: 200, y: 70, cellWidth: 4, cellCount: 100,
                                                                     visible: [R.halfOpen(0, 100)]), catches: 0.85);
        var fall = new FlutterFall(maxCount: 40, kinds: 8, sizes: R.closed(20.0, 30.0), fallSpeed: 55, seed: 9);
        for (int n = 0; n < 30 * 25; n++)
            fall.step(dt: 1.0 / 30, width: 800, height: 600, wind: 0, density: 1, ledges: [dock], floor: floor);
        XCTAssertTrue(fall.particles.Any(p => p.perch == -1000));
        XCTAssertTrue(fall.particles.Any(p => p.restingFor != null && p.perch == null));
        // Nothing lies over the Dock's icons; leaves that miss its top fall on off the screen.
        XCTAssertFalse(fall.particles.Any(p =>
            p.restingFor != null && p.perch == null && p.position.x > 204 && p.position.x < 596));
        XCTAssertTrue(fall.particles.All(p => p.position.y > -p.size * 2));
    }

    [Fact]
    public void testTheLeafBlowerTakesLeavesOffTheDock()
    {
        var dock = new FlutterFall.Ledge(surface: new LandingSurface(id: -1000, minX: 200, y: 70, cellWidth: 4, cellCount: 100,
                                                                     visible: [R.halfOpen(0, 100)]), catches: 1);
        var fall = settled(on: [dock]);
        XCTAssertTrue(fall.particles.Any(p => p.perch == -1000 && p.position.x > 300));
        fall.blow(nozzle: new Double2(280, 12), direction: 1, reach: 170, strength: 240);
        var blown = fall.particles.Where(p => p.blown && p.fromLedge == -1000).ToList();
        XCTAssertFalse(blown.Count == 0);
        XCTAssertTrue(blown.All(p => p.perch == null && p.restingFor == null));
    }

    [Fact]
    public void testFireworksBurstAndDieOut()
    {
        var show = new Fireworks(seed: 3);
        for (int n = 0; n < 60; n++) show.step(dt: 1.0 / 30, width: 1440, height: 900, launching: true);
        XCTAssertFalse(show.sparks.Count == 0);
        for (int n = 0; n < 120; n++) show.step(dt: 1.0 / 30, width: 1440, height: 900, launching: false);
        XCTAssertTrue(show.sparks.Count == 0);
    }

    [Fact]
    public void testFirefliesStayLow()
    {
        for (int i = 0; i < 12; i++)
        {
            // Swift's `stride(from: 0.0, to: 600, by: 7.3)`: start + n * step, not a running sum.
            for (int n = 0; 0.0 + n * 7.3 < 600; n++)
            {
                var t = 0.0 + n * 7.3;
                var state = Fireflies.state(index: i, time: t);
                XCTAssertLessThan(state.position.y, 0.45);
                XCTAssertGreaterThanOrEqual(state.glow, 0.0);
            }
        }
    }
}
