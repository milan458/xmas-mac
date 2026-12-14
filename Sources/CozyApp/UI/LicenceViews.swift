import AppKit
import CozyKit
import SwiftUI

/// "Enter Licence Key": the first-launch window, and the panel while SkyDrift has no licence.
struct LicenceEntryView: View {
    @ObservedObject var licence = LicenceManager.shared
    @State private var key = ""
    private let compact: Bool

    init(compact: Bool = false) {
        self.compact = compact
    }

    static let buyURL = URL(string: "https://skydriftmac.app/#price")!
    static let supportEmail = "business@inertiaprojects.info"

    var body: some View {
        VStack(alignment: .leading, spacing: compact ? 10 : 14) {
            HStack(spacing: 10) {
                Image(systemName: "snowflake")
                    .font(.system(size: compact ? 22 : 30))
                    .foregroundStyle(.tint)
                VStack(alignment: .leading, spacing: 2) {
                    Text(title).font(compact ? .headline : .title2.weight(.semibold))
                    Text(subtitle).font(.callout).foregroundStyle(.secondary)
                        .fixedSize(horizontal: false, vertical: true)
                }
            }
            if case .needsCheck(let record) = licence.state {
                HStack {
                    Button("Check Now") { licence.check(record) }
                        .keyboardShortcut(.defaultAction)
                        .disabled(licence.busy)
                    if licence.busy { ProgressView().controlSize(.small) }
                }
            } else {
                TextField("Licence key", text: $key, prompt: Text("1a2b3c4d-…"))
                    .textFieldStyle(.roundedBorder)
                    .font(.system(.body, design: .monospaced))
                    .onSubmit(activate)
                    .disabled(licence.busy)
                HStack {
                    Button("Activate", action: activate)
                        .keyboardShortcut(.defaultAction)
                        .disabled(licence.busy || key.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty)
                    if licence.busy { ProgressView().controlSize(.small) }
                    Spacer()
                    Button("Buy a Licence…") { NSWorkspace.shared.open(Self.buyURL) }
                }
            }
            if let error = licence.error {
                Text(error)
                    .font(.caption)
                    .foregroundStyle(.red)
                    .fixedSize(horizontal: false, vertical: true)
            }
            Text("Personal covers 2 Macs; the Family Pack up to 6. Lost your key? Write to \(Self.supportEmail).")
                .font(.caption)
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
        }
        .onAppear {
            // A key on the clipboard from the purchase email is filled in for you.
            if key.isEmpty, let copied = NSPasteboard.general.string(forType: .string),
               LicencePolicy.looksLikeKey(copied) {
                key = LicencePolicy.normalise(copied)
            }
        }
    }

    private var title: String {
        if case .needsCheck = licence.state { return "Check your licence" }
        return compact ? "Enter your licence key" : "Welcome to SkyDrift"
    }

    private var subtitle: String {
        if case .needsCheck = licence.state {
            return "SkyDrift hasn't been able to check your licence for 30 days. Connect to the internet and check now."
        }
        return "Paste the licence key Dodo Payments showed you after paying, and the snow starts."
    }

    private func activate() {
        licence.activate(key)
    }
}

/// Settings > Licence.
struct LicenceSettings: View {
    @ObservedObject var licence = LicenceManager.shared
    @State private var confirmDeactivate = false

    init() {}

    var body: some View {
        Form {
            if let record = licence.record {
                Section {
                    LabeledContent("Plan", value: "\(record.plan.title) · \(record.plan.macs) Macs")
                    LabeledContent("Key", value: record.shortKey)
                    if let email = record.customerEmail {
                        LabeledContent("Bought by", value: email)
                    }
                    LabeledContent("This Mac", value: LicenceManager.macName)
                    LabeledContent("Last checked",
                                   value: record.lastValidated.formatted(date: .abbreviated, time: .shortened))
                    if licence.mode == .test {
                        Text("Test mode: this build uses Dodo's test server.")
                            .font(.caption).foregroundStyle(.orange)
                    }
                }
                Section {
                    HStack {
                        VStack(alignment: .leading, spacing: 2) {
                            Text("Deactivate this Mac")
                            Text("Frees one of your \(record.plan.macs) Macs so you can use the key on another. SkyDrift stops here until a key is entered again.")
                                .font(.caption).foregroundStyle(.secondary)
                        }
                        Spacer()
                        Button("Deactivate…") { confirmDeactivate = true }
                            .disabled(licence.busy)
                    }
                    if let error = licence.error {
                        Text(error).font(.caption).foregroundStyle(.red)
                    }
                }
            } else {
                Section {
                    LicenceEntryView(compact: true)
                }
            }
        }
        .formStyle(.grouped)
        .confirmationDialog("Deactivate SkyDrift on this Mac?", isPresented: $confirmDeactivate) {
            Button("Deactivate", role: .destructive) { licence.deactivate() }
        } message: {
            Text("The snow stops on this Mac. Your key keeps working, and you can enter it here again later.")
        }
    }
}

/// The window shown at launch while SkyDrift has no licence. A menu bar app has no window of its own,
/// so without this a new user would see nothing happen.
final class LicenceWindow {
    static let shared = LicenceWindow()
    private var window: NSWindow?

    func show() {
        if window == nil {
            let hosting = NSHostingController(rootView: LicenceEntryView().padding(24).frame(width: 440))
            let window = NSWindow(contentViewController: hosting)
            window.title = "SkyDrift"
            window.styleMask = [.titled, .closable]
            window.isReleasedWhenClosed = false
            window.center()
            self.window = window
        }
        NSApp.activate(ignoringOtherApps: true)
        window?.makeKeyAndOrderFront(nil)
    }

    func close() {
        window?.close()
    }
}
