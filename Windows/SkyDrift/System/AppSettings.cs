using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using CozyKit;

namespace SkyDrift;

/// User settings, saved as JSON in %APPDATA%\SkyDrift\settings.json. Twin of AppSettings.swift: the same
/// names, keys and defaults. `PropertyChanged` serves WPF bindings; `Changed` fires once after any
/// change, like `objectWillChange` hopping to the next run loop pass on the Mac.
internal sealed class AppSettings : INotifyPropertyChanged
{
    public static readonly AppSettings shared = new(DefaultPath);

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SkyDrift", "settings.json");

    public event PropertyChangedEventHandler? PropertyChanged;
    /// After any setting changes (coalesced to once per dispatcher pass when a dispatcher runs).
    public event Action? Changed;

    readonly string? path;
    readonly JsonObject values;
    System.Windows.Threading.DispatcherOperation? pendingChanged;
    System.Windows.Threading.DispatcherTimer? saveTimer;

    public AppSettings(string? path)
    {
        this.path = path;
        values = Load(path);
        // First run: a guess from the time zone, as the Mac registers it.
        if (!values.ContainsKey(nameof(southernHemisphere)))
            values[nameof(southernHemisphere)] = Season.guessSouthernHemisphere(IanaTimeZone);
    }

    /// The local time zone as an IANA name ("Australia/Sydney"); Windows names its zones differently.
    public static string IanaTimeZone =>
        TimeZoneInfo.TryConvertWindowsIdToIanaId(TimeZoneInfo.Local.Id, out var iana) ? iana : TimeZoneInfo.Local.Id;

    static JsonObject Load(string? path)
    {
        try
        {
            if (path is not null && File.Exists(path) && JsonNode.Parse(File.ReadAllText(path)) is JsonObject o) return o;
        }
        catch (Exception e) { Log.Write($"Settings unreadable, starting fresh: {e.Message}"); }
        return new JsonObject();
    }

    // MARK: Storage

    T Get<T>(T fallback, [CallerMemberName] string key = "")
    {
        try
        {
            if (values[key] is JsonNode node) return node.GetValue<T>();
        }
        catch (Exception) { }
        return fallback;
    }

    void Set<T>(T value, [CallerMemberName] string key = "")
    {
        var old = values[key];
        var node = JsonValue.Create(value);
        if (old is not null && node is not null && JsonNode.DeepEquals(old, node)) return;
        values[key] = node;
        Changes(key);
    }

    string GetString(string fallback, [CallerMemberName] string key = "") => Get(fallback, key);

    List<string> GetList([CallerMemberName] string key = "") =>
        values[key] is JsonArray a ? a.Select(n => n?.GetValue<string>() ?? "").ToList() : new();

    void SetList(List<string> value, [CallerMemberName] string key = "")
    {
        if (GetList(key).SequenceEqual(value)) return;
        values[key] = new JsonArray(value.Select(v => (JsonNode?)JsonValue.Create(v)).ToArray());
        Changes(key);
    }

    Dictionary<string, string> GetMap([CallerMemberName] string key = "") =>
        values[key] is JsonObject o ? o.ToDictionary(p => p.Key, p => p.Value?.GetValue<string>() ?? "") : new();

    void SetMap(Dictionary<string, string> value, [CallerMemberName] string key = "")
    {
        var o = new JsonObject();
        foreach (var (k, v) in value) o[k] = v;
        values[key] = o;
        Changes(key);
    }

    void Changes(string key)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(key));
        ScheduleSave();
        var dispatcher = System.Windows.Threading.Dispatcher.FromThread(Thread.CurrentThread);
        if (dispatcher is null) { Changed?.Invoke(); return; }
        if (pendingChanged is not null) return;
        pendingChanged = dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Normal, () =>
        {
            pendingChanged = null;
            Changed?.Invoke();
        });
    }

    void ScheduleSave()
    {
        if (path is null) return;
        var dispatcher = System.Windows.Threading.Dispatcher.FromThread(Thread.CurrentThread);
        if (dispatcher is null) { Save(); return; }
        saveTimer ??= new System.Windows.Threading.DispatcherTimer(TimeSpan.FromSeconds(0.5),
            System.Windows.Threading.DispatcherPriority.Background, (_, _) => { saveTimer!.Stop(); Save(); }, dispatcher);
        saveTimer.Stop();
        saveTimer.Start();
    }

    /// Writes the file now (also called on quit).
    public void Save()
    {
        if (path is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, values.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception e) { Log.Write($"Settings not saved: {e.Message}"); }
    }

    /// For Copy Diagnostics.
    public string Dump() => values.ToJsonString();

    // MARK: Settings (names, keys and defaults as on the Mac)

    public bool snowEnabled { get => Get(true); set => Set(value); }
    /// 0.05...1. Fraction of the preset's flakes that are drawn.
    public double intensity { get => Get(0.6); set => Set(value); }
    /// Draw snow just above the desktop instead of above every window.
    public bool behindWindows { get => Get(false); set => Set(value); }
    /// Let snow settle on window tops.
    public bool pileOnWindows { get => Get(true); set => Set(value); }
    /// On by default: buyers film the app for Reels and TikTok.
    public bool showInScreenRecordings { get => Get(true); set => Set(value); }

    // Toys. Off until the user picks them in the panel.
    public bool showTree { get => Get(false); set => Set(value); }
    public bool showGift { get => Get(false); set => Set(value); }
    /// The tree's size, from the decorations toolbar: 1 is the usual size (0.6 to 2).
    public double treeSize { get => Math.Clamp(Get(1.0), treeSizes.lowerBound, treeSizes.upperBound); set => Set(value); }
    public static readonly ClosedRange<double> treeSizes = R.closed(0.6, 2.0);
    /// How fast the yeti and the raccoon move against their usual pace (the toolbar's sliders).
    public double yetiSpeed { get => Math.Clamp(Get(1.0), visitorSpeeds.lowerBound, visitorSpeeds.upperBound); set => Set(value); }
    /// The owner found him slow at 1 (19 Dec 2026).
    public double thiefSpeed { get => Math.Clamp(Get(1.8), visitorSpeeds.lowerBound, visitorSpeeds.upperBound); set => Set(value); }
    public static readonly ClosedRange<double> visitorSpeeds = R.closed(0.5, 3.0);
    /// Santa flies across now and then and drops a present on a window.
    public bool showSanta { get => Get(false); set => Set(value); }
    public bool showCampfire { get => Get(false); set => Set(value); }
    public bool showLights { get => Get(false); set => Set(value); }
    /// Fade the snow away while a camera or microphone is in use.
    public bool fadeDuringCalls { get => Get(true); set => Set(value); }

    public enum Weather { snow, rain, live, seasons }
    public static string Title(Weather w) => w switch
    {
        Weather.snow => "Snow", Weather.rain => "Rain", Weather.live => "Live", _ => "Seasons",
    };
    /// What falls: always snow, always rain, the forecast where you are, or the seasons.
    public Weather weather
    {
        get => Enum.TryParse<Weather>(GetString("snow"), out var w) ? w : Weather.snow;
        set => Set(value.ToString());
    }
    /// For Live weather: a place typed by the user, used instead of the location service when set.
    public string weatherCity { get => GetString(""); set => Set(value); }
    /// Programs (process names, like "zoom.exe") that hide the snow while they are in front.
    public List<string> excludedApps { get => GetList(); set => SetList(value); }
    /// Monitors (device names) without snow.
    public List<string> disabledDisplays { get => GetList(); set => SetList(value); }
    /// Seasons mode: the season's pictures (one on the front window, one on the ground).
    public bool showSeasonPictures { get => Get(true); set => Set(value); }
    /// Stockings hanging from the top of the screen.
    public bool showStockings { get => Get(false); set => Set(value); }
    /// A small new picture each day from 1 to 24 December.
    public bool showAdvent { get => Get(true); set => Set(value); }
    /// Quiet wind, fire crackle and sleigh bells. Off by default.
    public bool soundEnabled { get => Get(false); set => Set(value); }
    public double soundVolume { get => Get(0.5); set => Set(value); }
    /// Send the plough along the bottom every so many minutes (0 = never).
    public int autoPloughMinutes { get => Get(15); set => Set(value); }
    /// A quick pointer parts the falling snow; a resting one slowly melts the drift under it.
    public bool cursorPlay { get => Get(true); set => Set(value); }
    /// Countdown, Santa all day on Christmas Day, fireworks at New Year.
    public bool holidayExtras { get => Get(true); set => Set(value); }
    /// For Seasons: spring comes in September.
    public bool southernHemisphere { get => Get(false); set => Set(value); }

    public enum SeasonChoice { auto, winter, spring, summer, autumn }
    public SeasonChoice seasonChoice
    {
        get => Enum.TryParse<SeasonChoice>(GetString("auto"), out var c) ? c : SeasonChoice.auto;
        set => Set(value.ToString());
    }

    // Winter toys (Settings > Toys).
    /// A fox comes now and then for a snowman's scarf.
    public bool foxEnabled { get => Get(true); set => Set(value); }
    /// The fox companion lives on the desktop: on the ground, the taskbar and window tops.
    public bool foxCompanion { get => Get(true); set => Set(value); }
    /// How busy the fox companion is: 0.6 calm, 1 normal, 1.5 playful (the Fox page).
    public double foxLiveliness { get => Get(1.0); set => Set(value); }
    /// The fox companion's coat and how many tails he has (the Fox page).
    public FoxSkin foxSkin
    {
        get => FoxSkinExtensions.from(GetString("")) ?? FoxSkin.ember;
        set => Set(value.rawValue);
    }
    /// Control + a flick of the pointer throws a snowball.
    public bool throwEnabled { get => Get(true); set => Set(value); }
    /// Shift + moving the pointer over snow runs the snowblower.
    public bool snowblowerEnabled { get => Get(true); set => Set(value); }
    /// Icicles grow while the PC is left alone.
    public bool iciclesEnabled { get => Get(true); set => Set(value); }
    /// The lights run their show instead of twinkling.
    public bool lightShow { get => Get(false); set => Set(value); }
    /// Music players freeze over, with skaters.
    public bool iceRink { get => Get(false); set => Set(value); }
    /// Christmas carols on a music box (public-domain tunes, sound made in code).
    public bool musicEnabled { get => Get(false); set => Set(value); }
    /// The Ctrl-Alt-Win shortcuts (Santa, fox, plough, lights…) work from any app.
    public bool shortcutsEnabled { get => Get(true); set => Set(value); }
    /// The keys the user gave the shortcuts, by name ("santa": "K"); "" turns one off.
    public Dictionary<string, string> hotKeyLetters { get => GetMap(); set => SetMap(value); }
    public SnowmanScarf snowmanScarf
    {
        get => SnowmanScarfExtensions.from(GetString("")) ?? SnowmanScarf.red;
        set => Set(value.rawValue);
    }
    public bool snowmanHat { get => Get(true); set => Set(value); }
    public SnowmanHolding snowmanHolding
    {
        get => SnowmanHoldingExtensions.from(GetString("")) ?? SnowmanHolding.nothing;
        set => Set(value.rawValue);
    }
    /// The Mac's "show in Dock": on Windows, a taskbar button while the main window is open.
    public bool showInDock { get => Get(true); set => Set(value); }
    /// "Snow only when I step away": snow starts after `awayMinutes` with no input, clears on return.
    public bool snowOnlyWhenAway { get => Get(false); set => Set(value); }
    public int awayMinutes { get => Get(5); set => Set(value); }
    /// No snow settles on the front window.
    public bool keepFrontWindowClear { get => Get(false); set => Set(value); }
    /// The first-run plough has driven across once (Mac: UserDefaults "firstRunPloughDone").
    public bool firstRunPloughDone { get => Get(false); set => Set(value); }
    /// The main window has opened once (Mac: UserDefaults "mainWindowShown").
    public bool mainWindowShown { get => Get(false); set => Set(value); }
    /// The drift along the bottom grows a little deeper each day from 1 to 25 December, with a marker.
    public bool driftUntilChristmas { get => Get(true); set => Set(value); }
    /// The day the panel was last opened ("2026-12-17"), for the tray icon's surprise dot.
    public string? surpriseSeenDay
    {
        get => values[nameof(surpriseSeenDay)]?.GetValue<string>();
        set { values[nameof(surpriseSeenDay)] = value; Changes(nameof(surpriseSeenDay)); }
    }
    /// The campfire sits on the taskbar rather than on the ground (the Mac's Dock).
    public bool campfireOnDock { get => Get(true); set => Set(value); }
    /// Fog banks and thunderstorms, whatever the weather setting (Live adds them from the forecast).
    public bool fogEnabled { get => Get(false); set => Set(value); }
    public bool thunderEnabled { get => Get(false); set => Set(value); }

    /// Windows only: whether SkyDrift starts when you sign in (the Mac uses a login item).
    public bool launchAtLogin { get => Get(true); set => Set(value); }

    /// Weather, snowfall, fog, thunder, sound and a desktop scene in one go.
    public void apply(WeatherPreset preset)
    {
        if (Enum.TryParse<Weather>(preset.weather, out var w)) weather = w;
        if (preset.season is Season s && Enum.TryParse<SeasonChoice>(s.rawValue, out var choice)) seasonChoice = choice;
        intensity = preset.intensity;
        fogEnabled = preset.fog;
        thunderEnabled = preset.thunder;
        soundEnabled = preset.sound;
        snowEnabled = true;
        if (preset.scene is string scene) ApplyScene?.Invoke(scene);
    }

    /// Set by the wallpapers service: puts a desktop scene up (the Mac's `Wallpapers.shared.apply`).
    public static Action<string>? ApplyScene;

    /// The season Seasons mode shows now.
    public Season currentSeason(DateTime date)
    {
        var chosen = SeasonExtensions.from(seasonChoice.ToString());
        return chosen ?? Season.of(date.Month, southernHemisphere);
    }
}
