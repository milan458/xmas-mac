// Twin of Tests/CozyKitTests/MinimisedWindowsTests.swift
namespace CozyKit.Tests;

public class MinimisedWindowsTests
{
    private MinimisedWindows.Window window(uint id, int pid = 1, double x = 100) =>
        new(id: id, pid: pid, frame: new Rect(x: x, y: 200, width: 600, height: 400));

    private HashSet<uint> existing = [];
    private HashSet<int> hiddenApps = [];

    // Swift passes the struct `inout`; MinimisedWindows is a class here, so it changes in place.
    private void look(MinimisedWindows m, IEnumerable<MinimisedWindows.Window> windows, double at)
    {
        var existing = this.existing; var hiddenApps = this.hiddenApps;
        m.observe(onScreen: windows, now: at, exists: id => existing.Contains(id), hidden: pid => hiddenApps.Contains(pid));
    }

    [Fact]
    public void testAWindowThatLeavesButStillExistsIsMinimised()
    {
        var m = new MinimisedWindows();
        existing = [1, 2, 3];
        look(m, [window(1), window(2, x: 300), window(3, pid: 2)], at: 0);
        look(m, [window(1), window(3, pid: 2)], at: 1);
        XCTAssertEqual(m.count, 1);
        // Another one, a while later.
        look(m, [window(1)], at: 5);
        XCTAssertEqual(m.count, 2);
        // Brought back from the Dock: no longer counted.
        look(m, [window(1), window(2, x: 300)], at: 9);
        XCTAssertEqual(m.count, 1);
        XCTAssertEqual(m.marked.Keys.ToHashSet(), new HashSet<uint> { 3 });
    }

    [Fact]
    public void testAClosedWindowIsNotCounted()
    {
        var m = new MinimisedWindows();
        existing = [1];
        look(m, [window(1), window(2, x: 300)], at: 0);
        look(m, [window(1)], at: 1);
        XCTAssertEqual(m.count, 0);
    }

    [Fact]
    public void testChangingSpaceUndoesWhatItLooksLike()
    {
        var m = new MinimisedWindows();
        existing = [1, 2];
        look(m, [window(1), window(2, x: 300)], at: 0);
        // The windows leave in the poll just before the Space change is announced.
        look(m, [], at: 1);
        XCTAssertEqual(m.count, 2);
        m.spaceChanged(now: 1.2);
        XCTAssertEqual(m.count, 0);
        // And windows that leave right after it do not count either.
        look(m, [window(1)], at: 1.5);
        look(m, [], at: 1.8);
        XCTAssertEqual(m.count, 0);
        // A minimised window from long before stays counted through a Space change.
        look(m, [window(1)], at: 10);
        look(m, [], at: 11);
        m.spaceChanged(now: 20);
        XCTAssertEqual(m.count, 1);
    }

    [Fact]
    public void testHiddenAppsAndManyWindowsAtOnceDoNotCount()
    {
        var m = new MinimisedWindows();
        existing = [1, 2, 3, 4, 5];
        hiddenApps = [3];
        look(m, [window(1), window(2, pid: 3)], at: 0);
        look(m, [window(1)], at: 1);
        XCTAssertEqual(m.count, 0);

        // The hide is announced after the windows left, before the app says it is hidden.
        hiddenApps = [];
        look(m, [window(1), window(2, pid: 3), window(3, pid: 3, x: 300)], at: 5);
        look(m, [window(1)], at: 6);
        XCTAssertEqual(m.count, 2);
        m.appHidden(pid: 3, now: 6.2);
        XCTAssertEqual(m.count, 0);

        // Four windows leaving in one go is Mission Control or a Space change, not minimising.
        look(m, Enumerable.Range(1, 5).Select(i => window((uint)i, pid: i, x: i * 50)), at: 10);
        look(m, [window(5, pid: 5, x: 250)], at: 11);
        XCTAssertEqual(m.count, 0);
    }

    [Fact]
    public void testSwitchingTabsIsNotMinimising()
    {
        var m = new MinimisedWindows();
        existing = [1, 2];
        look(m, [window(1)], at: 0);
        // The other tab's window takes the same place.
        look(m, [window(2)], at: 1);
        XCTAssertEqual(m.count, 0);
        // A window of another app appearing there does not make it a tab.
        look(m, [window(2), window(9, pid: 7, x: 900)], at: 2);
        look(m, [window(3, pid: 2)], at: 3);
        XCTAssertEqual(m.count, 1);
    }

    [Fact]
    public void testGoneWindowsStopCountingAndMarksSurviveARestart()
    {
        existing = [1, 2];
        var n = new MinimisedWindows();
        look(n, [window(1), window(2, x: 300)], at: 0);
        look(n, [window(1)], at: 1);
        look(n, [], at: 5);
        XCTAssertEqual(n.count, 2);
        // Its app quits: the window is gone.
        n.prune(existing: new HashSet<uint> { 1 });
        XCTAssertEqual(n.count, 1);

        // SkyDrift restarts: marks for windows still off screen come back.
        var restarted = new MinimisedWindows();
        restarted.restore(n.marked, offScreen: new Dictionary<uint, int> { [1] = 1, [8] = 1 });
        XCTAssertEqual(restarted.count, 1);
        restarted.restore(new Dictionary<uint, MinimisedWindows.Mark> { [2] = new(pid: 1, since: 0) },
                          offScreen: new Dictionary<uint, int> { [1] = 1 });
        XCTAssertEqual(restarted.count, 1);
        // The same window number now belongs to another app: not the same window.
        var rebooted = new MinimisedWindows();
        rebooted.restore(n.marked, offScreen: new Dictionary<uint, int> { [1] = 44 });
        XCTAssertEqual(rebooted.count, 0);
    }

    /// The owner's Mac with five windows minimised before SkyDrift started (Copy Diagnostics,
    /// 15 Dec 2026), in Cocoa coordinates on a 1680 x 1050 screen.
    private readonly List<MinimisedWindows.OffScreen> ownersWindows = makeOwnersWindows();

    private static List<MinimisedWindows.OffScreen> makeOwnersWindows()
    {
        MinimisedWindows.OffScreen w(uint id, int pid, double x, double cgY, double width, double height) =>
            new(id: id, pid: pid, frame: new Rect(x: x, y: 1050 - cgY - height, width: width, height: height));
        return
        [
            w(19708, 65, 0, 0, 1680, 158), w(19302, 833, 0, 550, 500, 500), w(19296, 833, 47, 321, 580, 385),
            w(19269, 815, 287, 153, 1156, 561), w(19215, 65, 22, 30, 841, 1019), w(19203, 65, 0, 0, 1680, 41),
            w(19202, 65, 0, 41, 1680, 81), w(19201, 65, 0, 122, 1680, 928), w(19144, 750, 0, 0, 1680, 1050),
            w(19158, 750, 0, 550, 500, 500), w(19439, 169, 735, 205, 754, 763), w(19161, 750, 390, 190, 900, 700),
            w(18392, 815, 261, 301, 1156, 561),
        ];
    }

    [Fact]
    public void testFirstCountNeverCountsTooMany()
    {
        var m = new MinimisedWindows();
        m.seed(ownersWindows, screens: [new Rect(x: 0, y: 0, width: 1680, height: 1050)], oneDesktop: true, now: 100,
               appHidden: _ => false);
        // Terminal, two Finder windows and System Settings. Chrome's minimised window is left out with
        // the rest of its app's windows, as Chrome is also in full screen; so is the other full-screen
        // app's kept window that is not minimised. Never-shown windows in the corner are left out too.
        XCTAssertEqual(m.marked.Keys.ToHashSet(), new HashSet<uint> { 19296, 19269, 19439, 18392 });
        // The first count is old enough that a Space change does not undo it.
        m.spaceChanged(now: 100.5);
        XCTAssertEqual(m.count, 4);
        // Brought back and minimised again, Chrome's window counts from then on.
        existing = ownersWindows.Select(w => w.id).ToHashSet();
        look(m, [new(id: 19215, pid: 65, frame: ownersWindows[4].frame)], at: 200);
        look(m, [], at: 205);
        XCTAssertEqual(m.count, 5);

        var hiddenApp = new MinimisedWindows();
        hiddenApp.seed(ownersWindows, screens: [new Rect(x: 0, y: 0, width: 1680, height: 1050)], oneDesktop: true,
                       now: 100, appHidden: pid => pid == 815);
        XCTAssertEqual(hiddenApp.count, 2);

        var desktops = new MinimisedWindows();
        desktops.seed(ownersWindows, screens: [new Rect(x: 0, y: 0, width: 1680, height: 1050)], oneDesktop: false,
                      now: 100, appHidden: _ => false);
        XCTAssertEqual(desktops.count, 0);
        XCTAssertFalse(desktops.events.Count == 0);
    }

    [Fact]
    public void testSlowSpaceChangesAndFullScreenWindowsDoNotCount()
    {
        var m = new MinimisedWindows();
        existing = [1, 2];
        var screen = new Rect(x: 0, y: 0, width: 1680, height: 1050);
        // A full-screen app's window going away with its Space.
        m.observe(onScreen: [new(id: 2, pid: 9, frame: screen)], now: 0, screens: [screen],
                  exists: _ => true, hidden: _ => false);
        m.observe(onScreen: [], now: 1, screens: [screen], exists: _ => true, hidden: _ => false);
        XCTAssertEqual(m.count, 0);
        // The Space change is announced well after a window left (owner's log): still undone.
        look(m, [window(1)], at: 10);
        look(m, [], at: 11);
        m.spaceChanged(now: 13.5);
        XCTAssertEqual(m.count, 0);
        // And a window leaving a few seconds after one does not count either.
        look(m, [window(1)], at: 14);
        look(m, [], at: 16);
        XCTAssertEqual(m.count, 0);
        look(m, [window(1)], at: 30);
        look(m, [], at: 31);
        XCTAssertEqual(m.count, 1);
    }
}
