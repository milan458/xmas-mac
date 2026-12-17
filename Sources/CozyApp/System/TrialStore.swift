import AppKit
import CozyKit
import Foundation
import Security
import UserNotifications

/// Where the trial's start is kept: UserDefaults and the Keychain both, and the earlier start wins, so
/// deleting the app's preferences doesn't restart the trial. Deliberately no heavier than that
/// (docs/CHANGE_PLAN.md, 2.2).
enum TrialStore {
    private static let defaultsKey = "trial"
    private static let service = "app.skydriftmac.skydrift.trial"
    private static let account = "trial"
    /// The Keychain copy's clock is moved on at most this often, to keep writes rare.
    private static let keychainStep: TimeInterval = 6 * 3600

    private static var keychainCopy: Trial.Record?
    private static var keychainLoaded = false

    static func load() -> Trial.Record? {
        Trial.Record.merged([fromDefaults(), fromKeychain()])
    }

    static func save(_ record: Trial.Record) {
        if let data = try? JSONEncoder().encode(record) {
            UserDefaults.standard.set(data, forKey: defaultsKey)
        }
        let stored = fromKeychain()
        if stored?.startedAt != record.startedAt
            || record.latestSeen.timeIntervalSince(stored?.latestSeen ?? .distantPast) > keychainStep {
            writeKeychain(record)
        }
    }

    private static func fromDefaults() -> Trial.Record? {
        guard let data = UserDefaults.standard.data(forKey: defaultsKey) else { return nil }
        return try? JSONDecoder().decode(Trial.Record.self, from: data)
    }

    // MARK: Keychain

    /// A query that never shows a password prompt: a build signed differently from the one that saved
    /// the item (a local test build) simply can't read it, which is fine.
    private static func query() -> [String: Any] {
        [kSecClass as String: kSecClassGenericPassword,
         kSecAttrService as String: service,
         kSecAttrAccount as String: account,
         kSecUseAuthenticationUI as String: kSecUseAuthenticationUIFail]
    }

    private static func fromKeychain() -> Trial.Record? {
        if keychainLoaded { return keychainCopy }
        keychainLoaded = true
        var q = query()
        q[kSecReturnData as String] = true
        q[kSecMatchLimit as String] = kSecMatchLimitOne
        var result: CFTypeRef?
        guard SecItemCopyMatching(q as CFDictionary, &result) == errSecSuccess, let data = result as? Data else {
            return nil
        }
        keychainCopy = try? JSONDecoder().decode(Trial.Record.self, from: data)
        return keychainCopy
    }

    private static func writeKeychain(_ record: Trial.Record) {
        guard let data = try? JSONEncoder().encode(record) else { return }
        var status = SecItemUpdate(query() as CFDictionary, [kSecValueData as String: data] as CFDictionary)
        if status == errSecItemNotFound {
            var add = query()
            add[kSecValueData as String] = data
            add[kSecAttrLabel as String] = "SkyDrift trial"
            status = SecItemAdd(add as CFDictionary, nil)
        }
        if status == errSecSuccess {
            keychainCopy = record
        }
    }
}

/// The one reminder, a day before the trial ends. Permission is asked for only then; if it's refused,
/// there is no reminder.
enum TrialReminder {
    private static let sentKey = "trialReminderSent"

    static var sent: Bool { UserDefaults.standard.bool(forKey: sentKey) }

    static func send(remaining: TimeInterval) {
        UserDefaults.standard.set(true, forKey: sentKey)
        // `swift run` has no app bundle, and the notification centre needs one.
        guard Bundle.main.bundleURL.pathExtension == "app" else { return }
        let center = UNUserNotificationCenter.current()
        center.requestAuthorization(options: [.alert]) { granted, _ in
            guard granted else { return }
            let content = UNMutableNotificationContent()
            content.title = "SkyDrift: \(Trial.remainingText(remaining)) in your free trial"
            content.body = "Buy SkyDrift for \(LicencePlan.personal.price) (2 Macs) to keep the snow falling."
            center.add(UNNotificationRequest(identifier: "trial-reminder", content: content, trigger: nil))
        }
    }
}
