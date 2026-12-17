import AppKit
import CozyKit
import SwiftUI

/// "Take the tour" from Home: a few pages, each with a picture and something to try at once. Never
/// shown by itself; the first launch stays a window with the snow already falling (docs/PLAN.md, 4).
struct TourView: View {
    @ObservedObject var settings: AppSettings
    @Environment(\.dismiss) private var dismiss
    @State private var page = 0

    private struct Page {
        let title: String
        let text: String
        let scene: String?
        let picture: String?
    }

    private let pages: [Page] = [
        Page(title: "Snow that settles",
             text: "Snow piles up on your window tops and the Dock. Drag a window slowly and the snow rides along; shake it and the snow falls off onto whatever is below.",
             scene: "winter_village", picture: nil),
        Page(title: "Pick your weather",
             text: "Snow, rain, the real forecast where you are, or the seasons: leaves in autumn, petals in spring.",
             scene: "autumn_lane", picture: nil),
        Page(title: "Play with it",
             text: "Roll a snowball out of the drift with Option, stack three for a snowman, or drive the plough along the bottom of the screen.",
             scene: nil, picture: "plough"),
        Page(title: "Christmas visitors",
             text: "Santa climbs down from the menu bar with a present, the fox comes for a snowman's scarf, and a gingerbread man runs along the snow.",
             scene: nil, picture: "santa_rope_wave"),
        Page(title: "Scenes for your desktop",
             text: "Twelve painted scenes for your wallpaper and screen saver, from a snowy village to a summer beach.",
             scene: "winter_cabin", picture: nil),
        Page(title: "Always in your menu bar",
             text: "The SkyDrift icon in the menu bar has the quick controls. Control-Option-Command shortcuts work from any app. Close this window any time; the snow keeps falling.",
             scene: "winter_lanterns", picture: nil),
    ]

    var body: some View {
        let current = pages[page]
        VStack(alignment: .leading, spacing: 16) {
            picture(for: current)
                .frame(height: 220)
                .frame(maxWidth: .infinity)
                .clipShape(RoundedRectangle(cornerRadius: 14, style: .continuous))
            Text("\(page + 1) of \(pages.count)")
                .font(.caption.weight(.medium))
                .foregroundStyle(.secondary)
            Text(current.title).font(.title2.weight(.semibold))
            Text(current.text)
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
            tryIt
                .frame(minHeight: 28, alignment: .leading)
            Spacer(minLength: 0)
            HStack {
                Button("Close") { dismiss() }
                    .keyboardShortcut(.cancelAction)
                Spacer()
                if page > 0 {
                    Button("Back") { page -= 1 }
                }
                if page < pages.count - 1 {
                    Button("Next") { page += 1 }
                        .keyboardShortcut(.defaultAction)
                } else {
                    Button("Done") { dismiss() }
                        .keyboardShortcut(.defaultAction)
                }
            }
        }
        .padding(24)
        .frame(width: 520, height: 560)
    }

    @ViewBuilder private func picture(for page: Page) -> some View {
        if let scene = page.scene, let image = Wallpapers.shared.thumbnail(for: scene, width: 520) {
            Image(nsImage: image).resizable().interpolation(.high).aspectRatio(contentMode: .fill)
        } else if let name = page.picture, let image = ToyPicture.image(name) {
            ZStack {
                Rectangle().fill(.quaternary)
                Image(nsImage: image).resizable().interpolation(.high).scaledToFit().padding(24)
            }
        } else {
            Rectangle().fill(.quaternary)
        }
    }

    /// Something to try on each page, done at once on the desktop behind the window.
    @ViewBuilder private var tryIt: some View {
        switch page {
        case 1:
            Picker("Weather", selection: $settings.weather) {
                ForEach(AppSettings.Weather.allCases) { Text($0.title).tag($0) }
            }
            .pickerStyle(.segmented)
            .labelsHidden()
            .frame(maxWidth: 320)
        case 2:
            HStack {
                Button("Build a snowman") { AppActions.shared.perform(.snowman) }
                Button("Drive the plough") { AppActions.shared.perform(.drivePlough) }
            }
        case 3:
            HStack {
                Button("Call Santa") { AppActions.shared.perform(.callSanta) }
                Button("Send the fox") { AppActions.shared.perform(.sendFox) }
                Button("Gingerbread man") { AppActions.shared.perform(.gingerbread) }
            }
        case 4:
            if Wallpapers.shared.available {
                Button("Use this scene as my wallpaper") { Wallpapers.shared.apply("winter_cabin") }
            }
        default:
            EmptyView()
        }
    }
}
