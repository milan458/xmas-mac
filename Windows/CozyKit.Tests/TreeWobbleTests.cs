// Twin of Tests/CozyKitTests/TreeWobbleTests.swift
namespace CozyKit.Tests;

public class TreeWobbleTests
{
    private readonly Double2 @base = new(300, 500);

    /// Runs `seconds` with the window's sideways speed given by `velocity(t)`, the floor at `floorY`.
    /// Returns the furthest lean and where it landed, if it did.
    private (double maxLean, Double2? landed) run(ref TreeWobble tree, double seconds, double from = 0, double floorY = 0,
                                                  ClosedRange<double>? bounds = null, Func<double, double>? velocity = null)
    {
        velocity ??= _ => 0;
        var t0 = from;
        var dt = 1.0 / 60;
        var lean = 0.0;
        Double2? landed = null;
        var last = velocity(t0);
        var t = t0;
        while (t < t0 + seconds)
        {
            t += dt;
            var v = velocity(t);
            if (tree.step(dt, new Double2((v - last) / dt, 0), floorY, t, bounds) is TreeWobble.Event.Landed l)
            {
                landed = l.position;
            }
            last = v;
            lean = Math.Max(lean, Math.Abs(tree.angle));
        }
        return (lean, landed);
    }

    [Fact]
    public void testDraggingTheWindowOnlyMakesItWobble()
    {
        var tree = new TreeWobble(170);
        // Off at 1500 points a second and stopped dead: it rocks, but stays up.
        var r = run(ref tree, 4, velocity: t => t > 0.2 && t < 1 ? 1500 : 0);
        XCTAssertGreaterThan(r.maxLean, 0.05, "it rocks");
        XCTAssertLessThanOrEqual(r.maxLean, TreeWobble.maxWobble + 1e-9);
        XCTAssertTrue(tree.isStanding);
        XCTAssertEqual(tree.angle, 0, 0.01, "and settles upright");
    }

    [Fact]
    public void testAShakeThrowsItOffTheWindowAndItGetsUpWhereItLanded()
    {
        var tree = new TreeWobble(170);
        tree.shaken(new Double2(-900, 0), @base, 0);
        if (tree.state is not TreeWobble.State.Flying) { XCTFail($"not thrown off: {tree.state}"); return; }
        var fall = run(ref tree, 2);
        if (fall.landed is not { } landed) { XCTFail($"never came down: {tree.state}"); return; }
        XCTAssertEqual(landed.y, 0, "on the floor below, not the window");
        XCTAssertLessThan(landed.x, @base.x, "thrown the way the window went");
        if (tree.state is not TreeWobble.State.Lying) { XCTFail($"not lying where it fell: {tree.state}"); return; }
        XCTAssertEqual(tree.angle, -Math.PI / 2, 0.001, "on its side, top the way it was thrown");
        run(ref tree, TreeWobble.lieSeconds + 2, from: 2);
        XCTAssertTrue(tree.isStanding, "it gets up again there");
        XCTAssertEqual(tree.angle, 0, 0.05);
    }

    [Fact]
    public void testPickedUpItTrailsThePointerAndLetGoGentlyItLandsStanding()
    {
        var tree = new TreeWobble(170);
        XCTAssertTrue(tree.pickUp(@base));
        // Carried to the right: it leans back.
        for (int i = 1; i <= 30; i++) tree.carry(@base + new Double2(i * 10.0, 0), new Double2(600, 0), 1.0 / 60);
        XCTAssertLessThan(tree.angle, -0.1);
        XCTAssertEqual(tree.loosePosition, @base + new Double2(300, 0));
        tree.letGo(new Double2(40, -20));
        if (tree.state is not TreeWobble.State.Flying flying) { XCTFail($"not dropped: {tree.state}"); return; }
        XCTAssertFalse(flying.tumbling);
        var fall = run(ref tree, 1.5, floorY: 120);
        if (fall.landed is not { } landed) { XCTFail("never came down"); return; }
        XCTAssertEqual(landed.y, 120);
        XCTAssertEqual(landed.x, @base.x + 300, 30, "under where it was let go");
        XCTAssertTrue(tree.isStanding);
        run(ref tree, 3, from: 1.5);
        XCTAssertEqual(tree.angle, 0, 0.01);
    }

    [Fact]
    public void testFlungHardItTumblesAndStaysOnTheScreens()
    {
        var tree = new TreeWobble(170);
        tree.pickUp(@base);
        tree.letGo(new Double2(2400, 300));
        if (tree.state is not TreeWobble.State.Flying flying) { XCTFail("not thrown"); return; }
        XCTAssertTrue(flying.tumbling);
        XCTAssertLessThanOrEqual(flying.velocity.x, TreeWobble.maxThrow.x);
        var fall = run(ref tree, 2, bounds: R.closed(0.0, 400.0));
        if (fall.landed is not { } landed) { XCTFail("never came down"); return; }
        XCTAssertLessThanOrEqual(landed.x, 400, "it stays on the screens");
        if (tree.state is not TreeWobble.State.Lying) { XCTFail($"not lying: {tree.state}"); return; }
    }

    [Fact]
    public void testItsWindowGoingAwayDropsItUpright()
    {
        var tree = new TreeWobble(170);
        tree.drop(@base);
        XCTAssertFalse(tree.canPickUp, "not while it falls");
        var fall = run(ref tree, 1.5);
        XCTAssertEqual(fall.landed, new Double2(@base.x, 0));
        XCTAssertTrue(tree.isStanding);
        // A tree in the air or in a hand is not thrown by a shake.
        tree.pickUp(@base);
        tree.shaken(new Double2(900, 0), @base, 2);
        if (tree.state is not TreeWobble.State.Held) { XCTFail($"a shake took it from the hand: {tree.state}"); return; }
    }

    [Fact]
    public void testAShakeIsTwoQuickReversalsWhileDragging()
    {
        var shake = new ShakeDetector();
        // A steady drag is no shake.
        for (int i = 0; i < 30; i++) XCTAssertFalse(shake.observe(new Double2(600, 0), true, i / 30.0));
        XCTAssertFalse(shake.observe(new Double2(-600, 0), true, 1.05), "one reversal");
        XCTAssertTrue(shake.observe(new Double2(600, 0), true, 1.2), "the second");
        // Windows that move on their own (Spaces sliding) are never shaken.
        var other = new ShakeDetector();
        for (int i = 0; i < 10; i++)
        {
            XCTAssertFalse(other.observe(new Double2(i % 2 == 0 ? 2000 : -2000, 0), false, i / 10.0));
        }
    }
}
