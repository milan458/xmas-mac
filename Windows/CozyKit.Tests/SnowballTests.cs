// Twin of Tests/CozyKitTests/SnowballTests.swift
namespace CozyKit.Tests;

public class SnowballTests
{
    private readonly LandingSurface ground = new(id: -1, minX: 0, y: 0, cellWidth: 2, cellCount: 500, visible: [R.halfOpen(0, 500)]);
    private readonly LandingSurface window = new(id: 7, minX: 100, y: 400, cellWidth: 2, cellCount: 100, visible: [R.halfOpen(0, 100)]);

    private static Snowball.Support surface(int id) => Snowball.Support.surface(id);

    private void run(SnowballSystem system, double seconds, List<LandingSurface> surfaces, ref float collected,
                     Double2? pointer = null, Double2 pointerVelocity = default, float snow = 0)
    {
        float taken = 0;
        for (int i = 0; i < (int)(seconds * 60); i++)
        {
            system.step(1.0 / 60, surfaces, (_, _) => 0, pointer, pointerVelocity, -100,
                        (_, from, to) => { var area = snow * (to - from) * 2; taken += area; return area; });
        }
        collected += taken;
    }

    [Fact]
    public void testFallsAndLandsOnTheGround()
    {
        var system = new SnowballSystem();
        system.add(new Double2(50, 300), 10, 0);
        float collected = 0;
        run(system, 2, [ground], ref collected);
        XCTAssertEqual(system.balls[0].support, surface(-1));
        XCTAssertEqual(system.balls[0].bottom, -0.6, 0.2);
    }

    [Fact]
    public void testThePointerPassingOverABallLeavesItBe()
    {
        var system = new SnowballSystem();
        system.add(new Double2(280, 411), 10, 0);
        float collected = 0;
        run(system, 0.2, [ground, window], ref collected);
        var x = system.balls[0].position.x;
        // A quick sweep right through it: it only moves when it is picked up.
        run(system, 0.1, [ground, window], ref collected, pointer: new Double2(280, 411),
            pointerVelocity: new Double2(900, 0), snow: 3);
        XCTAssertEqual(system.balls[0].position.x, x, 0.01);
        XCTAssertEqual(system.balls[0].velocity.x, 0);
    }

    [Fact]
    public void testABallRollingOffAWindowBreaksWhereItLands()
    {
        var system = new SnowballSystem();
        var id = system.add(new Double2(280, 411), 10, 0);
        float collected = 0;
        run(system, 0.2, [ground, window], ref collected);
        system.bat(id, new Double2(300, 0));
        run(system, 0.5, [ground, window], ref collected, snow: 3);
        XCTAssertGreaterThan(collected, 0, "it picked up snow on the way");
        run(system, 2, [ground, window], ref collected);
        XCTAssertTrue(system.balls.Count == 0, "broken on landing");
        var broken = system.takeBroken();
        XCTAssertEqual(broken.Select(b => b.id), new[] { id });
        XCTAssertGreaterThan(broken[0].position.x, 300);
        XCTAssertLessThan(broken[0].bottom, 5, "on the ground");
        XCTAssertTrue(system.takeBroken().Count == 0, "reported once");
    }

    [Fact]
    public void testABallOnTheGroundDoesNotBreak()
    {
        var system = new SnowballSystem();
        var id = system.add(new Double2(50, 300), 10, 0);
        float collected = 0;
        run(system, 2, [ground], ref collected);
        system.bat(id, new Double2(200, 300));
        run(system, 2, [ground], ref collected);
        XCTAssertEqual(system.balls.Count, 1);
        XCTAssertTrue(system.takeBroken().Count == 0);
    }

    [Fact]
    public void testBreakingASnowmanTakesTheWholeStack()
    {
        var system = new SnowballSystem();
        var bottom = system.add(new Double2(200, 40), 30, 0);
        system.add(new Double2(200, 120), 22, 0.3f);
        system.add(new Double2(200, 200), 15, 0.6f);
        var other = system.add(new Double2(400, 40), 12, 0.9f);
        float collected = 0;
        run(system, 2, [ground], ref collected);
        XCTAssertEqual(system.snowmen.Count, 1);
        XCTAssertEqual(system.breakStack(bottom).Count, 3);
        XCTAssertEqual(system.balls.Select(b => b.id), new[] { other });
    }

    /// docs/CHANGE_PLAN.md, 2.4: a ball (or a snowman) on a window moves with the window when it is dragged.
    [Fact]
    public void testABallOnADraggedWindowMovesWithIt()
    {
        var system = new SnowballSystem();
        system.add(new Double2(150, 430), 12, 0);
        system.add(new Double2(150, 470), 9, 0.5f);
        float collected = 0;
        run(system, 1, [ground, window], ref collected);
        XCTAssertEqual(system.balls[0].support, surface(7));
        XCTAssertEqual(system.balls[1].support, Snowball.Support.ball(system.balls[0].id));
        var startX = system.balls[0].position.x;
        // Drag the window 300 points right and 150 up over half a second.
        var moved = window;
        for (int step = 1; step <= 30; step++)
        {
            moved.minX = window.minX + 10 * (double)step;
            moved.y = window.y + 5 * (double)step;
            run(system, 1.0 / 60, [ground, moved], ref collected);
        }
        XCTAssertEqual(system.balls[0].support, surface(7), "still on the window");
        XCTAssertEqual(system.balls[0].position.x, startX + 300, 0.5);
        XCTAssertEqual(system.balls[0].bottom, moved.y, 2);
        XCTAssertEqual(system.balls[1].position.x, system.balls[0].position.x, 0.01, "the stack comes too");
    }

    [Fact]
    public void testAShakeThrowsTheBallsOff()
    {
        var system = new SnowballSystem();
        system.add(new Double2(150, 430), 12, 0);
        system.add(new Double2(150, 470), 9, 0.5f);
        float collected = 0;
        run(system, 1, [ground, window], ref collected);
        system.knockOff(7, new Double2(2000, 0));
        XCTAssertNil(system.balls[0].support);
        // The window keeps the stack from landing back on it: it has moved away.
        var gone = window;
        gone.minX = 2000;
        run(system, 2, [ground, gone], ref collected);
        // Off a window, they break where they come down, the stack with them.
        XCTAssertTrue(system.balls.Count == 0);
        var broken = system.takeBroken();
        XCTAssertEqual(broken.Count, 2);
        XCTAssertGreaterThan(broken[0].position.x, 150, "thrown the way the window moved");
    }

    [Fact]
    public void testThreeStackedBallsMakeASnowman()
    {
        var system = new SnowballSystem();
        system.add(new Double2(200, 40), 34, 0);
        system.add(new Double2(203, 160), 25, 0.3f);
        system.add(new Double2(198, 260), 18, 0.6f);
        float collected = 0;
        run(system, 2, [ground], ref collected);
        XCTAssertEqual(system.snowmen.Count, 1);
        var top = system.balls[2];
        XCTAssertEqual(top.position.x, 200, 0.01);
        XCTAssertGreaterThan(top.position.y, system.balls[1].position.y);
    }

    [Fact]
    public void testThePloughBreaksUpASnowmanAndTakesEveryPiece()
    {
        var system = new SnowballSystem();
        system.add(new Double2(300, 40), 34, 0);
        system.add(new Double2(303, 160), 25, 0.3f);
        system.add(new Double2(298, 260), 18, 0.6f);
        float collected = 0;
        run(system, 2, [ground], ref collected);
        XCTAssertEqual(system.snowmen.Count, 1);

        // The blade sweeps right at the plough's speed; whatever it reaches is taken.
        var blade = 0.0;
        var taken = new List<Snowball>();
        for (int i = 0; i < 60 * 6; i++)
        {
            var next = blade + 170.0 / 60;
            var hit = system.plough(blade, next, 1, id => id < 0);
            if (taken.Count == 0 && hit.Count != 0)
            {
                // The first hit is the bottom ball alone: the rest topple, so it is no snowman any more.
                XCTAssertEqual(hit.Count, 1);
                XCTAssertEqual(hit[0].radius, 34, 1);
                XCTAssertTrue(system.snowmen.Count == 0);
                XCTAssertTrue(system.balls.All(b => b.support == null));
            }
            taken.AddRange(hit);
            blade = next;
            run(system, 1.0 / 60, [ground], ref collected);
        }
        XCTAssertEqual(taken.Count, 3);
        XCTAssertTrue(system.isEmpty);
    }

    [Fact]
    public void testASnowmanByTheFireMeltsHeadFirst()
    {
        var system = new SnowballSystem();
        system.add(new Double2(300, 40), 34, 0);
        system.add(new Double2(303, 160), 25, 0.3f);
        system.add(new Double2(298, 260), 18, 0.6f);
        system.add(new Double2(900, 40), 20, 0.9f);   // far from the fire
        float collected = 0;
        run(system, 2, [ground], ref collected);
        XCTAssertEqual(system.snowmen.Count, 1);
        var fire = new Double2(400.0, 30);
        var far = system.balls[3].id;

        var order = new List<double>();
        var seconds = 0.0;
        while (system.balls.Count > 1 && seconds < 600)
        {
            var gone = system.melt(fire, 50, 150, 0.35, 0.1);
            order.AddRange(gone.Select(b => b.radius));
            run(system, 0.1, [ground], ref collected);
            seconds += 0.1;
            if (gone.Count != 0 && system.balls.Count > 1)
            {
                // What was above a melted ball drops and lands on what is left.
                run(system, 1, [ground], ref collected);
                XCTAssertTrue(system.balls.All(b => b.support != null));
            }
        }
        XCTAssertEqual(order.Count, 3, "the snowman melts away entirely");
        XCTAssertGreaterThan(seconds, 40, "slowly, not at once");
        // The ball far from the fire is untouched.
        XCTAssertEqual(system.balls.Select(b => b.id), new[] { far });
        XCTAssertEqual(system.balls[0].radius, 20, 0.001);
    }

    [Fact]
    public void testACarriedBallDoesNotMelt()
    {
        var system = new SnowballSystem();
        system.add(new Double2(400, 40), 10, 0);
        XCTAssertTrue(system.grab(new Double2(400, 40)));
        XCTAssertTrue(system.melt(new Double2(400, 30), 50, 150, 100, 1).Count == 0);
        XCTAssertEqual(system.balls[0].radius, 10);
    }

    [Fact]
    public void testThePloughLeavesBallsOnWindowsAlone()
    {
        var system = new SnowballSystem();
        system.add(new Double2(150, 440), 20, 0);
        float collected = 0;
        run(system, 2, [ground, window], ref collected);
        XCTAssertEqual(system.balls.FirstOrDefault().support, surface(7));
        XCTAssertTrue(system.plough(0, 1000, 1, id => id < 0).Count == 0);
        XCTAssertEqual(system.balls.Count, 1);
    }

    [Fact]
    public void testBallsFallingOffTheScreenAreRemoved()
    {
        var system = new SnowballSystem();
        system.add(new Double2(5000, 300), 10, 0);
        float collected = 0;
        run(system, 2, [ground], ref collected);
        XCTAssertTrue(system.isEmpty);
    }

    // MARK: Picking up and stacking

    /// Steps with the pointer moving in a straight line from `from` to `to`.
    private void drag(SnowballSystem system, Double2 from, Double2 to, double seconds,
                      List<LandingSurface> surfaces, ref float collected, float snow = 0)
    {
        var frames = (int)(seconds * 60);
        float taken = 0;
        for (int frame = 1; frame <= frames; frame++)
        {
            var t = (double)frame / frames;
            var pointer = from + (to - from) * t;
            system.step(1.0 / 60, surfaces, (_, _) => 0, pointer, (to - from) / seconds, -100,
                        (_, a, b) => { var area = snow * (b - a) * 2; taken += area; return area; });
        }
        collected += taken;
    }

    private int settledBall(SnowballSystem system, double x, double radius)
    {
        var id = system.add(new Double2(x, radius + 40), radius, 0);
        float collected = 0;
        run(system, 1, [ground], ref collected);
        return id;
    }

    private Snowball ball(SnowballSystem system, int id) => system.balls.First(b => b.id == id);

    [Fact]
    public void testAPickedUpBallFollowsThePointer()
    {
        var system = new SnowballSystem();
        var id = settledBall(system, 100, 12);
        var start = ball(system, id).position;
        XCTAssertEqual(system.ball(start + new Double2(5, 5)), id);
        XCTAssertNil(system.ball(start + new Double2(40, 0)));
        XCTAssertTrue(system.grab(start + new Double2(3, 2)));
        XCTAssertEqual(system.heldID, id);
        float collected = 0;
        drag(system, start + new Double2(3, 2), new Double2(303, 202), 0.5, [ground], ref collected);
        run(system, 0.3, [ground], ref collected, pointer: new Double2(303, 202));
        XCTAssertEqual(ball(system, id).position.x, 300, 1);
        XCTAssertEqual(ball(system, id).position.y, 200, 1);
        XCTAssertEqual(ball(system, id).support, Snowball.Support.held);
        // Let go in the air: it falls to the ground.
        XCTAssertNil(system.release());
        XCTAssertNil(system.heldID);
        run(system, 1.5, [ground], ref collected);
        XCTAssertEqual(ball(system, id).support, surface(-1));
    }

    [Fact]
    public void testPutDownOnAnotherBallItStaysOnTop()
    {
        var system = new SnowballSystem();
        var @base = settledBall(system, 100, 30);
        var small = settledBall(system, 300, 20);
        var grabAt = ball(system, small).position;
        XCTAssertTrue(system.grab(grabAt));
        float collected = 0;
        // Over the big ball, a little off its middle and overlapping it.
        var over = new Double2(108.0, ball(system, @base).top + 12);
        drag(system, grabAt, over, 0.5, [ground], ref collected);
        run(system, 0.4, [ground], ref collected, pointer: over);
        XCTAssertEqual(system.dropTarget(small), @base);
        XCTAssertEqual(system.release(), @base);
        run(system, 0.5, [ground], ref collected);
        XCTAssertEqual(ball(system, small).support, Snowball.Support.ball(@base));
        XCTAssertEqual(ball(system, small).position.x, ball(system, @base).position.x, 0.01);
    }

    [Fact]
    public void testThreeStackedByHandMakeASnowmanThatCanBeCarried()
    {
        var system = new SnowballSystem();
        var bottom = settledBall(system, 100, 32);
        var middle = settledBall(system, 250, 24);
        var head = settledBall(system, 400, 16);
        float collected = 0;
        foreach (var (id, @base) in new[] { (middle, bottom), (head, middle) })
        {
            var from = ball(system, id).position;
            XCTAssertTrue(system.grab(from));
            // Let go well above it: it drops straight down onto it.
            var above = new Double2(ball(system, @base).position.x + 10, ball(system, @base).top + 120);
            drag(system, from, above, 0.4, [ground], ref collected);
            run(system, 0.4, [ground], ref collected, pointer: above);
            XCTAssertEqual(system.release(), @base);
            run(system, 1, [ground], ref collected);
        }
        XCTAssertEqual(system.snowmen, new[] { new[] { bottom, middle, head } });
        // Nothing more goes on its head.
        var extra = settledBall(system, 600, 10);
        XCTAssertTrue(system.grab(ball(system, extra).position));
        var overHead = new Double2(ball(system, head).position.x, ball(system, head).top + 30);
        drag(system, ball(system, extra).position, overHead, 0.4, [ground], ref collected);
        run(system, 0.4, [ground], ref collected, pointer: overHead);
        XCTAssertNil(system.dropTarget(extra));
        system.release();
        run(system, 1.5, [ground], ref collected);
        XCTAssertNotEqual(ball(system, extra).support, Snowball.Support.ball(head));

        // Carried by its bottom ball, it stays a snowman, and lands as one.
        var at = ball(system, bottom).position;
        XCTAssertTrue(system.grab(at));
        drag(system, at, new Double2(700, 250), 1, [ground], ref collected);
        run(system, 0.4, [ground], ref collected, pointer: new Double2(700, 250));
        XCTAssertEqual(system.snowmen, new[] { new[] { bottom, middle, head } });
        XCTAssertGreaterThan(ball(system, head).position.y, 300);
        XCTAssertNil(system.release());
        run(system, 2, [ground], ref collected);
        XCTAssertEqual(ball(system, bottom).support, surface(-1));
        XCTAssertEqual(system.snowmen, new[] { new[] { bottom, middle, head } });
    }

    [Fact]
    public void testABigBallDoesNotStayOnASmallOne()
    {
        var system = new SnowballSystem();
        var small = settledBall(system, 100, 12);
        var big = settledBall(system, 300, 30);
        XCTAssertTrue(system.grab(ball(system, big).position));
        var above = new Double2(100.0, 150);
        float collected = 0;
        drag(system, ball(system, big).position, above, 0.4, [ground], ref collected);
        run(system, 0.4, [ground], ref collected, pointer: above);
        XCTAssertNil(system.dropTarget(big));
        XCTAssertNil(system.release());
        run(system, 2, [ground], ref collected);
        XCTAssertEqual(ball(system, big).support, surface(-1));
        XCTAssertEqual(ball(system, small).support, surface(-1));
        XCTAssertTrue(system.snowmen.Count == 0);
    }

    [Fact]
    public void testAFlickThrowsTheBallInsteadOfPuttingItDown()
    {
        var system = new SnowballSystem();
        var @base = settledBall(system, 100, 30);
        var other = settledBall(system, 300, 15);
        var from = ball(system, other).position;
        XCTAssertTrue(system.grab(from));
        float collected = 0;
        // A fast move that ends over the big ball.
        drag(system, from, new Double2(100, 140), 0.12, [ground], ref collected);
        XCTAssertGreaterThan(Math.Abs(ball(system, other).velocity.x), SnowballSystem.placeSpeed);
        XCTAssertNil(system.release());
        XCTAssertLessThan(ball(system, other).velocity.x, 0);
        _ = @base;
    }

    [Fact]
    public void testCarriedAlongTheDriftItRollsUpSnow()
    {
        var system = new SnowballSystem();
        var id = settledBall(system, 100, 10);
        XCTAssertTrue(system.grab(ball(system, id).position));
        float collected = 0;
        // Pressed down into the snow and moved along it.
        drag(system, new Double2(100, -20), new Double2(600, -20), 1.5, [ground], ref collected, snow: 3);
        XCTAssertGreaterThan(collected, 0);
        XCTAssertGreaterThan(ball(system, id).radius, 14);
        XCTAssertEqual(ball(system, id).bottom, -ball(system, id).radius * 0.06, 0.01);
        XCTAssertNotEqual(ball(system, id).roll, 0);
    }

    [Fact]
    public void testASlowPointerStopsOnABallWithoutPushingIt()
    {
        var system = new SnowballSystem();
        var id = settledBall(system, 100, 12);
        float collected = 0;
        run(system, 0.2, [ground], ref collected, pointer: new Double2(92, 11), pointerVelocity: new Double2(100, 0));
        XCTAssertEqual(ball(system, id).velocity.x, 0);
        XCTAssertEqual(ball(system, id).position.x, 100, 0.01);
    }

    [Fact]
    public void testClearingLetsGo()
    {
        var system = new SnowballSystem();
        var id = settledBall(system, 100, 12);
        XCTAssertTrue(system.grab(ball(system, id).position));
        system.removeAll();
        XCTAssertNil(system.heldID);
        XCTAssertFalse(system.grab(new Double2(100, 12)));
    }

    [Fact]
    public void testTheFoxHoldsABallThenKicksItOff()
    {
        var system = new SnowballSystem();
        var id = system.add(new Double2(50, 300), 12, 0);
        float collected = 0;
        run(system, 1, [ground], ref collected);
        // Held in his paws it stays put, off the ground, however long he holds it.
        for (int i = 0; i < 60; i++)
        {
            system.cradle(id, new Double2(60, 40));
            system.step(1.0 / 60, [ground], (_, _) => 0, null, Double2.zero, -100, (_, _, _) => 0);
        }
        XCTAssertEqual(system.balls[0].support, Snowball.Support.fox);
        XCTAssertEqual(system.balls[0].position.y, 40, 0.01);
        // Kicked off, it flies up and comes down on the ground.
        system.bat(id, new Double2(150, 400));
        XCTAssertNil(system.balls[0].support);
        run(system, 0.2, [ground], ref collected);
        XCTAssertGreaterThan(system.balls[0].position.y, 40);
        run(system, 2, [ground], ref collected);
        XCTAssertEqual(system.balls[0].support, surface(-1));
    }

    [Fact]
    public void testABallTheFoxStopsHoldingFalls()
    {
        var system = new SnowballSystem();
        var id = system.add(new Double2(50, 12), 12, 0);
        system.cradle(id, new Double2(50, 60));
        float collected = 0;
        run(system, 1.5, [ground], ref collected);
        XCTAssertEqual(system.balls[0].support, surface(-1));
        // Picked up with the pointer, he can't take it.
        XCTAssertTrue(system.grab(system.balls[0].position));
        system.cradle(id, new Double2(50, 60));
        XCTAssertEqual(system.balls[0].support, Snowball.Support.held);
    }
}
