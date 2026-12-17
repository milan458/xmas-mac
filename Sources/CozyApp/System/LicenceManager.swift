import AppKit
import Combine
import CozyKit
import SystemConfiguration

/// The licence on this Mac (docs/RELEASE_PLAN.md, section 2). Activation sends the key and the Mac's name
/// to Dodo, which enforces the 2- or 6-Mac limit; after that the key is checked once a week, and a Mac
/// that cannot reach Dodo keeps working for 30 days. Nothing else is sent.
///
/// The record is kept in UserDefaults rather than the Keychain: the Keychain asks for the login password
/// whenever an unsigned test build changes, and a key here is no easier to share than the email it came in.
final class LicenceManager: ObservableObject {
    static let shared = LicenceManager()

    enum State: Equatable {
        /// No key, and the free trial is over.
        case unlicensed
        /// No key yet: the three-day trial is running (docs/CHANGE_PLAN.md, 2.2).
        case trial(endsAt: Date)
        case active(LicenceRecord)
        /// The last good check is older than the offline grace period.
        case needsCheck(LicenceRecord)
    }

    @Published private(set) var state: State = .unlicensed
    @Published private(set) var busy = false
    @Published var error: String?

    let mode: LicenceMode
    private let defaultsKey = "licence"
    private var timer: Timer?
    private var trialTimer: Timer?
    private let session: URLSession = {
        let config = URLSessionConfiguration.ephemeral
        config.timeoutIntervalForRequest = 20
        config.waitsForConnectivity = false
        return URLSession(configuration: config)
    }()

    var isActive: Bool { if case .active = state { return true } else { return false } }

    /// True while the snow may run: an active key, or the trial.
    var runs: Bool {
        switch state {
        case .active, .trial: return true
        case .unlicensed, .needsCheck: return false
        }
    }

    /// True once the trial has been started on this Mac (so "Your 3 days are up" can be said).
    var trialStarted: Bool { TrialStore.load() != nil }

    var record: LicenceRecord? {
        switch state {
        case .unlicensed, .trial: return nil
        case .active(let record), .needsCheck(let record): return record
        }
    }

    private init() {
        let value = (Bundle.main.object(forInfoDictionaryKey: "SDLicenceMode") as? String) ?? "test"
        mode = LicenceMode(rawValue: value) ?? .test
        if let data = UserDefaults.standard.data(forKey: defaultsKey),
           let saved = try? JSONDecoder().decode(LicenceRecord.self, from: data),
           mode.plan(forProduct: saved.productID) != nil {
            state = LicencePolicy.isUsable(saved, now: Date()) ? .active(saved) : .needsCheck(saved)
        } else {
            // No new trials since 1.2.1 (owner, 17 Dec 2026): a key is needed to run. A trial started
            // under 1.2.0 still runs out its three days.
            updateTrial(startIfNeeded: false)
        }
    }

    /// At launch, then every few hours: checks the key with Dodo when a week has passed.
    func start() {
        checkIfDue()
        timer = Timer.scheduledTimer(withTimeInterval: 6 * 3600, repeats: true) { [weak self] _ in self?.tick() }
        timer?.tolerance = 600
        NSWorkspace.shared.notificationCenter.addObserver(forName: NSWorkspace.didWakeNotification, object: nil,
                                                          queue: .main) { [weak self] _ in self?.tick() }
        if case .trial = state { updateTrial(startIfNeeded: false) }
    }

    private func tick() {
        if record == nil {
            updateTrial(startIfNeeded: false)
        } else {
            checkIfDue()
        }
    }

    // MARK: Trial

    /// Works out the trial's state without a key: starts it if asked, moves its clock on, sends the
    /// reminder when due, and wakes up again for the reminder or the end.
    private func updateTrial(startIfNeeded: Bool) {
        trialTimer?.invalidate()
        trialTimer = nil
        let now = Date()
        var trial = TrialStore.load()
        if trial == nil, startIfNeeded {
            trial = Trial.Record(startedAt: now, latestSeen: now)
        }
        if let current = trial {
            trial = current.seen(now)
            TrialStore.save(trial!)
        }
        switch Entitlement.decide(licence: nil, now: now, trial: trial) {
        case .trial(let endsAt):
            if state != .trial(endsAt: endsAt) { state = .trial(endsAt: endsAt) }
            if case .running(let remaining) = Trial.state(now: now, record: trial) {
                if Trial.reminderDue(now: now, record: trial), !TrialReminder.sent {
                    TrialReminder.send(remaining: remaining)
                }
                // Wake for the reminder if it's still to come, else for the end. A timer can run late
                // after sleep; the wake observer covers that.
                let untilReminder = remaining - Trial.reminderLead
                let wait = (untilReminder > 0 && !TrialReminder.sent) ? untilReminder : remaining
                let timer = Timer(timeInterval: wait + 1, repeats: false) { [weak self] _ in
                    self?.updateTrial(startIfNeeded: false)
                }
                timer.tolerance = 30
                RunLoop.main.add(timer, forMode: .common)
                trialTimer = timer
            }
        default:
            if state != .unlicensed { state = .unlicensed }
        }
    }

    /// The name in System Settings > General > Sharing, shown in Dodo's list of this key's Macs.
    static var macName: String {
        (SCDynamicStoreCopyComputerName(nil, nil) as String?) ?? "Mac"
    }

    // MARK: Activate

    func activate(_ text: String) {
        let key = LicencePolicy.normalise(text)
        guard LicencePolicy.looksLikeKey(key) else {
            error = "That doesn't look like a SkyDrift licence key. Dodo Payments showed it after you paid; it looks like 1a2b3c4d-…"
            return
        }
        busy = true
        error = nil
        post("licenses/activate", body: ["license_key": key, "name": Self.macName]) { [weak self] result in
            guard let self else { return }
            switch result {
            case .failure(let message):
                self.busy = false
                self.error = message
            case .success(let status, let data):
                guard (200..<300).contains(status),
                      let activation = try? JSONDecoder().decode(DodoLicenceAPI.Activation.self, from: data) else {
                    self.busy = false
                    let failure = try? JSONDecoder().decode(DodoLicenceAPI.Failure.self, from: data)
                    self.error = DodoLicenceAPI.message(status: status, failure: failure)
                    return
                }
                guard let productID = activation.product?.product_id, let plan = self.mode.plan(forProduct: productID) else {
                    // A key for another app: give its seat straight back.
                    self.post("licenses/deactivate", body: ["license_key": key, "license_key_instance_id": activation.id]) { _ in }
                    self.busy = false
                    self.error = "That key is for a different app, not SkyDrift."
                    return
                }
                let now = Date()
                let record = LicenceRecord(key: key, instanceID: activation.id, productID: productID, plan: plan,
                                           customerEmail: activation.customer?.email, activatedAt: now, lastValidated: now)
                self.save(record)
                self.busy = false
                self.trialTimer?.invalidate()
                self.trialTimer = nil
                self.state = .active(record)
            }
        }
    }

    // MARK: Check

    func checkIfDue() {
        guard let record, LicencePolicy.needsCheck(record, now: Date()) || !isActive else { return }
        check(record)
    }

    /// "Check Now" in the panel when offline too long, and the weekly check.
    func check(_ record: LicenceRecord) {
        guard !busy else { return }
        busy = true
        post("licenses/validate", body: ["license_key": record.key, "license_key_instance_id": record.instanceID]) { [weak self] result in
            guard let self else { return }
            self.busy = false
            switch result {
            case .failure(let message):
                // Offline or the server is down: fine until the grace period runs out.
                if !LicencePolicy.isUsable(record, now: Date()) {
                    self.state = .needsCheck(record)
                    self.error = message
                }
            case .success(let status, let data):
                if (200..<300).contains(status),
                   let validation = try? JSONDecoder().decode(DodoLicenceAPI.Validation.self, from: data) {
                    if validation.valid {
                        var fresh = record
                        fresh.lastValidated = Date()
                        self.save(fresh)
                        self.error = nil
                        self.state = .active(fresh)
                    } else {
                        // Refunded, disabled, or this Mac was removed from the key.
                        self.forget()
                        self.error = "This Mac's licence is no longer active. Enter a key to keep using SkyDrift."
                    }
                } else if !LicencePolicy.isUsable(record, now: Date()) {
                    self.state = .needsCheck(record)
                    self.error = "The licence server didn't answer (error \(status)). Try again in a few minutes."
                }
            }
        }
    }

    // MARK: Deactivate

    /// Frees this Mac's seat so the key can be used on another Mac.
    func deactivate(completion: @escaping (Bool) -> Void = { _ in }) {
        guard let record else { return }
        busy = true
        error = nil
        post("licenses/deactivate", body: ["license_key": record.key, "license_key_instance_id": record.instanceID]) { [weak self] result in
            guard let self else { return }
            self.busy = false
            switch result {
            case .success(let status, _) where (200..<300).contains(status) || status == 404:
                // 404: the seat is already gone (removed in the Dodo portal).
                self.forget()
                completion(true)
            case .success(let status, let data):
                let failure = try? JSONDecoder().decode(DodoLicenceAPI.Failure.self, from: data)
                self.error = failure?.message ?? "Couldn't deactivate (error \(status)). Try again."
                completion(false)
            case .failure(let message):
                self.error = message
                completion(false)
            }
        }
    }

    // MARK: Storage and network

    private func save(_ record: LicenceRecord) {
        if let data = try? JSONEncoder().encode(record) {
            UserDefaults.standard.set(data, forKey: defaultsKey)
        }
    }

    /// The key is gone (refunded, removed, or deactivated here): back to whatever is left of the trial,
    /// which for a Mac that never had one is nothing.
    private func forget() {
        UserDefaults.standard.removeObject(forKey: defaultsKey)
        state = .unlicensed
        updateTrial(startIfNeeded: false)
    }

    private enum Result {
        case success(status: Int, data: Data)
        case failure(String)
    }

    private func post(_ path: String, body: [String: String], completion: @escaping (Result) -> Void) {
        var request = URLRequest(url: mode.server.appendingPathComponent(path))
        request.httpMethod = "POST"
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        request.setValue("application/json", forHTTPHeaderField: "Accept")
        request.httpBody = try? JSONSerialization.data(withJSONObject: body)
        session.dataTask(with: request) { data, response, error in
            let result: Result
            if let http = response as? HTTPURLResponse {
                result = .success(status: http.statusCode, data: data ?? Data())
            } else {
                let offline = (error as? URLError).map { [.notConnectedToInternet, .networkConnectionLost, .timedOut,
                                                           .cannotFindHost, .cannotConnectToHost].contains($0.code) } ?? false
                result = .failure(offline
                    ? "Can't reach the licence server. Check your internet connection and try again."
                    : "Couldn't reach the licence server (\(error?.localizedDescription ?? "unknown error")).")
            }
            DispatchQueue.main.async { completion(result) }
        }.resume()
    }
}
