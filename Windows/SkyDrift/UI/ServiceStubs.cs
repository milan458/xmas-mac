// TEMPORARY: deleted at integration.
//
// Minimal stand-ins for the services the UI reads, with the Mac's class and member names, so the UI
// builds while the services are ported in parallel. Only the members the UI uses are here. Each
// returns a harmless default and does nothing. Delete this file once the real ports are in.
using System.Windows.Media;
using CozyKit;

namespace SkyDrift;

internal sealed class LicenceManager
{
    public static readonly LicenceManager shared = new();

    public abstract record State
    {
        private State() { }
        public sealed record Unlicensed : State;
        public sealed record Trial(DateTime endsAt) : State;
        public sealed record Active(LicenceRecord record) : State;
        public sealed record NeedsCheck(LicenceRecord record) : State;
        public static readonly State unlicensed = new Unlicensed();
    }

    public State state { get; private set; } = new State.Trial(DateTime.UtcNow.AddDays(3));
    public bool busy { get; private set; }
    public string? error { get; set; }
    public LicenceMode mode => LicenceMode.test;
    public bool runs => state is State.Active or State.Trial;
    public bool trialStarted => true;
    public LicenceRecord? record => state switch
    {
        State.Active a => a.record,
        State.NeedsCheck n => n.record,
        _ => null,
    };
    public static string macName => Environment.MachineName;
    public void activate(string text) { }
    public void check(LicenceRecord record) { }
    public void deactivate(Action<bool>? completion = null) => completion?.Invoke(false);
}

internal sealed class Updater
{
    public static readonly Updater shared = new();
    public bool canCheck => false;
    public bool isAvailable => false;
    public void checkForUpdates() { }
    public bool automaticallyChecks { get; set; }
    public bool automaticallyDownloads { get; set; }
    public DateTime? lastChecked => null;
    public string currentVersion => App.version;
}

internal sealed class Wallpapers
{
    public static readonly Wallpapers shared = new();

    public readonly record struct Scene(string id, string title)
    {
        public Season season => SeasonExtensions.from(id.Split('_')[0]) ?? Season.winter;
    }

    public static readonly List<Scene> scenes = new()
    {
        new("winter_village", "Snowy village"),
        new("winter_cabin", "Cabin under the northern lights"),
        new("winter_lake", "Frozen lake by moonlight"),
        new("winter_square", "Christmas tree in the square"),
        new("winter_valley", "Mountain valley at dusk"),
        new("winter_lanterns", "Lantern path in the forest"),
        new("spring_cottage", "Spring cottage and orchard"),
        new("spring_lake", "Blossom lake at dawn"),
        new("summer_meadow", "Summer meadow at dusk"),
        new("summer_beach", "Beach at sunset"),
        new("autumn_lane", "Autumn lane"),
        new("autumn_farm", "Farmhouse under a harvest moon"),
    };

    public string? current { get; private set; }
    public string? lastError { get; private set; }
    public bool available => false;
    public string title(string? id) => scenes.FirstOrDefault(s => s.id == id).title ?? "Your own";
    public void apply(string id) { }
    public void restore() { }
    public ImageSource? thumbnail(string id, double width = 48) => null;
}

internal sealed class WeatherService
{
    public static readonly WeatherService shared = new();

    public abstract record Status
    {
        private Status() { }
        public sealed record Idle : Status;
        public sealed record Locating : Status;
        public sealed record Denied : Status;
        public sealed record Loading : Status;
        public sealed record Ready(WeatherState state) : Status;
        public sealed record Failed(string message) : Status;
        public static readonly Status idle = new Idle();
    }

    public Status status { get; private set; } = Status.idle;
    public string source { get; private set; } = "MET Norway";
    public string? place { get; private set; }
    public void retry() { }
}

internal sealed class SnowScheduler
{
    public static readonly SnowScheduler shared = new();
    public string? quietReason { get; private set; }
    public DateTime? focusStartedAt { get; private set; }
    public bool focusRunning => focusStartedAt is not null;
    public void toggleFocus() => focusStartedAt = focusStartedAt is null ? DateTime.UtcNow : null;
}

internal sealed class CallMonitor
{
    public static readonly CallMonitor shared = new();
    public bool cameraInUse { get; private set; }
    public bool microphoneInUse { get; private set; }
    public bool inCall => cameraInUse || microphoneInUse;
}

internal sealed class CostMonitor
{
    public static readonly CostMonitor shared = new();
    public string line { get; private set; } = "Measuring…";
}

internal static class LoginItem
{
    public static bool isEnabled => false;
    public static bool needsApproval => false;
    public static string? set(bool enabled) => null;
}

internal sealed class ScreenSaverInstaller
{
    public static readonly ScreenSaverInstaller shared = new();
    public enum State { unavailable, notInstalled, outdated, installed }
    public State state { get; private set; } = State.unavailable;
    public string? message { get; private set; }
    public void refresh() { }
    public bool install() => false;
    public void uninstall() { }
    public void openSystemSettings() { }
    public void startNow() { }
}

internal enum FolderStyle { snowy, gift, ginger, ice, sweater, cabin }

internal static class FolderStyleExtensions
{
    static readonly FolderStyle[] cases = Enum.GetValues<FolderStyle>();

    extension(FolderStyle s)
    {
        public string rawValue => s.ToString();
        public string title => s switch
        {
            FolderStyle.snowy => "Snowy",
            FolderStyle.gift => "Gift-wrapped",
            FolderStyle.ginger => "Gingerbread",
            FolderStyle.ice => "Frosted ice",
            FolderStyle.sweater => "Christmas jumper",
            _ => "Snowy cabin",
        };
    }

    extension(FolderStyle)
    {
        public static IReadOnlyList<FolderStyle> allCases => cases;
    }
}

internal sealed class FolderIcons
{
    public static readonly FolderIcons shared = new();
    public Dictionary<string, FolderStyle> dressed { get; private set; } = new();
    public bool autoDressDesktop { get; set; }
    public FolderStyle autoStyle { get; set; } = FolderStyle.snowy;
    public bool restoreAfterHolidays { get; set; } = true;
    public DateTime restoreDate { get; set; } = DateTime.Today.AddDays(18);
    /// The folders that could not be changed.
    public List<string> dress(IEnumerable<string> paths, FolderStyle style) => new();
    public (int done, int failed) dressHomeFolders(FolderStyle style) => (0, 0);
    public void restore(string path) { }
    public void restoreAll() { }
}

internal static class Diagnostics
{
    public static void copyToPasteboard() { }
}

internal sealed class RemoteControl
{
    public static readonly RemoteControl shared = new();
    public bool focusFilterPaused { get; private set; }
}

/// HotKeys.swift's `Shortcut`.
internal enum Shortcut { santa = 1, fox, drive, plough, lights, snowman, gingerbread, fight, music, snow, focus }

internal static class ShortcutExtensions
{
    static readonly Shortcut[] cases = Enum.GetValues<Shortcut>();

    extension(Shortcut)
    {
        public static IReadOnlyList<Shortcut> allCases => cases;
        public static string modifiersSymbol => "Ctrl+Alt+Win+";
        public static Dictionary<string, string> keys(IReadOnlyDictionary<string, string>? chosen = null) =>
            HotKeyLetters.resolve(cases.ToDictionary(c => c.name, c => c.defaultKey),
                                  chosen ?? AppSettings.shared.hotKeyLetters);
    }

    extension(Shortcut s)
    {
        public string name => s.ToString();
        public string defaultKey => s switch
        {
            Shortcut.santa => "S", Shortcut.fox => "F", Shortcut.drive => "D", Shortcut.plough => "P",
            Shortcut.lights => "L", Shortcut.snowman => "B", Shortcut.gingerbread => "G", Shortcut.fight => "T",
            Shortcut.music => "M", Shortcut.snow => "X", _ => "O",
        };
        public string title => s.ToString();
        public string label => Shortcut.keys().TryGetValue(s.name, out var key) ? Shortcut.modifiersSymbol + key : "";
    }
}
