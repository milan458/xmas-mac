import AppKit
import CozyKit
import SwiftUI

/// The main window's Toys page (docs/CHANGE_PLAN.md, 2.3): every toy as a tile with its picture, one
/// line, and its button or switch. Pictures are the finished art the toys themselves use; a toy
/// without one shows a symbol. System controls and materials only.
struct ToyGallery: View {
    @ObservedObject var settings: AppSettings
    @ObservedObject private var actions = AppActions.shared
    private let columns = [GridItem(.adaptive(minimum: 170), spacing: 12)]

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                section("Play now", "Each one starts at once, on your desktop.") {
                    action(.callSanta, "Call Santa", picture: "santa_rope_wave", symbol: "bell",
                           "Climbs down from the menu bar with a present.", shortcut: Shortcut.santa.label)
                    action(.snowman, "Build a snowman", picture: "hat", symbol: "figure.stand",
                           "Three balls, a scarf and a hat, on the ground.", shortcut: Shortcut.snowman.label)
                    action(.snowball, "Roll a snowball", picture: nil, symbol: "circle.fill",
                           "Push it, or drag it onto a bigger one. Three make a snowman.")
                    action(.snowballFight, "Snowball fight", picture: nil, symbol: "circle.circle",
                           "Two snowmen throw at each other. Join in with Control and a flick.", shortcut: Shortcut.fight.label)
                    action(.gingerbread, "Gingerbread man", picture: "gingerbread_run", symbol: "figure.run",
                           "Runs along the snow. Touch him three times to catch him.", shortcut: Shortcut.gingerbread.label)
                    action(.sendFox, "Send the fox", picture: "fox_sneak", symbol: "hare",
                           "Sneaks up for a snowman's scarf. A snowball makes him drop it.", shortcut: Shortcut.fox.label)
                    action(.drivePlough, "Drive the plough", picture: "plough", symbol: "steeringwheel",
                           "Follows the pointer and clears the snow under it.", shortcut: Shortcut.drive.label)
                    action(.plough, "Plough the bottom", picture: "snowblower", symbol: "truck.box",
                           "Clears the drift along the bottom of the screen.", shortcut: Shortcut.plough.label)
                    action(.bury, "Bury the desktop", picture: nil, symbol: "square.stack.3d.down.forward",
                           "Snow fills the screen, then a plough digs you out. Esc stops it.")
                    action(.frost, "Frost the screen", picture: nil, symbol: "snowflake.circle",
                           "Drag to scrape it off; it thaws by itself.")
                    action(.previewIcicles, "Grow icicles", picture: "icicles_2", symbol: "drop",
                           "Fully grown for half a minute, then they drip and melt.")
                }
                section("The tree", "Dress it, or let someone come for it.") {
                    action(.decorateTree, "Decorate the tree", picture: "orn_star", symbol: "star",
                           "Every ornament on the tree, the star on top. Drag them off and about.")
                    action(.decorations, "Decorations toolbar", picture: "orn_bauble_red", symbol: "shippingbox",
                           "Fourteen ornaments to drag onto the tree or anywhere, and the tree's size.")
                    action(.clearOrnaments, "Put them away", picture: nil, symbol: "archivebox",
                           "Takes every ornament off the tree and the desktop.")
                    action(.yeti, "Yeti", picture: "yeti_smug", symbol: "figure.walk",
                           "Hates snowmen and trees: breaks the snowmen, chops the tree, runs off with the ornaments and gifts.")
                    action(.treeThief, "Tree thief", picture: "thief_carry1", symbol: "hand.raised",
                           "A raccoon makes off with the tree. Two snowmen pop up to see him off.")
                }
                section("On your desktop", "Stay until you turn them off.") {
                    toggle("Christmas tree", picture: "tree", symbol: "tree", "Sways a little. Shake its window and it topples.", isOn: $settings.showTree)
                    toggle("Gift", picture: "gift", symbol: "gift", "A present on your desktop, to open.", isOn: $settings.showGift)
                    toggle("Campfire", picture: "campfire_logs", symbol: "flame", "A log fire that crackles (with Sound on).",
                           isOn: $settings.showCampfire)
                    toggle("Window lights", picture: "bulb", symbol: "lightbulb", "Along the top of the front window.",
                           isOn: $settings.showLights)
                    toggle("Light show", picture: nil, symbol: "music.note", "The lights chase and pulse on a beat.",
                           isOn: $settings.lightShow)
                    toggle("Santa's sleigh", picture: "sleigh", symbol: "moon.stars", "Flies across now and then and drops a present.",
                           isOn: $settings.showSanta)
                    toggle("Stockings", picture: "stocking_red", symbol: "sparkles", "Hang from the notch or the menu bar.",
                           isOn: $settings.showStockings)
                    toggle("Ice rink", picture: "ice_rink", symbol: "figure.skating",
                           "Spotify and Music freeze over, with skaters to push.", isOn: $settings.iceRink)
                    toggle("Advent surprise", picture: "advent_snowglobe", symbol: "calendar",
                           "A new little picture every day, 1 to 24 December.", isOn: $settings.showAdvent)
                }
                section("With the pointer", "No buttons: just move.") {
                    toggle("Throw snowballs", picture: nil, symbol: "hand.point.up.left",
                           "Hold Control and flick the pointer.", isOn: $settings.throwEnabled)
                    toggle("Snowblower", picture: "snowblower", symbol: "wind",
                           "Hold Shift and move over snow.", isOn: $settings.snowblowerEnabled)
                    toggle("Pointer in the snow", picture: nil, symbol: "hand.draw",
                           "A quick pointer parts the falling snow; a resting one melts the drift.", isOn: $settings.cursorPlay)
                    toggle("Fox companion", picture: "fox_companion", symbol: "pawprint",
                           "Lives on your desktop and window tops. Click him.", isOn: $settings.foxCompanion)
                    toggle("The fox visits", picture: "fox_smug", symbol: "hare",
                           "Now and then, for a snowman's scarf.", isOn: $settings.foxEnabled)
                    toggle("Icicles while you're away", picture: "icicles_1", symbol: "drop",
                           "They grow when the Mac is left alone.", isOn: $settings.iciclesEnabled)
                }
                HStack {
                    Button("Clear snowballs and snowmen") { AppActions.shared.perform(.clearSnowballs) }
                    Spacer()
                    Text("Snowman's scarf, hat and keyboard shortcuts are in Settings > Toys.")
                        .font(.caption)
                        .foregroundStyle(.secondary)
                }
            }
            .padding(20)
        }
    }

    private func section<Content: View>(_ title: String, _ caption: String,
                                        @ViewBuilder content: () -> Content) -> some View {
        VStack(alignment: .leading, spacing: 10) {
            VStack(alignment: .leading, spacing: 2) {
                Text(title).font(.title3.weight(.semibold))
                Text(caption).font(.callout).foregroundStyle(.secondary)
            }
            LazyVGrid(columns: columns, alignment: .leading, spacing: 12) {
                content()
            }
        }
    }

    private func action(_ action: AppAction, _ title: String, picture: String?, symbol: String, _ line: String,
                        shortcut: String? = nil) -> some View {
        let running = actions.running.contains(action)
        return ToyTile(title: title, line: line, picture: picture, symbol: symbol, shortcut: shortcut, lit: running) {
            Button(running ? "Stop" : "Go") { AppActions.shared.perform(action) }
                .controlSize(.small)
        }
    }

    private func toggle(_ title: String, picture: String?, symbol: String, _ line: String,
                        isOn: Binding<Bool>) -> some View {
        ToyTile(title: title, line: line, picture: picture, symbol: symbol, shortcut: nil, lit: isOn.wrappedValue) {
            Toggle(title, isOn: isOn)
                .toggleStyle(.switch)
                .controlSize(.small)
                .labelsHidden()
        }
    }
}

private struct ToyTile<Control: View>: View {
    let title: String
    let line: String
    let picture: String?
    let symbol: String
    let shortcut: String?
    let lit: Bool
    @ViewBuilder let control: () -> Control

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            ZStack {
                RoundedRectangle(cornerRadius: 10, style: .continuous)
                    .fill(.quaternary)
                if let image = picture.flatMap(ToyPicture.image) {
                    Image(nsImage: image)
                        .resizable()
                        .interpolation(.high)
                        .scaledToFit()
                        .padding(10)
                } else {
                    Image(systemName: symbol)
                        .font(.system(size: 30))
                        .foregroundStyle(.secondary)
                }
            }
            .frame(height: 84)
            HStack(alignment: .firstTextBaseline) {
                Text(title).font(.headline)
                Spacer(minLength: 4)
                control()
            }
            Text(line)
                .font(.caption)
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
            if let shortcut {
                Text(shortcut).font(.caption2.monospaced()).foregroundStyle(.tertiary)
            }
        }
        .padding(10)
        .frame(maxWidth: .infinity, alignment: .topLeading)
        .background(.background.secondary, in: RoundedRectangle(cornerRadius: 12, style: .continuous))
        .overlay(
            RoundedRectangle(cornerRadius: 12, style: .continuous)
                .strokeBorder(lit ? Color.accentColor : Color.primary.opacity(0.08), lineWidth: lit ? 1.5 : 1)
        )
    }
}

/// The toys' own pictures, loaded once for the tiles.
enum ToyPicture {
    private static var cache: [String: NSImage] = [:]

    static func image(_ name: String) -> NSImage? {
        if let cached = cache[name] { return cached }
        guard let url = TextureLibrary.resourceURL(name, ext: "png"), let image = NSImage(contentsOf: url) else {
            return nil
        }
        cache[name] = image
        return image
    }
}
