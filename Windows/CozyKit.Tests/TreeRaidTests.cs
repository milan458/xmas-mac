// Twin of Tests/CozyKitTests/TreeRaidTests.swift
namespace CozyKit.Tests;

public class TreeRaidTests
{
    [Fact]
    public void testTheYetiMissesThenBreaksEachSnowmanThenFellsTheTreeOnTheThirdSwingAndVanishes()
    {
        var yeti = new YetiRaid(-100);
        var snowmen = new List<(int id, double x)> { (1, 400), (7, 900) };
        var events = new List<(double, YetiRaid.Event)>();
        var t = 0.0;
        var felledEvent = new YetiRaid.Event.Chop(3, true);
        while (t < 120 && !yeti.isGone)
        {
            t += 1.0 / 30;
            double? treeX = events.Any(e => e.Item2 == felledEvent) ? null : 1200;
            foreach (var e in yeti.step(1.0 / 30, t, snowmen, treeX))
            {
                events.Add((t, e));
                if (e is YetiRaid.Event.ThrowAt { hits: true } hit) snowmen.RemoveAll(s => s.id == hit.snowman);
            }
        }
        var order = events.Select(e => e.Item2).ToList();
        XCTAssertEqual(order, new List<YetiRaid.Event> {
            new YetiRaid.Event.ThrowAt(1, false), new YetiRaid.Event.ThrowAt(1, true),
            new YetiRaid.Event.ThrowAt(7, false), new YetiRaid.Event.ThrowAt(7, true),
            new YetiRaid.Event.Chop(1, false), new YetiRaid.Event.Chop(2, false),
            new YetiRaid.Event.Chop(3, true), YetiRaid.Event.vanish });
        var felled = events.First(e => e.Item2 == felledEvent).Item1;
        var gone = events[^1].Item1;
        XCTAssertTrue(R.closed(1.0, 2.0).contains(gone - felled), $"vanishes 1 to 2 seconds after: {gone - felled}");
        XCTAssertEqual(Math.Abs(yeti.x - 1200), YetiRaid.chopReach, 3, "chopping beside the tree");
    }

    [Fact]
    public void testAfterFellingTheTreeTheYetiPicksUpTheLootAndRunsOff()
    {
        var yeti = new YetiRaid(300, screenMinX: 0, screenMaxX: 1400);
        var loot = new List<(int id, double x)> { (4, 340), (9, 420), (0, 200) };
        double? treeX = 380;
        var picked = new List<int>();
        bool escaped = false;
        double t = 0.0;
        while (t < 60 && !yeti.isGone)
        {
            t += 1.0 / 30;
            foreach (var e in yeti.step(1.0 / 30, t, [], treeX, treeX == null ? loot : []))
            {
                switch (e)
                {
                    case YetiRaid.Event.Chop { fells: true }: treeX = null; break;
                    case YetiRaid.Event.PickUp p:
                        picked.Add(p.id);
                        loot.RemoveAll(l => l.id == p.id);
                        break;
                    case YetiRaid.Event.Escaped: escaped = true; break;
                    case YetiRaid.Event.Vanish: XCTFail("runs off with the loot instead"); break;
                    default: break;
                }
            }
        }
        XCTAssertEqual(picked.ToHashSet(), new HashSet<int> { 4, 9, 0 });
        XCTAssertEqual(yeti.carried, 3);
        XCTAssertTrue(escaped);
        XCTAssertLessThan(yeti.x, 0, "off the nearer edge");
    }

    [Fact]
    public void testWithNothingToSpoilTheYetiJustGoes()
    {
        var yeti = new YetiRaid(0);
        var vanished = false;
        for (int i = 1; i <= 90; i++)
        {
            if (yeti.step(1.0 / 30, i / 30.0, [], null).SequenceEqual([YetiRaid.Event.vanish])) vanished = true;
        }
        XCTAssertTrue(vanished);
    }

    [Fact]
    public void testTheThiefGrabsTheTreeIsPeltedDropsItAndRunsOff()
    {
        var thief = new ThiefRaid(0, screenMinX: 0, screenMaxX: 1400);
        var treeX = 500.0;
        double t = 0.0;
        double? grabbedAt = null;
        while (t < 30 && grabbedAt == null)
        {
            t += 1.0 / 30;
            if (thief.step(1.0 / 30, t, treeX).SequenceEqual([ThiefRaid.Event.grabbed])) grabbedAt = t;
        }
        XCTAssertNotNil(grabbedAt);
        XCTAssertTrue(thief.hasTree);
        XCTAssertEqual(thief.facing, -1, "makes off the way he came");
        for (int i = 0; i < 20; i++) thief.step(1.0 / 30, t, treeX);
        XCTAssertLessThan(thief.x, treeX - ThiefRaid.reach, "carrying it away");
        XCTAssertEqual(thief.hit(), new List<ThiefRaid.Event>());
        XCTAssertEqual(thief.hit(), new List<ThiefRaid.Event> { ThiefRaid.Event.droppedTree });
        XCTAssertFalse(thief.hasTree);
        var gone = false;
        for (int i = 0; i < 300; i++)
        {
            if (thief.step(1.0 / 30, t, treeX).SequenceEqual([ThiefRaid.Event.gone])) gone = true;
        }
        XCTAssertTrue(gone, "ran off the screen");
        XCTAssertEqual(thief.hit(), new List<ThiefRaid.Event>(), "no more hits once he is running");
    }

    [Fact]
    public void testTheSpeedSliderMakesThemQuicker()
    {
        var slow = new ThiefRaid(0, screenMinX: 0, screenMaxX: 1400);
        var quick = slow;
        quick.speed = 2;
        _ = slow.step(0.5, 0.5, 900);
        _ = quick.step(0.5, 0.5, 900);
        XCTAssertEqual(quick.x, slow.x * 2, 0.001);
        XCTAssertEqual(quick.currentSpeed, ThiefRaid.sneakSpeed * 2);
        var yeti = new YetiRaid(0);
        yeti.speed = 1.5;
        _ = yeti.step(1, 1, [], 1000);
        XCTAssertEqual(yeti.x, YetiRaid.walkSpeed * 1.5, 0.001);
    }
}
