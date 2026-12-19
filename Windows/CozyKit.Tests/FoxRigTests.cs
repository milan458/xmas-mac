// Twin of the fox rig classes in Tests/CozyKitTests/CompanionTests.swift

namespace CozyKit.Tests;

public class FoxRigTests
{
    [Fact]
    public void testLegsAtRestKeepTheirDrawnAngles()
    {
        var body = FoxRig.body(new FoxPose());
        foreach (var leg in FoxRig.legs)
        {
            var s = FoxRig.solve(leg, new FoxPose(), body);
            XCTAssertEqual(s.upper, 0, accuracy: 0.002f);
            XCTAssertEqual(s.lower, 0, accuracy: 0.002f);
            XCTAssertEqual(s.paw, 0f);
        }
    }

    [Fact]
    public void testRestPoseIsTheDrawing()
    {
        var p = new FoxPose();
        p.breathe = 0;
        var quads = FoxRig.quads(p);
        // Nothing turns, and the body sits where it was drawn.
        XCTAssertTrue(quads.All(q => MathF.Abs(q.rotation) < 0.0001f));
        var body = quads.First(q => q.atlas == FoxRigData.body.atlas);
        var size = new Float2(FoxRigData.body.atlas.z, FoxRigData.body.atlas.w);
        var drawn = FoxRigData.body.at - FoxRigData.origin + size / 2;
        XCTAssertEqual(body.center.x, drawn.x, accuracy: 0.01f);
        XCTAssertEqual(body.center.y, drawn.y, accuracy: 0.01f);
        // Each leg's slices tile its picture: no rows missing, none twice.
        foreach (var leg in FoxRigData.legs)
        {
            var rows = quads.Where(q => q.atlas.x == leg.piece.atlas.x && q.atlas.w >= 1).Select(q => q.atlas.w).Aggregate(0f, (a, b) => a + b);
            XCTAssertEqual(rows, leg.piece.atlas.w, accuracy: 0.01f);
        }
        // The paws stand on the ground.
        for (var i = 0; i < FoxRig.legs.Count; i++)
            XCTAssertLessThan(FoxRig.restAnkle(i).y, 0f);
    }

    [Fact]
    public void testPlantedPawsDoNotSlide()
    {
        var puppet = new FoxPuppet();
        var drive = new FoxPuppet.Drive();
        drive.speed = 20;
        float walked = 0;
        const float dt = 1.0f / 120;
        for (var i = 0; i < FoxRig.legs.Count; i++)
        {
            float? planted = null;
            float lastPhi = -1;
            for (var n = 0; n < 480; n++)
            {
                puppet.step(dt: dt, drive: drive);
                walked += drive.speed * dt;
                var p = puppet.pose;
                var leg = FoxRig.legs[i];
                var phi = (p.phase + leg.data.gait) % 1;
                var ground = walked + FoxRig.gait(leg, p).offset.x;
                if (phi < FoxRig.stance && phi > lastPhi)
                {
                    if (planted is { } pl) XCTAssertEqual(ground, pl, accuracy: 0.05f); else planted = ground;
                }
                else
                {
                    planted = null;
                }
                lastPhi = phi;
            }
        }
    }

    [Fact]
    public void testPuppetSwapsIntoAndOutOfAWholePose()
    {
        var puppet = new FoxPuppet();
        var drive = new FoxPuppet.Drive();
        drive.whole = FoxWholePose.sit;
        var t = 0.0;
        while (puppet.pose.whole != FoxWholePose.sit && t < 1) { puppet.step(dt: 0.01, drive: drive); t += 0.01; }
        XCTAssertEqual(t, 0.11, accuracy: 0.03);
        XCTAssertFalse(puppet.isUp);
        for (var n = 0; n < 30; n++) puppet.step(dt: 0.01, drive: drive);
        XCTAssertEqual(puppet.pose.squash, 0, accuracy: 0.001f);
        drive.whole = null;
        t = 0;
        while (!puppet.isUp && t < 1) { puppet.step(dt: 0.01, drive: drive); t += 0.01; }
        XCTAssertEqual(t, 0.2, accuracy: 0.03);
        XCTAssertNil(puppet.pose.whole);
    }

    [Fact]
    public void testTailStaysInOnePieceWhenFlung()
    {
        var puppet = new FoxPuppet();
        var drive = new FoxPuppet.Drive();
        drive.acceleration = new Float2(-40000, 30000);
        for (var n = 0; n < 120; n++)
        {
            puppet.step(dt: 1.0 / 60, drive: drive);
            XCTAssertTrue(puppet.tail.All(v => MathF.Abs(v) <= 0.22f));
        }
    }
}

public class FoxSkinTests
{
    [Fact]
    public void testEachCoatHasOneMoreTail()
    {
        XCTAssertEqual(FoxSkin.allCases.Select(s => s.tails), Enumerable.Range(1, 9));
        XCTAssertEqual(FoxSkin.ember.atlas, "fox_atlas");
        XCTAssertEqual(FoxSkin.frost.atlas, "fox_atlas_frost");
        for (var n = 1; n <= 9; n++) XCTAssertEqual(FoxRig.tailFan(n).Count, n);
    }

    [Fact]
    public void testTurningRoundEndsMirroredAndNeverGoesFlat()
    {
        var still = FoxRig.quads(new FoxPose());
        // Swift's stride(from: 0.05, through: 0.95, by: 0.05) on Float: each value is start + i * step.
        for (var i = 0; ; i++)
        {
            var u = 0.05f + i * 0.05f;
            if (u > 0.95f) break;
            var p = new FoxPose();
            p.turn = u;
            var q = FoxRig.quads(p);
            if (MathF.Abs(u - 0.5f) < FoxRig.frontHalf)
            {
                // Halfway round he faces you: the front picture, never a squeezed side view.
                XCTAssertEqual(q.Count, 1, $"at {u}");
                XCTAssertGreaterThan(MathF.Abs(q[0].size.x), FoxRigData.front.piece.atlas.z * 0.79f, $"at {u}");
                continue;
            }
            // The body keeps some width all the way round.
            var body = q.First(x => x.part == FoxPart.body);
            XCTAssertGreaterThan(MathF.Abs(body.size.x), FoxRigData.body.atlas.z * 0.45f, $"at {u}");
        }
        var p1 = new FoxPose();
        p1.turn = 1;
        var done = FoxRig.quads(p1);
        foreach (var (a, b) in still.Zip(done))
        {
            XCTAssertEqual(b.center.x, -a.center.x, accuracy: 0.01f);
            XCTAssertEqual(b.size.x, -a.size.x, accuracy: 0.01f);
        }
    }

    [Fact]
    public void testOnHisBackHisBackIsInTheSnowAndHisLegsAreUp()
    {
        var p = new FoxPose();
        p.belly = 2;
        var q = FoxRig.quads(p);
        var body = q.First(x => x.part == FoxPart.body);
        XCTAssertEqual(body.atlas, FoxRigData.backBody.atlas);
        XCTAssertEqual(body.center.y + body.size.y / 2,
                       (FoxRigData.backBody.atlas.w - FoxRigData.backBodyBottom) * FoxRig.backScale, accuracy: 0.5f);
        // His hind legs are up above his belly, paddling; the head and tail are not under the snow.
        foreach (var part in new[] { FoxPart.nearLeg, FoxPart.farLeg })
        {
            var leg = q.First(x => x.part == part);
            XCTAssertLessThan(leg.center.y, body.center.y - body.size.y / 2 + 20, $"{part}");
        }
        foreach (var part in new[] { FoxPart.head, FoxPart.tail })
            XCTAssertLessThanOrEqual(q.Where(x => x.part == part).Select(FoxRig.bottom).Max(), 8f, $"{part}");
        p.pedal = 1.5f;
        var kicked = FoxRig.quads(p);
        XCTAssertNotEqual(kicked.First(x => x.part == FoxPart.nearLeg).rotation, q.First(x => x.part == FoxPart.nearLeg).rotation);
    }

    [Fact]
    public void testRollsOverThroughHisSideAndHalfOverWithASquashAtEachChange()
    {
        List<FoxQuad> drawn(float b)
        {
            var p = new FoxPose();
            p.belly = b;
            return FoxRig.quads(p);
        }
        XCTAssertEqual(drawn(1).Select(q => q.atlas), new[] { FoxRigData.side.piece.atlas });
        XCTAssertEqual(drawn(1.5f).Select(q => q.atlas), new[] { FoxRigData.over.piece.atlas });
        XCTAssertTrue(drawn(0.3f).Any(q => q.atlas == FoxRigData.body.atlas));
        // Resting on his side, his side picture lies on the ground at its full height.
        var side = drawn(1)[0];
        XCTAssertEqual(FoxRig.bottom(side), FoxRigData.side.piece.atlas.w - FoxRigData.side.bottom, accuracy: 0.5f);
        XCTAssertEqual(side.size.y, FoxRigData.side.piece.atlas.w, accuracy: 0.01f);
        foreach (var swap in FoxRig.rollSwaps)
        {
            XCTAssertEqual(FoxRig.rollSquash(swap), 1, accuracy: 0.001f);
            XCTAssertLessThan(drawn(swap + 0.001f).Select(q => MathF.Abs(q.size.y)).Max(),
                              drawn(swap + 0.2f).Select(q => MathF.Abs(q.size.y)).Max());
        }
        foreach (var rest in new float[] { 0, 1, 2 }) XCTAssertEqual(FoxRig.rollSquash(rest), 0f);
    }

    [Fact]
    public void testKickingTheHuggedBallHisHindLegsComeUpToIt()
    {
        var chest = FoxRig.backChest;
        var p = new FoxPose();
        p.belly = 2;
        // A hugged ball rests on his tummy, above his belly.
        var body = FoxRig.quads(p).First(x => x.part == FoxPart.body);
        XCTAssertLessThan(chest.y, body.center.y);
        var ball = chest - new Float2(0, 40);
        // The paw end of a leg: the bottom of the piece, turned.
        Float2 paw(FoxQuad q) => q.center + new Float2(-MathF.Sin(q.rotation), MathF.Cos(q.rotation)) * (MathF.Abs(q.size.y) / 2);
        float reach(float kick, FoxPart part)
        {
            float total = 0;
            for (var k = 0; k < 12; k++)
            {
                p.kick = kick;
                p.pedal = k / 12f * 2 * MathF.PI;
                var d = paw(FoxRig.quads(p).First(x => x.part == part)) - ball;
                total += MathF.Sqrt(d.x * d.x + d.y * d.y);
            }
            return total / 12;
        }
        // Kicking, his hind paws keep closer to the ball than when he just paddles.
        foreach (var part in new[] { FoxPart.nearLeg, FoxPart.farLeg })
            XCTAssertLessThan(reach(1, part), reach(0, part), $"{part}");
    }

    [Fact]
    public void testExtraTailsAreDrawnStandingSittingAndAsleep()
    {
        FoxPose one = new(), nine = new();
        nine.tails = 9;
        XCTAssertGreaterThan(FoxRig.quads(nine).Count, FoxRig.quads(one).Count);
        one.whole = FoxWholePose.sit; nine.whole = FoxWholePose.sit;
        XCTAssertEqual(FoxRig.quads(nine).Count, FoxRig.quads(one).Count + 8);
        one.whole = FoxWholePose.sleep; nine.whole = FoxWholePose.sleep;
        XCTAssertEqual(FoxRig.quads(nine).Count, FoxRig.quads(one).Count + 8);
    }
}
