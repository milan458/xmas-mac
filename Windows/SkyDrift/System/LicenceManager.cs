using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows.Threading;
using CozyKit;

namespace SkyDrift;

/// The licence on this PC (docs/RELEASE_PLAN.md, section 2). Activation sends the key and the PC's name
/// to Dodo, which enforces the 2- or 6-computer limit, counting Macs and PCs alike as instances of the
/// key; after that the key is checked once a week, and a PC that cannot reach Dodo keeps working for
/// 30 days. Nothing else is sent. Twin of LicenceManager.swift.
///
/// The record is kept in a DPAPI-protected file (%APPDATA%\SkyDrift\licence.dat), readable only by this
/// Windows user. The Mac keeps it in UserDefaults because its Keychain prompts on unsigned builds;
/// DPAPI never prompts.
internal sealed class LicenceManager : ServiceObject
{
    public static readonly LicenceManager shared = new();

    public abstract record State
    {
        private State() { }
        /// No key, and the free trial is over.
        public sealed record Unlicensed : State;
        /// No key yet: the three-day trial is running (docs/CHANGE_PLAN.md, 2.2).
        public sealed record Trial(DateTime endsAt) : State;
        public sealed record Active(LicenceRecord record) : State;
        /// The last good check is older than the offline grace period.
        public sealed record NeedsCheck(LicenceRecord record) : State;

        public static readonly State unlicensed = new Unlicensed();
        public static State trial(DateTime endsAt) => new Trial(endsAt);
        public static State active(LicenceRecord record) => new Active(record);
        public static State needsCheck(LicenceRecord record) => new NeedsCheck(record);
    }

    State _state = State.unlicensed;
    public State state { get => _state; private set => Publish(ref _state, value); }
    bool _busy;
    public bool busy { get => _busy; private set => Publish(ref _busy, value); }
    string? _error;
    public string? error { get => _error; set => Publish(ref _error, value); }

    public readonly LicenceMode mode;
    const string storeFile = "licence.dat";
    static readonly byte[] entropy = Encoding.UTF8.GetBytes("app.skydriftmac.skydrift.licence");
    DispatcherTimer? timer;
    DispatcherTimer? trialTimer;
    bool watchingWake;
    static readonly HttpClient session = new() { Timeout = TimeSpan.FromSeconds(20) };

    public bool isActive => state is State.Active;

    /// True while the snow may run: an active key, or the trial.
    public bool runs => state switch
    {
        State.Active or State.Trial => true,
        _ => false,
    };

    /// True once the trial has been started on this PC (so "Your 3 days are up" can be said).
    public bool trialStarted => TrialStore.load() is not null;

    public LicenceRecord? record => state switch
    {
        State.Active a => a.record,
        State.NeedsCheck n => n.record,
        _ => null,
    };

    LicenceManager()
    {
        // The Mac reads SDLicenceMode from Info.plist (set by bundle.sh); here it is the assembly metadata
        // of the same name, set by the release build. Without it, as on the Mac, the build uses test keys.
        var value = typeof(LicenceManager).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "SDLicenceMode")?.Value ?? "test";
        mode = LicenceModeExtensions.from(value) ?? LicenceMode.test;
        if (load() is { } saved && mode.plan(saved.productID) is not null)
        {
            _state = LicencePolicy.isUsable(saved, DateTime.UtcNow) ? State.active(saved) : State.needsCheck(saved);
        }
        else
        {
            // No new trials since 1.2.1 (owner, 17 Dec 2026): a key is needed to run. A trial started
            // under 1.2.0 still runs out its three days.
            updateTrial(startIfNeeded: false);
        }
    }

    /// At launch, then every few hours: checks the key with Dodo when a week has passed.
    public void start()
    {
        checkIfDue();
        timer?.Stop();
        timer = new DispatcherTimer(TimeSpan.FromHours(6), DispatcherPriority.Background, (_, _) => tick(),
                                    Dispatcher.CurrentDispatcher);
        timer.Start();
        if (!watchingWake)
        {
            watchingWake = true;
            // The Mac's didWakeNotification. SystemEvents raises it on its own thread.
            Microsoft.Win32.SystemEvents.PowerModeChanged += (_, e) =>
            {
                if (e.Mode == Microsoft.Win32.PowerModes.Resume) OnMain(tick);
            };
        }
        if (state is State.Trial) updateTrial(startIfNeeded: false);
    }

    void tick()
    {
        if (record is null) updateTrial(startIfNeeded: false);
        else checkIfDue();
    }

    // MARK: Trial

    /// Works out the trial's state without a key: starts it if asked, moves its clock on, sends the
    /// reminder when due, and wakes up again for the reminder or the end.
    void updateTrial(bool startIfNeeded)
    {
        trialTimer?.Stop();
        trialTimer = null;
        var now = DateTime.UtcNow;
        var trial = TrialStore.load();
        if (trial is null && startIfNeeded) trial = new Trial.Record(now, now);
        if (trial is { } current)
        {
            trial = current.seen(now);
            TrialStore.save(trial.Value);
        }
        switch (Entitlement.decide(licence: null, now: now, trial: trial))
        {
            case Entitlement.Trial t:
                if (state != State.trial(t.endsAt)) state = State.trial(t.endsAt);
                if (Trial.state(now, record: trial) is Trial.State.Running running)
                {
                    var remaining = running.remaining;
                    if (Trial.reminderDue(now, record: trial) && !TrialReminder.sent) TrialReminder.send(remaining);
                    // Wake for the reminder if it's still to come, else for the end. A timer can run late
                    // after sleep; the wake handler covers that.
                    var untilReminder = remaining - Trial.reminderLead;
                    var wait = (untilReminder > 0 && !TrialReminder.sent) ? untilReminder : remaining;
                    var dispatcher = App.wpf?.Dispatcher ?? Dispatcher.CurrentDispatcher;
                    var once = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
                    {
                        // DispatcherTimer takes at most int.MaxValue milliseconds (about 24 days).
                        Interval = TimeSpan.FromSeconds(Math.Min(wait + 1, int.MaxValue / 1000.0)),
                    };
                    once.Tick += (_, _) =>
                    {
                        once.Stop();
                        updateTrial(startIfNeeded: false);
                    };
                    once.Start();
                    trialTimer = once;
                }
                break;
            default:
                if (state is not State.Unlicensed) state = State.unlicensed;
                break;
        }
    }

    /// The PC's name as Settings > System > About shows it, sent to Dodo and shown in its list of this
    /// key's computers. Named as on the Mac so the views read the same.
    public static string macName
    {
        get
        {
            unsafe
            {
                var buffer = stackalloc char[256];
                uint size = 256;
                if (Native.GetComputerNameExW(Native.ComputerNameDnsHostname, buffer, ref size) && size > 0)
                    return new string(buffer, 0, (int)size);
            }
            var name = Environment.MachineName;
            return string.IsNullOrEmpty(name) ? "PC" : name;
        }
    }

    // MARK: Activate

    public void activate(string text)
    {
        var key = LicencePolicy.normalise(text);
        if (!LicencePolicy.looksLikeKey(key))
        {
            error = "That doesn't look like a SkyDrift licence key. Dodo Payments showed it after you paid; it looks like 1a2b3c4d-…";
            return;
        }
        busy = true;
        error = null;
        post("licenses/activate", new() { ["license_key"] = key, ["name"] = macName }, result =>
        {
            switch (result)
            {
                case Result.Failure failure:
                    busy = false;
                    error = failure.message;
                    break;
                case Result.Success success:
                    var activation = (success.status is >= 200 and < 300) ? decode<DodoLicenceAPI.Activation>(success.data) : null;
                    if (activation is null)
                    {
                        busy = false;
                        error = DodoLicenceAPI.message(success.status, decode<DodoLicenceAPI.Failure>(success.data));
                        return;
                    }
                    if (activation.product?.product_id is not { } productID || mode.plan(productID) is not { } plan)
                    {
                        // A key for another app: give its seat straight back.
                        post("licenses/deactivate", new() { ["license_key"] = key, ["license_key_instance_id"] = activation.id }, _ => { });
                        busy = false;
                        error = "That key is for a different app, not SkyDrift.";
                        return;
                    }
                    var now = DateTime.UtcNow;
                    var record = new LicenceRecord(key: key, instanceID: activation.id, productID: productID, plan: plan,
                                                   customerEmail: activation.customer?.email, activatedAt: now, lastValidated: now);
                    save(record);
                    busy = false;
                    trialTimer?.Stop();
                    trialTimer = null;
                    state = State.active(record);
                    break;
            }
        });
    }

    // MARK: Check

    public void checkIfDue()
    {
        if (record is not { } current || !(LicencePolicy.needsCheck(current, DateTime.UtcNow) || !isActive)) return;
        check(current);
    }

    /// "Check Now" in the panel when offline too long, and the weekly check.
    public void check(LicenceRecord record)
    {
        if (busy) return;
        busy = true;
        post("licenses/validate", new() { ["license_key"] = record.key, ["license_key_instance_id"] = record.instanceID }, result =>
        {
            busy = false;
            switch (result)
            {
                case Result.Failure failure:
                    // Offline or the server is down: fine until the grace period runs out.
                    if (!LicencePolicy.isUsable(record, DateTime.UtcNow))
                    {
                        state = State.needsCheck(record);
                        error = failure.message;
                    }
                    break;
                case Result.Success success:
                    var validation = (success.status is >= 200 and < 300) ? decode<DodoLicenceAPI.Validation>(success.data) : null;
                    if (validation is not null)
                    {
                        if (validation.valid)
                        {
                            var fresh = record;
                            fresh.lastValidated = DateTime.UtcNow;
                            save(fresh);
                            error = null;
                            state = State.active(fresh);
                        }
                        else
                        {
                            // Refunded, disabled, or this PC was removed from the key.
                            forget();
                            error = "This PC's licence is no longer active. Enter a key to keep using SkyDrift.";
                        }
                    }
                    else if (!LicencePolicy.isUsable(record, DateTime.UtcNow))
                    {
                        state = State.needsCheck(record);
                        error = $"The licence server didn't answer (error {success.status}). Try again in a few minutes.";
                    }
                    break;
            }
        });
    }

    // MARK: Deactivate

    /// Frees this PC's seat so the key can be used on another computer.
    public void deactivate(Action<bool>? completion = null)
    {
        if (record is not { } current) return;
        busy = true;
        error = null;
        post("licenses/deactivate", new() { ["license_key"] = current.key, ["license_key_instance_id"] = current.instanceID }, result =>
        {
            busy = false;
            switch (result)
            {
                case Result.Success success when success.status is >= 200 and < 300 || success.status == 404:
                    // 404: the seat is already gone (removed in the Dodo portal).
                    forget();
                    completion?.Invoke(true);
                    break;
                case Result.Success success:
                    var failure = decode<DodoLicenceAPI.Failure>(success.data);
                    error = failure?.message ?? $"Couldn't deactivate (error {success.status}). Try again.";
                    completion?.Invoke(false);
                    break;
                case Result.Failure failed:
                    error = failed.message;
                    completion?.Invoke(false);
                    break;
            }
        });
    }

    // MARK: Storage and network

    static LicenceRecord? load()
    {
        try
        {
            var path = Path.Combine(ServiceStore.folder, storeFile);
            if (!File.Exists(path)) return null;
            var data = ProtectedData.Unprotect(File.ReadAllBytes(path), entropy, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<LicenceRecord>(data);
        }
        catch (Exception e)
        {
            Log.Write($"Licence unreadable: {e.Message}");
            return null;
        }
    }

    static void save(LicenceRecord record)
    {
        try
        {
            Directory.CreateDirectory(ServiceStore.folder);
            var data = ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(record), entropy, DataProtectionScope.CurrentUser);
            var path = Path.Combine(ServiceStore.folder, storeFile);
            File.WriteAllBytes(path + ".tmp", data);
            File.Move(path + ".tmp", path, overwrite: true);
        }
        catch (Exception e) { Log.Write($"Licence not saved: {e.Message}"); }
    }

    /// The key is gone (refunded, removed, or deactivated here): back to whatever is left of the trial,
    /// which for a PC that never had one is nothing.
    void forget()
    {
        ServiceStore.Delete(storeFile);
        state = State.unlicensed;
        updateTrial(startIfNeeded: false);
    }

    static T? decode<T>(byte[] data) where T : class
    {
        try { return JsonSerializer.Deserialize<T>(data); }
        catch (Exception) { return null; }
    }

    abstract record Result
    {
        public sealed record Success(int status, byte[] data) : Result;
        public sealed record Failure(string message) : Result;
    }

    async void post(string path, Dictionary<string, string> body, Action<Result> completion)
    {
        Result result;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(mode.server, path));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(body));
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            using var response = await session.SendAsync(request).ConfigureAwait(false);
            var data = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            result = new Result.Success((int)response.StatusCode, data);
        }
        catch (Exception e)
        {
            var offline = e is TaskCanceledException
                || (e is HttpRequestException h && h.HttpRequestError is HttpRequestError.NameResolutionError
                    or HttpRequestError.ConnectionError);
            result = new Result.Failure(offline
                ? "Can't reach the licence server. Check your internet connection and try again."
                : $"Couldn't reach the licence server ({e.Message}).");
        }
        OnMain(() => completion(result));
    }
}
