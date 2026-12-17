import AppKit
import CozyKit
import SwiftUI

/// The licence window and the panel when the snow can't run: the trial is over, or a key needs a
/// check. Also Settings > Licence during the trial and without a key.
struct LicenceEntryView: View {
    @ObservedObject var licence = LicenceManager.shared
    @State private var key = ""
    private let compact: Bool

    init(compact: Bool = false) {
        self.compact = compact
    }

    static let giftURL = URL(string: "https://skydriftmac.app/gift")!
    static let supportEmail = "business@inertiaprojects.info"
    /// Stored on the order, so sales started from the app can be counted (docs/CONTENT.md): "app-trial"
    /// from the window after the trial, "app" anywhere else in the app.
    var checkoutRef: String {
        if case .unlicensed = licence.state, licence.trialStarted { return "app-trial" }
        return "app"
    }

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
                HStack {
                    Button {
                        buy(.personal)
                    } label: {
                        Text("Buy · \(LicencePlan.personal.price)").frame(maxWidth: .infinity)
                    }
                    .controlSize(compact ? .regular : .large)
                    .buttonStyle(.borderedProminent)
                    Button {
                        buy(.family)
                    } label: {
                        Text("Family Pack · \(LicencePlan.family.price)").frame(maxWidth: .infinity)
                    }
                    .controlSize(compact ? .regular : .large)
                }
                Text(compact ? "Have a key?" : "Already bought it? Enter your key")
                    .font(.caption)
                    .foregroundStyle(.secondary)
                    .padding(.top, 2)
                HStack {
                    TextField("Licence key", text: $key, prompt: Text("1a2b3c4d-…"))
                        .textFieldStyle(.roundedBorder)
                        .font(.system(.body, design: .monospaced))
                        .onSubmit(activate)
                        .disabled(licence.busy)
                    Button("Activate", action: activate)
                        .disabled(licence.busy || key.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty)
                    if licence.busy { ProgressView().controlSize(.small) }
                }
            }
            if let error = licence.error {
                Text(error)
                    .font(.caption)
                    .foregroundStyle(.red)
                    .fixedSize(horizontal: false, vertical: true)
            }
            Text("Personal covers 2 Macs; the Family Pack up to 6. One payment, no subscription. Lost your key? Write to \(Self.supportEmail).")
                .font(.caption)
                .foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
            Button {
                NSWorkspace.shared.open(Self.giftURL)
            } label: {
                Label("Gift it to a friend", systemImage: "gift")
            }
            .buttonStyle(.link)
            .font(.caption)
        }
        .onAppear {
            // A key copied from Dodo's purchase page or the email is filled in for you.
            if key.isEmpty, let copied = NSPasteboard.general.string(forType: .string),
               LicencePolicy.looksLikeKey(copied) {
                key = LicencePolicy.normalise(copied)
            }
        }
    }

    private var title: String {
        switch licence.state {
        case .needsCheck: return "Check your licence"
        case .trial(let endsAt): return "Free trial: \(Trial.remainingText(endsAt.timeIntervalSinceNow))"
        default:
            if licence.trialStarted { return "Your 3 days are up" }
            return compact ? "Enter your licence key" : "Welcome to SkyDrift"
        }
    }

    private var subtitle: String {
        switch licence.state {
        case .needsCheck:
            return "SkyDrift hasn't been able to check your licence for 30 days. Connect to the internet and check now."
        case .trial:
            return "Everything is unlocked until then. Buy SkyDrift to keep it."
        default:
            return licence.trialStarted
                ? "Thanks for trying SkyDrift. Buy it to bring the snow back; your settings are kept."
                : "Paste the licence key from your purchase, and the snow starts."
        }
    }

    private func buy(_ plan: LicencePlan) {
        NSWorkspace.shared.open(licence.mode.checkoutURL(plan, ref: checkoutRef))
    }

    private func activate() {
        licence.activate(key)
    }
}

/// The quiet trial line at the top of the menu panel: "Free trial: 2 days left · Buy for $9.99".
struct TrialLine: View {
    let endsAt: Date
    @ObservedObject var licence = LicenceManager.shared

    var body: some View {
        TimelineView(.periodic(from: .now, by: 60)) { context in
            HStack(spacing: 4) {
                Text("Free trial: \(Trial.remainingText(endsAt.timeIntervalSince(context.date)))")
                    .foregroundStyle(.secondary)
                Text("·").foregroundStyle(.tertiary)
                Button("Buy for \(LicencePlan.personal.price)") {
                    NSWorkspace.shared.open(licence.mode.checkoutURL(.personal, ref: "app"))
                }
                .buttonStyle(.link)
                Spacer()
            }
            .font(.caption)
        }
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

/// The window shown when the trial ends without a key, or a key needs checking. A menu bar app has no
/// window of its own, so without this the snow would just stop with no word why.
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
