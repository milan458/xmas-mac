// Twin of Tests/CozyKitTests/OrnamentTests.swift
namespace CozyKit.Tests;

public class OrnamentTests
{
    [Fact]
    public void testTheTreeShapeCoversTheBranchesOnly()
    {
        XCTAssertTrue(TreeShape.covers(new Double2(0.5, 0.5)));
        XCTAssertTrue(TreeShape.covers(new Double2(0.2, 0.3)));
        XCTAssertFalse(TreeShape.covers(new Double2(0.05, 0.85)), "beside the narrow top");
        XCTAssertFalse(TreeShape.covers(new Double2(0.5, 0.1)), "the trunk and stand");
    }

    [Fact]
    public void testOpeningTheBoxPutsOutOneOfEachOnce()
    {
        var box = new OrnamentBox();
        XCTAssertEqual(box.openBox(new Double2(100, 50), 40), Ornament.Kind.allCases.Count);
        XCTAssertEqual(box.openBox(new Double2(100, 50), 40), 0);
        XCTAssertEqual(box.ornaments.Select(o => o.kind).ToHashSet().Count, Ornament.Kind.allCases.Count);
    }

    [Fact]
    public void testDroppedOnTheBranchesItHangsOnTheTreeOtherwiseItStaysPut()
    {
        var box = new OrnamentBox();
        box.openBox(new Double2(0, 0), 40);
        var bauble = box.ornaments.First(o => o.kind == Ornament.Kind.baubleRed).id;
        box.drop(bauble, new Double2(400, 300), new Double2(0.45, 0.5));
        XCTAssertEqual(box.ornament(bauble)?.onTree, true);
        XCTAssertEqual(box.ornament(bauble)?.hook, new Double2(0.45, 0.5));
        box.drop(bauble, new Double2(900, 700), new Double2(1.4, 0.5));
        XCTAssertEqual(box.ornament(bauble)?.onTree, false);
        XCTAssertEqual(box.ornament(bauble)?.hook, new Double2(900, 700));
        box.drop(bauble, new Double2(10, 10), null);
        XCTAssertEqual(box.ornament(bauble)?.hook, new Double2(10, 10), "no tree out");
    }

    [Fact]
    public void testTheStarSnapsToTheTip()
    {
        var box = new OrnamentBox();
        box.openBox(new Double2(0, 0), 40);
        var star = box.ornaments.First(o => o.kind == Ornament.Kind.star).id;
        box.drop(star, Double2.zero, new Double2(0.55, 0.9));
        XCTAssertEqual(box.ornament(star)?.hook, TreeShape.tip);
        XCTAssertEqual(box.ornament(star)?.onTree, true);
    }

    [Fact]
    public void testDecoratingHangsEverythingOnTheBranchesAndItSurvivesSaving()
    {
        var box = new OrnamentBox();
        var rng = new SplitMix64(3);
        box.decorateTree(ref rng);
        XCTAssertEqual(box.ornaments.Count, Ornament.Kind.allCases.Count);
        XCTAssertTrue(box.ornaments.All(o => o.onTree));
        foreach (var o in box.ornaments.Where(o => !o.isTopper)) XCTAssertTrue(TreeShape.covers(o.hook), $"{o.kind} at {o.hook}");
        var back = OrnamentBox.decode(box.encoded);
        XCTAssertEqual(back?.ornaments.Select(o => o.hook).ToList(), box.ornaments.Select(o => o.hook).ToList());
    }

    [Fact]
    public void testASwingDiesDown()
    {
        var box = new OrnamentBox();
        box.openBox(Double2.zero, 40);
        var id = box.ornaments[0].id;
        box.carry(id, new Double2(50, 50), new Double2(800, 0));
        for (int i = 0; i < 30; i++) box.step(1.0 / 60, 0);
        XCTAssertGreaterThan(Math.Abs(box.ornament(id)!.Value.swing), 0.01);
        for (int i = 0; i < 600; i++) box.step(1.0 / 60, 0);
        XCTAssertLessThan(Math.Abs(box.ornament(id)!.Value.swing), 0.01);
    }

    [Fact]
    public void testTheToolbarAddsAsManyAsYouLikeUpToTheLimit()
    {
        var box = new OrnamentBox();
        var first = box.add(Ornament.Kind.bell, new Double2(10, 10));
        var second = box.add(Ornament.Kind.bell, new Double2(20, 10));
        XCTAssertNotEqual(first, second);
        XCTAssertEqual(box.ornaments.Where(o => o.kind == Ornament.Kind.bell).Count(), 2, "the same kind twice");
        for (int i = 0; i < OrnamentBox.limit; i++) box.add(Ornament.Kind.heart, new Double2(i, 0));
        XCTAssertEqual(box.ornaments.Count, OrnamentBox.limit);
        XCTAssertNil(box.ornament(first), "the oldest goes first");
        var last = box.ornaments[^1].id;
        box.remove(last);
        XCTAssertNil(box.ornament(last));
        var reloaded = OrnamentBox.decode(box.encoded)!;
        var before = reloaded.ornaments.Select(o => o.id).ToHashSet();
        XCTAssertFalse(before.Contains(reloaded.add(Ornament.Kind.star, Double2.zero)), "a new id after a reload");
    }

    // Not in the Swift: the saved JSON keeps the Mac's keys and raw values.
    [Fact]
    public void testTheSavedFormMatchesTheMac()
    {
        var box = new OrnamentBox();
        box.add(Ornament.Kind.baubleRed, new Double2(1.5, 2));
        XCTAssertEqual(System.Text.Encoding.UTF8.GetString(box.encoded), "[{\"id\":1,\"kind\":\"bauble_red\",\"onTree\":false,\"hook\":[1.5,2]}]");
        XCTAssertNil(OrnamentBox.decode(System.Text.Encoding.UTF8.GetBytes("[{\"id\":1,\"kind\":\"nope\",\"onTree\":false,\"hook\":[1,2]}]")));
        XCTAssertNil(OrnamentBox.decode(System.Text.Encoding.UTF8.GetBytes("not json")));
    }
}
