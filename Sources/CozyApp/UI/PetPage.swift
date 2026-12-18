import AppKit
import CozyKit
import SwiftUI

/// What the fox companion is doing, for the Fox page. `CompanionSystem` updates it once a second.
final class FoxStatus: ObservableObject {
    static let shared = FoxStatus()
    @Published private(set) var doing = ""
    @Published private(set) var asleep = false

    func update(doing: String, asleep: Bool) {
        if doing != self.doing { self.doing = doing }
        if asleep != self.asleep { self.asleep = asleep }
    }
}

/// The main window's Fox page: the companion on or off, what he is up to, things to do with him, and
/// how lively he is. System controls and materials only; the picture is his own art.
struct PetPage: View {
    @ObservedObject var settings: AppSettings
    @ObservedObject private var status = FoxStatus.shared
    private let columns = [GridItem(.adaptive(minimum: 170), spacing: 12)]

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                header
                coats
                VStack(alignment: .leading, spacing: 10) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text("Play with him").font(.title3.weight(.semibold))
                        Text("He does all of these by himself too, now and then.")
                            .font(.callout).foregroundStyle(.secondary)
                    }
                    LazyVGrid(columns: columns, alignment: .leading, spacing: 12) {
                        tile("Throw him a snowball", symbol: "circle.fill",
                             "He stalks it, pounces, and bats it about like a cat with a ball.", button: "Throw", .foxBall)
                        tile("Roll in the snow", symbol: "arrow.triangle.2.circlepath",
                             "Over on his back and round, then a good shake.", button: "Roll", .foxRoll)
                        if status.asleep {
                            tile("Wake him", symbol: "sun.max", "He sits up and blinks at you.", button: "Wake", .foxWake)
                        } else {
                            tile("Nap", symbol: "moon.zzz", "He turns round twice and curls up for a minute or two.",
                                 button: "Nap", .foxNap)
                        }
                        tile("Find him", symbol: "scope",
                             "Lost between screens? He comes back to the bottom of the main one.", button: "Find", .foxFind)
                    }
                }
                VStack(alignment: .leading, spacing: 8) {
                    Text("How lively").font(.title3.weight(.semibold))
                    Picker("How lively", selection: $settings.foxLiveliness) {
                        Text("Calm").tag(0.6)
                        Text("Normal").tag(1.0)
                        Text("Playful").tag(1.5)
                    }
                    .pickerStyle(.segmented)
                    .labelsHidden()
                    .frame(maxWidth: 320)
                    Text("Calm sits and naps more; playful is up to something most of the time.")
                        .font(.caption).foregroundStyle(.secondary)
                }
                VStack(alignment: .leading, spacing: 8) {
                    Text("With the pointer").font(.title3.weight(.semibold))
                    tip("hand.tap", "Click him and he laughs. Click a sleeping fox to wake him.")
                    tip("hand.draw", "Move the pointer back and forth over him to stroke him.")
                    tip("hand.raised", "Drag him to pick him up by the scruff; let go to drop or throw him.")
                    tip("circle.fill", "Snowballs you roll are his to play with too.")
                }
                VStack(alignment: .leading, spacing: 8) {
                    Text("Through the year").font(.title3.weight(.semibold))
                    tip("snowflake", "Winter: rolls in fresh snow, noses a snowball along until it is big, dives into drifts.")
                    tip("leaf", "Autumn: dives into fallen leaves and carries one up to a window.")
                    tip("ladybug", "Spring and summer: chases butterflies, and watches the fireflies at night.")
                    tip("moon.zzz", "He naps while you type and wanders about while you're away.")
                }
            }
            .padding(20)
            .frame(maxWidth: .infinity, alignment: .leading)
        }
    }

    private var header: some View {
        HStack(alignment: .center, spacing: 16) {
            ZStack {
                RoundedRectangle(cornerRadius: 14, style: .continuous).fill(.quaternary)
                if let image = ToyPicture.image(settings.foxSkin.picture) {
                    Image(nsImage: image).resizable().interpolation(.high).scaledToFit().padding(12)
                } else {
                    Image(systemName: "pawprint").font(.system(size: 40)).foregroundStyle(.secondary)
                }
            }
            .frame(width: 150, height: 120)
            VStack(alignment: .leading, spacing: 6) {
                Toggle("Fox on your desktop", isOn: $settings.foxCompanion)
                    .toggleStyle(.switch)
                    .font(.headline)
                Text(settings.foxCompanion ? (status.doing.isEmpty ? "On his way" : status.doing) : "Off")
                    .font(.title3)
                    .foregroundStyle(settings.foxCompanion ? .primary : .secondary)
                Text("He lives on the bottom of the screen, the Dock and the tops of windows.")
                    .font(.callout).foregroundStyle(.secondary)
                    .fixedSize(horizontal: false, vertical: true)
            }
        }
    }

    private var coats: some View {
        VStack(alignment: .leading, spacing: 10) {
            VStack(alignment: .leading, spacing: 2) {
                Text("His coat").font(.title3.weight(.semibold))
                Text("Each colour has one more tail, up to nine.").font(.callout).foregroundStyle(.secondary)
            }
            LazyVGrid(columns: [GridItem(.adaptive(minimum: 104), spacing: 10)], alignment: .leading, spacing: 10) {
                ForEach(FoxSkin.allCases) { skin in
                    let chosen = settings.foxSkin == skin
                    Button {
                        settings.foxSkin = skin
                        if !settings.foxCompanion { settings.foxCompanion = true }
                    } label: {
                        VStack(spacing: 4) {
                            Group {
                                if let image = ToyPicture.image(skin.picture) {
                                    Image(nsImage: image).resizable().interpolation(.high).scaledToFit()
                                } else {
                                    Image(systemName: "pawprint").font(.system(size: 28)).foregroundStyle(.secondary)
                                }
                            }
                            .frame(height: 70)
                            Text(skin.title).font(.callout.weight(chosen ? .semibold : .regular))
                            Text(skin.tails == 1 ? "1 tail" : "\(skin.tails) tails")
                                .font(.caption2).foregroundStyle(.secondary)
                        }
                        .padding(8)
                        .frame(maxWidth: .infinity)
                        .background(.background.secondary, in: RoundedRectangle(cornerRadius: 10, style: .continuous))
                        .overlay(
                            RoundedRectangle(cornerRadius: 10, style: .continuous)
                                .strokeBorder(chosen ? Color.accentColor : Color.primary.opacity(0.08), lineWidth: chosen ? 2 : 1)
                        )
                    }
                    .buttonStyle(.plain)
                    .accessibilityLabel("\(skin.title), \(skin.tails == 1 ? "one tail" : "\(skin.tails) tails")")
                }
            }
        }
    }

    private func tile(_ title: String, symbol: String, _ line: String, button: String, _ action: AppAction) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            HStack(alignment: .firstTextBaseline) {
                Label(title, systemImage: symbol).font(.headline)
                Spacer(minLength: 4)
                Button(button) { AppActions.shared.perform(action) }
                    .controlSize(.small)
            }
            Text(line)
                .font(.caption)
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
        }
        .padding(10)
        .frame(maxWidth: .infinity, alignment: .topLeading)
        .background(.background.secondary, in: RoundedRectangle(cornerRadius: 12, style: .continuous))
        .overlay(RoundedRectangle(cornerRadius: 12, style: .continuous).strokeBorder(Color.primary.opacity(0.08)))
    }

    private func tip(_ symbol: String, _ text: String) -> some View {
        Label {
            Text(text).fixedSize(horizontal: false, vertical: true)
        } icon: {
            Image(systemName: symbol).foregroundStyle(.secondary)
        }
        .font(.callout)
    }
}
