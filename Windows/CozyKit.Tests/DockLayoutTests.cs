// Twin of Tests/CozyKitTests/DockLayoutTests.swift
namespace CozyKit.Tests;

public class DockLayoutTests
{
    /// Ten pinned apps (one of them Safari), Downloads, Finder and Safari open, plus Xcode and Notes
    /// open but not pinned; recent apps Xcode, Pages, Maps, Keynote.
    private readonly DockLayout.Contents contents = new(
        pinned: new string?[] { "com.apple.Safari" }.Concat(Enumerable.Range(1, 8).Select(i => (string?)$"app.{i}")).Append(null),
        stacks: 1,
        running: ["com.apple.finder", "com.apple.Safari", "com.apple.dt.Xcode", "com.apple.Notes", "com.apple.Notes"],
        recent: ["com.apple.dt.Xcode", "com.apple.Safari", "com.apple.iWork.Pages", "com.apple.Maps", "com.apple.Keynote"]);

    [Fact]
    public void testSlotsFollowTheDocksSections()
    {
        var slots = DockLayout.slots(contents);
        // Finder and the ten pinned items.
        XCTAssertEqual(slots.apps, 11.0);
        // Xcode and Notes (open), and the first three recent apps that are not pinned: Xcode again, Pages
        // and Maps (Safari is pinned, so it does not use up one of the three).
        XCTAssertEqual(slots.recents, 4);
        // Downloads and the Trash.
        XCTAssertEqual(slots.stacks, 2);

        var off = contents.copy();
        off.showRecents = false;
        var without = DockLayout.slots(off);
        XCTAssertEqual(without.apps, 13.0);
        XCTAssertEqual(without.recents, 0);

        var spaced = contents.copy();
        spaced.spacers = 1.5;
        XCTAssertEqual(DockLayout.slots(spaced).apps, 12.5);
    }

    [Fact]
    public void testWidthGrowsWithIconsAndIconSize()
    {
        var width = DockLayout.width(tileSize: 50, contents: contents);
        // 17 icons, two dividers and the ends.
        XCTAssertEqual(width, 50 * DockLayout.pitch * (17 + 2 * DockLayout.dividerWidth + 2 * DockLayout.endPadding),
                       accuracy: 0.001);
        var more = contents.copy();
        more.running.Add("com.example.another");
        XCTAssertEqual(DockLayout.width(tileSize: 50, contents: more) - width, 50 * DockLayout.pitch, accuracy: 0.001);
        XCTAssertEqual(DockLayout.width(tileSize: 64, contents: contents) / width, 64.0 / 50, accuracy: 0.001);

        // Without recents and nothing open but Finder there is only one divider.
        var bare = new DockLayout.Contents(pinned: ["a", "b"], stacks: 0, running: ["com.apple.finder"], showRecents: true);
        XCTAssertEqual(DockLayout.width(tileSize: 40, contents: bare),
                       40 * DockLayout.pitch * (4 + DockLayout.dividerWidth + 2 * DockLayout.endPadding),
                       accuracy: 0.001);
    }

    [Fact]
    public void testTheDockIsCentredAndFitsTheScreen()
    {
        var edge = DockLayout.edge(screenMinX: 1512, screenWidth: 1512, tileSize: 50, contents: contents);
        XCTAssertEqual(edge.minX + edge.width / 2, 1512 + 756, accuracy: 0.001);
        // A Dock too wide for its screen shrinks to fit it.
        var crowded = contents.copy();
        crowded.running.AddRange(Enumerable.Range(1, 60).Select(i => $"open.{i}"));
        var full = DockLayout.edge(screenMinX: 0, screenWidth: 1440, tileSize: 64, contents: crowded);
        XCTAssertEqual(full.width, 1432.0);
        XCTAssertEqual(full.minX, 4.0);
    }

    /// The owner's Dock: 11 apps, Downloads, two minimised windows and the Trash, 922 points wide.
    [Fact]
    public void testMatchesAMeasuredDock()
    {
        var dock = new DockLayout.Contents(pinned: Enumerable.Range(1, 6).Select(i => (string?)$"p.{i}"), stacks: 1,
                                           running: new[] { "com.apple.finder" }.Concat(Enumerable.Range(1, 4).Select(i => $"r.{i}")),
                                           showRecents: false);
        var estimate = DockLayout.width(tileSize: 55, contents: dock);
        // Without its two minimised windows (59 points each) the estimate is short.
        XCTAssertEqual(estimate + 2 * 55 * DockLayout.pitch, 922, accuracy: 8);
        // Counted, they fit: 922 points with two, about 1100 with five (owner's screenshots).
        var two = dock.copy();
        two.minimised = 2;
        XCTAssertEqual(DockLayout.width(tileSize: 55, contents: two), 922, accuracy: 8);
        var five = dock.copy();
        five.minimised = 5;
        XCTAssertEqual(DockLayout.width(tileSize: 55, contents: five), 1100, accuracy: 12);
        XCTAssertEqual(DockLayout.slots(five).stacks, 7);
    }

    /// With "Show SkyDrift in the Dock" on, SkyDrift is a regular app and its own icon takes a tile
    /// (docs/CHANGE_PLAN.md, 2.3), unless it is kept in the Dock already.
    [Fact]
    public void testSkyDriftsOwnIconTakesATile()
    {
        var own = "app.skydriftmac.skydrift";
        var dock = new DockLayout.Contents(pinned: ["a", "b"], stacks: 1, running: ["a"], showRecents: false);
        var without = DockLayout.width(tileSize: 48, contents: dock);
        dock.running.Add(own);
        XCTAssertEqual(DockLayout.width(tileSize: 48, contents: dock) - without, 48 * DockLayout.pitch, accuracy: 0.01);
        dock.pinned.Add(own);
        var pinned = DockLayout.width(tileSize: 48, contents: dock);
        XCTAssertEqual(pinned - without, 48 * DockLayout.pitch, accuracy: 0.01, "kept in the Dock: still one tile");
        // In the recent-apps section when recents are shown.
        var recents = new DockLayout.Contents(pinned: ["a"], stacks: 0, running: ["a", own], showRecents: true);
        recents.recentCount = 3;
        XCTAssertEqual(DockLayout.slots(recents).recents, 1);
    }

    [Fact]
    public void testIconSizeFromTheDocksHeight()
    {
        XCTAssertEqual(DockLayout.tileSize(dockHeight: 81), 55, accuracy: 0.2);
        XCTAssertEqual(DockLayout.tileSize(dockHeight: 5), 16.0);
        XCTAssertEqual(DockLayout.tileSize(dockHeight: 400), 128.0);
    }
}
