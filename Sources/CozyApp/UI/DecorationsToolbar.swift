import AppKit
import CozyKit
import SwiftUI

/// The decorations toolbar: a small floating window with every ornament, to drag onto the tree or
/// anywhere on the screen, and the tree's size; and, on its Snowmen page, hats, scarves and things to
/// hold, to drag onto the snowmen. Opened from the menu bar panel, the Toys page and
/// Settings > Toys; it stays over other windows until closed, and keeps its place.
final class DecorationsToolbar: NSObject, NSWindowDelegate {
    static let shared = DecorationsToolbar()
    private static let frameName = "SkyDriftDecorations"
    private var panel: NSPanel?

    /// Set by the overlay: a press on an ornament in the toolbar, at this global point. The new
    /// ornament follows the pointer until the button comes up.
    var onTake: ((Ornament.Kind, SIMD2<Double>) -> Void)?
    /// The same for something a snowman wears.
    var onTakeWear: ((Wear, SIMD2<Double>) -> Void)?
    /// The toolbar's frame (global, y up) while it is open, for putting ornaments back; nil when closed.
    var onFrame: ((CGRect?) -> Void)?
    /// It opened or closed.
    var onOpenChange: (() -> Void)?

    var isOpen: Bool { panel?.isVisible ?? false }

    func toggle() {
        if isOpen { panel?.close() } else { show() }
    }

    func show() {
        if panel == nil {
            let hosting = NSHostingController(rootView: DecorationsView(settings: .shared))
            hosting.sizingOptions = [.preferredContentSize]
            let panel = NSPanel(contentRect: NSRect(x: 0, y: 0, width: 420, height: 230),
                                styleMask: [.titled, .closable, .utilityWindow, .nonactivatingPanel],
                                backing: .buffered, defer: false)
            panel.contentViewController = hosting
            panel.title = "Decorations"
            panel.isFloatingPanel = true
            panel.level = .floating
            panel.hidesOnDeactivate = false
            panel.isReleasedWhenClosed = false
            panel.becomesKeyOnlyIfNeeded = true
            panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
            panel.delegate = self
            if !panel.setFrameUsingName(DecorationsToolbar.frameName), let screen = NSScreen.main?.visibleFrame {
                // Bottom right of the main screen, clear of the Dock.
                panel.setFrameOrigin(NSPoint(x: screen.maxX - panel.frame.width - 24, y: screen.minY + 24))
            }
            panel.setFrameAutosaveName(DecorationsToolbar.frameName)
            self.panel = panel
        }
        panel?.orderFrontRegardless()
        onFrame?(panel?.frame)
        onOpenChange?()
    }

    func windowDidMove(_ notification: Notification) { onFrame?(panel?.frame) }
    func windowDidResize(_ notification: Notification) { onFrame?(panel?.frame) }

    func windowWillClose(_ notification: Notification) {
        onFrame?(nil)
        DispatchQueue.main.async { self.onOpenChange?() }
    }
}

extension Ornament.Kind {
    var title: String {
        switch self {
        case .baubleRed: return "Red bauble"
        case .baubleGold: return "Gold bauble"
        case .baubleBlue: return "Blue bauble"
        case .baubleGreen: return "Green bauble"
        case .star: return "Star (for the top)"
        case .bell: return "Bell"
        case .candycane: return "Candy cane"
        case .pinecone: return "Pine cone"
        case .gingerbread: return "Gingerbread"
        case .robin: return "Robin"
        case .icicle: return "Icicle"
        case .snowflake: return "Snowflake"
        case .heart: return "Heart"
        case .present: return "Little present"
        }
    }
}

/// The toolbar's content. The Tree page: the ornaments in two rows, the tree's switch and size, then
/// the tree's visitors with their speeds. The Snowmen page: what they can wear and hold.
private struct DecorationsView: View {
    @ObservedObject var settings: AppSettings
    @ObservedObject private var actions = AppActions.shared
    @AppStorage("decorations.page") private var page = "tree"
    private let columns = Array(repeating: GridItem(.fixed(46), spacing: 6), count: 7)

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Picker("Decorate", selection: $page) {
                Text("Tree").tag("tree")
                Text("Snowmen").tag("snowmen")
            }
            .pickerStyle(.segmented)
            .labelsHidden()
            if page == "snowmen" { snowmen } else { tree }
        }
        .padding(14)
        .frame(width: 392)
    }

    private var snowmen: some View {
        VStack(alignment: .leading, spacing: 12) {
            LazyVGrid(columns: columns, spacing: 6) {
                ForEach(Wear.allCases, id: \.self) { wear in
                    PictureWell(file: wear.file, title: wear.title) { DecorationsToolbar.shared.onTakeWear?(wear, $0) }
                }
            }
            Text("Drag one onto a snowman: a new hat replaces his old one. Drag it off him to take it off, or onto another snowman.")
                .font(.caption)
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
            Divider()
            HStack {
                Button("Build a snowman") { AppActions.shared.perform(.snowman) }
                    .help("Builds a snowman on the ground to dress.")
                Spacer()
                Button("As in Settings") { AppActions.shared.perform(.dressSnowmen) }
                    .help("Every snowman back in the hat, scarf and things chosen in Settings > Toys.")
                Button("Take all off") { AppActions.shared.perform(.undressSnowmen) }
                    .help("Takes everything off every snowman.")
            }
            .controlSize(.small)
        }
    }

    private var tree: some View {
        VStack(alignment: .leading, spacing: 12) {
            LazyVGrid(columns: columns, spacing: 6) {
                ForEach(Ornament.Kind.allCases, id: \.self) { kind in
                    PictureWell(file: kind.file, title: kind.title) { DecorationsToolbar.shared.onTake?(kind, $0) }
                }
            }
            Text("Drag one onto the tree or anywhere on the screen, as many as you like. Drop one back here to put it away.")
                .font(.caption)
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
            Divider()
            HStack(spacing: 10) {
                Toggle("Tree", isOn: $settings.showTree)
                    .toggleStyle(.switch)
                    .controlSize(.small)
                Image(systemName: "tree")
                    .font(.caption)
                    .foregroundStyle(.secondary)
                Slider(value: $settings.treeSize, in: AppSettings.treeSizes)
                    .controlSize(.small)
                    .disabled(!settings.showTree)
                    .help("The tree's size. A big tree on a window needs room above it, or it stands on the ground.")
                Image(systemName: "tree")
                    .font(.title3)
                    .foregroundStyle(.secondary)
            }
            HStack {
                Button("Decorate the tree") { AppActions.shared.perform(.decorateTree) }
                    .help("Every ornament on the tree, the star on top.")
                Spacer()
                Button("Put all away") { AppActions.shared.perform(.clearOrnaments) }
                    .help("Takes every ornament off the tree and the desktop.")
            }
            .controlSize(.small)
            Divider()
            visitor(.yeti, "Yeti", picture: "yeti_smug", speed: $settings.yetiSpeed,
                    help: "Breaks the snowmen, chops the tree down and runs off with the ornaments and presents.")
            visitor(.treeThief, "Raccoon", picture: "thief_smug", speed: $settings.thiefSpeed,
                    help: "Makes off with the tree until two snowmen see him off.")
        }
    }
}

extension DecorationsView {
    /// A visitor: his button (lit while he is here) and how fast he goes.
    fileprivate func visitor(_ action: AppAction, _ title: String, picture: String, speed: Binding<Double>,
                             help: String) -> some View {
        let here = actions.running.contains(action)
        return HStack(spacing: 10) {
            Group {
                if let image = ToyPicture.image(picture) {
                    Image(nsImage: image).resizable().interpolation(.high).aspectRatio(contentMode: .fit)
                }
            }
            .frame(width: 28, height: 28)
            Button(here ? "Send away" : title) { AppActions.shared.perform(action) }
                .controlSize(.small)
                .frame(width: 86, alignment: .leading)
                .help(help)
            Image(systemName: "tortoise")
                .font(.caption)
                .foregroundStyle(.secondary)
            Slider(value: speed, in: AppSettings.visitorSpeeds)
                .controlSize(.small)
                .help("How fast the \(title.lowercased()) moves.")
            Image(systemName: "hare")
                .font(.caption)
                .foregroundStyle(.secondary)
        }
    }
}

/// One ornament, or one thing for a snowman, in the toolbar. Pressing on it takes a new one, which
/// follows the pointer.
private struct PictureWell: View {
    let file: String
    let title: String
    let onPress: (SIMD2<Double>) -> Void
    @State private var hovered = false

    var body: some View {
        ZStack {
            RoundedRectangle(cornerRadius: 8, style: .continuous)
                .fill(hovered ? Color.accentColor.opacity(0.18) : Color.primary.opacity(0.06))
            if let image = ToyPicture.image(file) {
                Image(nsImage: image)
                    .resizable()
                    .interpolation(.high)
                    .aspectRatio(contentMode: .fit)
                    .padding(5)
            }
            GrabArea(onPress: onPress)
        }
        .frame(width: 46, height: 46)
        .onHover { hovered = $0 }
        .help(title)
        .accessibilityLabel(title)
    }
}

/// Takes the press itself (also the first click on the toolbar when another app is in front) and
/// shows the open hand.
private struct GrabArea: NSViewRepresentable {
    let onPress: (SIMD2<Double>) -> Void

    func makeNSView(context: Context) -> GrabView {
        let view = GrabView()
        view.onPress = onPress
        return view
    }

    func updateNSView(_ view: GrabView, context: Context) { view.onPress = onPress }

    final class GrabView: NSView {
        var onPress: ((SIMD2<Double>) -> Void)?

        override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

        override func resetCursorRects() { addCursorRect(bounds, cursor: .openHand) }

        override func mouseDown(with event: NSEvent) {
            let p = NSEvent.mouseLocation
            NSCursor.closedHand.push()
            onPress?(SIMD2(Double(p.x), Double(p.y)))
        }

        override func mouseUp(with event: NSEvent) { NSCursor.pop() }
    }
}
