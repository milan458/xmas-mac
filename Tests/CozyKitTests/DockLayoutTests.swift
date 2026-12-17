import XCTest
@testable import CozyKit

final class DockLayoutTests: XCTestCase {
    /// Ten pinned apps (one of them Safari), Downloads, Finder and Safari open, plus Xcode and Notes
    /// open but not pinned; recent apps Xcode, Pages, Maps, Keynote.
    private let contents = DockLayout.Contents(
        pinned: ["com.apple.Safari"] + (1...8).map { "app.\($0)" } + [nil],
        stacks: 1,
        running: ["com.apple.finder", "com.apple.Safari", "com.apple.dt.Xcode", "com.apple.Notes", "com.apple.Notes"],
        recent: ["com.apple.dt.Xcode", "com.apple.Safari", "com.apple.iWork.Pages", "com.apple.Maps", "com.apple.Keynote"])

    func testSlotsFollowTheDocksSections() {
        let slots = DockLayout.slots(contents)
        // Finder and the ten pinned items.
        XCTAssertEqual(slots.apps, 11)
        // Xcode and Notes (open), and the first three recent apps that are not pinned: Xcode again, Pages
        // and Maps (Safari is pinned, so it does not use up one of the three).
        XCTAssertEqual(slots.recents, 4)
        // Downloads and the Trash.
        XCTAssertEqual(slots.stacks, 2)

        var off = contents
        off.showRecents = false
        let without = DockLayout.slots(off)
        XCTAssertEqual(without.apps, 13)
        XCTAssertEqual(without.recents, 0)

        var spaced = contents
        spaced.spacers = 1.5
        XCTAssertEqual(DockLayout.slots(spaced).apps, 12.5)
    }

    func testWidthGrowsWithIconsAndIconSize() {
        let width = DockLayout.width(tileSize: 50, contents: contents)
        // 17 icons, two dividers and the ends.
        XCTAssertEqual(width, 50 * DockLayout.pitch * (17 + 2 * DockLayout.dividerWidth + 2 * DockLayout.endPadding),
                       accuracy: 0.001)
        var more = contents
        more.running.append("com.example.another")
        XCTAssertEqual(DockLayout.width(tileSize: 50, contents: more) - width, 50 * DockLayout.pitch, accuracy: 0.001)
        XCTAssertEqual(DockLayout.width(tileSize: 64, contents: contents) / width, 64.0 / 50, accuracy: 0.001)

        // Without recents and nothing open but Finder there is only one divider.
        let bare = DockLayout.Contents(pinned: ["a", "b"], stacks: 0, running: ["com.apple.finder"], showRecents: true)
        XCTAssertEqual(DockLayout.width(tileSize: 40, contents: bare),
                       40 * DockLayout.pitch * (4 + DockLayout.dividerWidth + 2 * DockLayout.endPadding),
                       accuracy: 0.001)
    }

    func testTheDockIsCentredAndFitsTheScreen() {
        let edge = DockLayout.edge(screenMinX: 1512, screenWidth: 1512, tileSize: 50, contents: contents)
        XCTAssertEqual(edge.minX + edge.width / 2, 1512 + 756, accuracy: 0.001)
        // A Dock too wide for its screen shrinks to fit it.
        var crowded = contents
        crowded.running += (1...60).map { "open.\($0)" }
        let full = DockLayout.edge(screenMinX: 0, screenWidth: 1440, tileSize: 64, contents: crowded)
        XCTAssertEqual(full.width, 1432)
        XCTAssertEqual(full.minX, 4)
    }

    /// The owner's Dock: 11 apps, Downloads, two minimised windows and the Trash, 922 points wide.
    func testMatchesAMeasuredDock() {
        let dock = DockLayout.Contents(pinned: (1...6).map { "p.\($0)" }, stacks: 1,
                                       running: ["com.apple.finder"] + (1...4).map { "r.\($0)" }, showRecents: false)
        let estimate = DockLayout.width(tileSize: 55, contents: dock)
        // Without its two minimised windows (59 points each) the estimate is short.
        XCTAssertEqual(estimate + 2 * 55 * DockLayout.pitch, 922, accuracy: 8)
        // Counted, they fit: 922 points with two, about 1100 with five (owner's screenshots).
        var two = dock
        two.minimised = 2
        XCTAssertEqual(DockLayout.width(tileSize: 55, contents: two), 922, accuracy: 8)
        var five = dock
        five.minimised = 5
        XCTAssertEqual(DockLayout.width(tileSize: 55, contents: five), 1100, accuracy: 12)
        XCTAssertEqual(DockLayout.slots(five).stacks, 7)
    }

    /// With "Show SkyDrift in the Dock" on, SkyDrift is a regular app and its own icon takes a tile
    /// (docs/CHANGE_PLAN.md, 2.3), unless it is kept in the Dock already.
    func testSkyDriftsOwnIconTakesATile() {
        let own = "app.skydriftmac.skydrift"
        var dock = DockLayout.Contents(pinned: ["a", "b"], stacks: 1, running: ["a"], showRecents: false)
        let without = DockLayout.width(tileSize: 48, contents: dock)
        dock.running.append(own)
        XCTAssertEqual(DockLayout.width(tileSize: 48, contents: dock) - without, 48 * DockLayout.pitch, accuracy: 0.01)
        dock.pinned.append(own)
        let pinned = DockLayout.width(tileSize: 48, contents: dock)
        XCTAssertEqual(pinned - without, 48 * DockLayout.pitch, accuracy: 0.01, "kept in the Dock: still one tile")
        // In the recent-apps section when recents are shown.
        var recents = DockLayout.Contents(pinned: ["a"], stacks: 0, running: ["a", own], showRecents: true)
        recents.recentCount = 3
        XCTAssertEqual(DockLayout.slots(recents).recents, 1)
    }

    func testIconSizeFromTheDocksHeight() {
        XCTAssertEqual(DockLayout.tileSize(dockHeight: 81), 55, accuracy: 0.2)
        XCTAssertEqual(DockLayout.tileSize(dockHeight: 5), 16)
        XCTAssertEqual(DockLayout.tileSize(dockHeight: 400), 128)
    }
}
