import Foundation

/// SkyDrift's licences, sold through Dodo Payments (docs/RELEASE_PLAN.md, section 2): Personal for
/// 2 Macs and the Family Pack for up to 6. Dodo counts the Macs; this decides which keys are ours, when
/// to check a key again, and how long a Mac can stay offline.
public enum LicencePlan: String, Codable, CaseIterable, Sendable {
    case personal, family

    public var title: String {
        switch self {
        case .personal: return "Personal"
        case .family: return "Family Pack"
        }
    }

    public var macs: Int {
        switch self {
        case .personal: return 2
        case .family: return 6
        }
    }
}

/// Which Dodo server and products a build uses. Test-mode keys only work against the test server, so
/// the two are never mixed. The mode is set per build (SDLicenceMode in Info.plist, from bundle.sh).
public enum LicenceMode: String, Sendable {
    case test, live

    public var server: URL {
        switch self {
        case .test: return URL(string: "https://test.dodopayments.com")!
        case .live: return URL(string: "https://live.dodopayments.com")!
        }
    }

    /// SkyDrift's products in this mode. A key for any other product of the same Dodo business (another
    /// app) is refused.
    public var products: [String: LicencePlan] {
        switch self {
        case .test:
            return ["pdt_0Nu0Z7eOD01UIhPcVsqR8": .personal, "pdt_0Nu0Z7iEDpKAxc4sCWdti": .family]
        case .live:
            // Filled in when the live products are made (docs/RELEASE_PLAN.md, section 2).
            return [:]
        }
    }

    public func plan(forProduct id: String) -> LicencePlan? { products[id] }
}

/// A key activated on this Mac.
public struct LicenceRecord: Codable, Equatable, Sendable {
    public var key: String
    public var instanceID: String
    public var productID: String
    public var plan: LicencePlan
    public var customerEmail: String?
    public var activatedAt: Date
    /// Last time Dodo said the key is valid for this Mac.
    public var lastValidated: Date

    public init(key: String, instanceID: String, productID: String, plan: LicencePlan, customerEmail: String?,
                activatedAt: Date, lastValidated: Date) {
        self.key = key
        self.instanceID = instanceID
        self.productID = productID
        self.plan = plan
        self.customerEmail = customerEmail
        self.activatedAt = activatedAt
        self.lastValidated = lastValidated
    }

    /// The end of the key, for Settings: "…3F43".
    public var shortKey: String { "…" + key.suffix(4).uppercased() }
}

public enum LicencePolicy {
    /// How often the key is checked with Dodo.
    public static let checkEvery: TimeInterval = 7 * 24 * 3600
    /// How long a Mac that cannot reach Dodo keeps working after the last good check.
    public static let offlineGrace: TimeInterval = 30 * 24 * 3600
    /// Clock slack: a last check a little in the future (clocks differ) is fine; far in the future is not.
    static let futureSlack: TimeInterval = 24 * 3600

    /// The key as pasted: spaces, line breaks and quotes around it removed.
    public static func normalise(_ text: String) -> String {
        text.trimmingCharacters(in: .whitespacesAndNewlines.union(CharacterSet(charactersIn: "\"'“”‘’<>")))
    }

    /// Dodo keys look like a UUID: 8-4-4-4-12 letters and digits.
    public static func looksLikeKey(_ text: String) -> Bool {
        let parts = normalise(text).split(separator: "-", omittingEmptySubsequences: false)
        guard parts.map(\.count) == [8, 4, 4, 4, 12] else { return false }
        return parts.allSatisfy { $0.allSatisfy { $0.isASCII && ($0.isLetter || $0.isNumber) } }
    }

    /// True when it is time to ask Dodo again.
    public static func needsCheck(_ record: LicenceRecord, now: Date) -> Bool {
        let age = now.timeIntervalSince(record.lastValidated)
        return age >= checkEvery || age < -futureSlack
    }

    /// True while the app may run on this record without a fresh check.
    public static func isUsable(_ record: LicenceRecord, now: Date) -> Bool {
        let age = now.timeIntervalSince(record.lastValidated)
        return age < offlineGrace && age >= -futureSlack
    }

    /// Days left before an offline Mac must check in, for the panel's warning.
    public static func daysLeft(_ record: LicenceRecord, now: Date) -> Int {
        let left = offlineGrace - now.timeIntervalSince(record.lastValidated)
        return max(0, Int((left / 86400).rounded(.down)))
    }
}

/// Dodo's answers, decoded (the public licence endpoints: activate, validate, deactivate).
public enum DodoLicenceAPI {
    public struct Activation: Decodable, Equatable, Sendable {
        public struct Product: Decodable, Equatable, Sendable {
            public let product_id: String
            public let name: String?
        }
        public struct Customer: Decodable, Equatable, Sendable {
            public let email: String?
        }
        public let id: String
        public let license_key_id: String?
        public let name: String?
        public let product: Product?
        public let customer: Customer?
    }

    public struct Validation: Decodable, Equatable, Sendable {
        public let valid: Bool
    }

    public struct Failure: Decodable, Equatable, Sendable {
        public let code: String?
        public let message: String?
    }

    /// What to tell the user when activation fails.
    public static func message(status: Int, failure: Failure?) -> String {
        switch failure?.code {
        case "LICENSE_KEY_LIMIT_REACHED":
            return "This key is already in use on all the Macs it covers. Deactivate it on one of them (Settings > Licence), or write to us."
        case "NOT_FOUND":
            return "That key wasn't found. Check it against the email from Dodo Payments."
        default:
            break
        }
        switch status {
        case 404: return "That key wasn't found. Check it against the email from Dodo Payments."
        case 422, 400: return failure?.message ?? "That key can't be activated."
        case 429: return "Too many tries. Wait a minute and try again."
        case 500...599: return "The licence server is having trouble. Try again in a few minutes."
        default: return failure?.message ?? "Couldn't activate the key (error \(status))."
        }
    }
}
