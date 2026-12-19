using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CozyKit;

namespace SkyDrift;

/// Where the trial's start is kept: a plain JSON file (the Mac's UserDefaults) and a DPAPI-protected
/// copy (the Mac's Keychain) both, and the earlier start wins, so deleting the app's preferences doesn't
/// restart the trial. Deliberately no heavier than that (docs/CHANGE_PLAN.md, 2.2). Twin of
/// TrialStore.swift.
internal static class TrialStore
{
    /// The UserDefaults stand-in: %APPDATA%\SkyDrift\trial.json.
    const string defaultsFile = "trial.json";
    /// The Keychain stand-in: %APPDATA%\SkyDrift\trial.dat, readable only by this Windows user.
    const string protectedFile = "trial.dat";
    static readonly byte[] entropy = Encoding.UTF8.GetBytes("app.skydriftmac.skydrift.trial");
    /// The protected copy's clock is moved on at most this often, to keep writes rare.
    const double keychainStep = 6 * 3600;

    static Trial.Record? keychainCopy;
    static bool keychainLoaded;

    internal sealed class Defaults
    {
        public Trial.Record? trial { get; set; }
        public bool trialReminderSent { get; set; }
    }

    public static Trial.Record? load() => Trial.Record.merged([fromDefaults(), fromKeychain()]);

    public static void save(Trial.Record record)
    {
        var defaults = ServiceStore.Load<Defaults>(defaultsFile) ?? new Defaults();
        defaults.trial = record;
        ServiceStore.Save(defaultsFile, defaults);
        var stored = fromKeychain();
        if (stored?.startedAt != record.startedAt
            || (record.latestSeen - (stored?.latestSeen ?? DateTime.MinValue)).TotalSeconds > keychainStep)
        {
            writeKeychain(record);
        }
    }

    static Trial.Record? fromDefaults() => ServiceStore.Load<Defaults>(defaultsFile)?.trial;

    // MARK: The protected copy

    static Trial.Record? fromKeychain()
    {
        if (keychainLoaded) return keychainCopy;
        keychainLoaded = true;
        try
        {
            var path = Path.Combine(ServiceStore.folder, protectedFile);
            if (!File.Exists(path)) return null;
            var data = ProtectedData.Unprotect(File.ReadAllBytes(path), entropy, DataProtectionScope.CurrentUser);
            keychainCopy = JsonSerializer.Deserialize<Trial.Record>(data);
        }
        catch (Exception)
        {
            // Another user's copy, or a damaged file: as on the Mac, a copy that can't be read is ignored.
            keychainCopy = null;
        }
        return keychainCopy;
    }

    static void writeKeychain(Trial.Record record)
    {
        try
        {
            Directory.CreateDirectory(ServiceStore.folder);
            var data = ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(record), entropy, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(Path.Combine(ServiceStore.folder, protectedFile), data);
            keychainCopy = record;
        }
        catch (Exception e) { Log.Write($"Trial copy not saved: {e.Message}"); }
    }

    internal static bool reminderSent
    {
        get => ServiceStore.Load<Defaults>(defaultsFile)?.trialReminderSent ?? false;
        set
        {
            var defaults = ServiceStore.Load<Defaults>(defaultsFile) ?? new Defaults();
            defaults.trialReminderSent = value;
            ServiceStore.Save(defaultsFile, defaults);
        }
    }
}

/// The one reminder, a day before the trial ends. On the Mac it is a notification; on Windows the
/// integrator shows it (a balloon from the tray icon) by setting `show`. If nothing is set, there is no
/// reminder, as on a Mac that refused notifications.
internal static class TrialReminder
{
    /// (title, body). Set by whoever owns the tray icon.
    public static Action<string, string>? show { get; set; }

    public static bool sent => TrialStore.reminderSent;

    public static void send(double remaining)
    {
        TrialStore.reminderSent = true;
        show?.Invoke($"SkyDrift: {Trial.remainingText(remaining)} in your free trial",
                     $"Buy SkyDrift for {LicencePlan.personal.price} ({LicencePlan.personal.macs} computers) to keep the snow falling.");
    }
}
