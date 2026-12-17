import Foundation

/// The three-day free trial (docs/CHANGE_PLAN.md, 2.2). It starts the first time SkyDrift opens without
/// a key and runs on the clock, open or not. A clock set backwards never gives time back: the latest
/// time seen is kept, and the trial is measured against that. Nothing heavier: a determined person can
/// reset it, and that is accepted.
public enum Trial {
    public static let length: TimeInterval = 3 * 24 * 3600
    /// The one reminder goes this long before the end.
    public static let reminderLead: TimeInterval = 24 * 3600

    public enum State: Equatable, Sendable {
        case notStarted
        case running(remaining: TimeInterval)
        case ended
    }

    /// What is kept between launches, in UserDefaults and the Keychain both.
    public struct Record: Codable, Equatable, Sendable {
        public var startedAt: Date
        /// The latest time this Mac's clock has shown while the trial was known.
        public var latestSeen: Date

        public init(startedAt: Date, latestSeen: Date) {
            self.startedAt = startedAt
            self.latestSeen = max(startedAt, latestSeen)
        }

        public var endsAt: Date { startedAt.addingTimeInterval(Trial.length) }

        /// The record after looking at the clock: the latest time only moves forward.
        public func seen(_ now: Date) -> Record {
            Record(startedAt: startedAt, latestSeen: max(latestSeen, now))
        }

        /// Two copies (UserDefaults and the Keychain) combined: the earlier start and the later clock.
        public static func merged(_ records: [Record?]) -> Record? {
            let present = records.compactMap { $0 }
            guard let start = present.map(\.startedAt).min(),
                  let latest = present.map(\.latestSeen).max() else { return nil }
            return Record(startedAt: start, latestSeen: latest)
        }
    }

    public static func state(now: Date, record: Record?) -> State {
        guard let record else { return .notStarted }
        let effectiveNow = max(now, record.latestSeen)
        let remaining = record.endsAt.timeIntervalSince(effectiveNow)
        return remaining > 0 ? .running(remaining: remaining) : .ended
    }

    public static func state(now: Date, startedAt: Date?) -> State {
        state(now: now, record: startedAt.map { Record(startedAt: $0, latestSeen: $0) })
    }

    /// True once the reminder is due and the trial has not ended.
    public static func reminderDue(now: Date, record: Record?) -> Bool {
        if case .running(let remaining) = state(now: now, record: record) { return remaining <= reminderLead }
        return false
    }

    /// "2 days left", "1 day left", "5 hours left", "less than an hour left".
    public static func remainingText(_ remaining: TimeInterval) -> String {
        let hours = Int((remaining / 3600).rounded(.up))
        if remaining > 24 * 3600 {
            let days = Int((remaining / 86400).rounded(.up))
            return days == 1 ? "1 day left" : "\(days) days left"
        }
        if remaining <= 3600 { return "less than an hour left" }
        return hours == 1 ? "1 hour left" : "\(hours) hours left"
    }
}

/// What the app should do, from the licence and the trial together.
public enum Entitlement: Equatable, Sendable {
    /// A key is active (or offline within the grace period).
    case licensed
    case trial(endsAt: Date)
    /// The trial is over and there is no usable key.
    case trialEnded
    /// A key needs checking with the server before the snow runs.
    case needsCheck

    public var runs: Bool {
        switch self {
        case .licensed, .trial: return true
        case .trialEnded, .needsCheck: return false
        }
    }

    /// `licence` is nil when no key is stored. A key always wins over the trial; a key that stops being
    /// valid (refunded, removed) falls back to whatever is left of the trial.
    public static func decide(licence: LicenceRecord?, now: Date, trial: Trial.Record?) -> Entitlement {
        if let licence {
            return LicencePolicy.isUsable(licence, now: now) ? .licensed : .needsCheck
        }
        switch Trial.state(now: now, record: trial) {
        case .running:
            return .trial(endsAt: trial!.endsAt)
        case .ended, .notStarted:
            return .trialEnded
        }
    }
}

extension LicenceMode {
    /// A Dodo checkout link for a plan, opened from the app. `ref` is stored on the order as metadata so
    /// sales can be counted by where they came from ("app-trial", "app").
    public func checkoutURL(_ plan: LicencePlan, ref: String) -> URL {
        let product = products.first { $0.value == plan }!.key
        let host = self == .live ? "checkout.dodopayments.com" : "test.checkout.dodopayments.com"
        var components = URLComponents()
        components.scheme = "https"
        components.host = host
        components.path = "/buy/\(product)"
        components.queryItems = [
            URLQueryItem(name: "quantity", value: "1"),
            URLQueryItem(name: "redirect_url", value: "https://skydriftmac.app/thanks"),
            URLQueryItem(name: "metadata_ref", value: ref),
        ]
        return components.url!
    }
}

extension LicencePlan {
    /// The price shown in the app. Dodo's checkout shows the buyer's own currency and tax. The Family
    /// Pack moves to $19.99 only once the owner has changed it in Dodo (docs/CHANGE_PLAN.md, 1.1).
    public var price: String {
        switch self {
        case .personal: return "$9.99"
        case .family: return "$29.99"
        }
    }
}
