using System.Windows.Threading;
using CozyKit;

namespace SkyDrift;

/// What every screen's overlay should do right now, derived from settings and system conditions.
/// Twin of `OverlayConfig` in OverlayManager.swift.
internal sealed record OverlayConfig
{
    public bool enabled;
    public double intensity;
    public bool behindWindows;
    public bool pileOnWindows;
    public bool showInScreenRecordings;
    public bool showTree;
    public double treeSize;
    public bool showGift;
    public bool showSanta;
    public bool showCampfire;
    public bool showLights;
    /// Why the snow is hidden for now (a call, an excluded app, a full-screen game), if it is.
    public string? pausedReason;
    public List<string> disabledDisplays = new();
    public Precipitation precipitation;
    public int framesPerSecond;
    public double speedMultiplier;
    public double swayScale;
    public double gustScale;
    /// 0 calm to 1 blizzard: brings in strong gusts.
    public double storm;
    /// Banks of fog across the bottom of the screen, and lightning now and then.
    public bool fog;
    public bool thunder;
    public bool reduceMotion;
    public bool showStockings;
    public bool showSeasonPictures;
    /// Seasons mode: the season being shown (null in the other modes).
    public Season? season;
    public bool cursorPlay;
    /// Today's advent picture, 1 to 24 December.
    public string? advent;
    public bool christmasDay;
    public bool fireworks;

    /// Hooks the services fill in (calls, the app in front, live weather, the scheduler, remote control).
    /// Each returns a reason to pause, or null.
    public static readonly List<Func<AppSettings, string?>> pauseReasons = new();
    /// Live weather, when the weather service has a reading: (precipitation, intensity 0...1, wind speed m/s, fog, thunder).
    public static Func<(Precipitation precipitation, double intensity, double windSpeed, bool fog, bool thunder)?>? liveWeather;
    /// The focus timer's break: a flurry.
    public static Func<bool>? flurry;

    public static OverlayConfig Make(AppSettings settings, SystemConditions conditions, bool screensAsleep, DateTime now,
                                     bool previewChristmas = false, bool previewFireworks = false)
    {
        var c = new OverlayConfig();
        foreach (var reason in pauseReasons)
            if (reason(settings) is string r) { c.pausedReason = r; break; }
        c.disabledDisplays = settings.disabledDisplays;
        var userIntensity = settings.intensity;
        double forecastStorm = 0;
        bool liveFog = false, liveThunder = false;
        c.season = null;
        switch (settings.weather)
        {
            case AppSettings.Weather.snow: c.precipitation = Precipitation.snow; break;
            case AppSettings.Weather.rain: c.precipitation = Precipitation.rain; break;
            case AppSettings.Weather.seasons:
                var current = settings.currentSeason(now);
                c.season = current;
                // Snow only in winter; the other seasons bring their own (ExtrasSystem).
                c.precipitation = current == Season.winter ? Precipitation.snow : Precipitation.none;
                break;
            case AppSettings.Weather.live:
                if (liveWeather?.Invoke() is { } live)
                {
                    c.precipitation = live.precipitation;
                    // The slider scales the forecast: Light to Blizzard is a quarter to double.
                    userIntensity = Math.Min(SnowPreset.maxIntensity, live.intensity * (0.25 + settings.intensity * 1.75));
                    forecastStorm = WindModel.stormFromWindSpeed(live.windSpeed);
                    liveFog = live.fog;
                    liveThunder = live.thunder;
                }
                else c.precipitation = Precipitation.snow;
                break;
        }
        if (flurry?.Invoke() == true) userIntensity = Math.Max(userIntensity, 1);
        c.storm = Math.Max(forecastStorm, WindModel.storm(userIntensity));
        c.enabled = settings.snowEnabled && !screensAsleep && c.pausedReason is null;
        c.behindWindows = settings.behindWindows;
        c.pileOnWindows = settings.pileOnWindows;
        c.showInScreenRecordings = settings.showInScreenRecordings;
        c.showTree = settings.showTree;
        c.treeSize = settings.treeSize;
        c.showGift = settings.showGift;
        var calendar = new SeasonCalendar();
        c.christmasDay = previewChristmas || (settings.holidayExtras && calendar.isChristmasDay(now));
        c.fireworks = previewFireworks || (settings.holidayExtras && calendar.secondsIntoNewYear(now) is not null);
        // On Christmas Day Santa comes whether or not he is switched on.
        c.showSanta = settings.showSanta || c.christmasDay;
        c.showStockings = settings.showStockings;
        c.showSeasonPictures = settings.showSeasonPictures;
        c.cursorPlay = settings.cursorPlay;
        c.advent = settings.showAdvent && calendar.adventDay(now) is int day ? Advent.item(day)?.file : null;
        c.showCampfire = settings.showCampfire;
        c.showLights = settings.showLights;

        // Battery saver: fewer flakes. Battery saver or battery: 30 fps.
        c.intensity = conditions.lowPowerMode ? Math.Min(userIntensity, 0.5) : userIntensity;
        c.framesPerSecond = conditions.lowPowerMode || conditions.onBattery ? 30 : 60;

        // Animation effects off: slower, steadier fall.
        c.fog = settings.fogEnabled || liveFog;
        // Lightning is a flash of the whole screen: never with animations off.
        c.thunder = (settings.thunderEnabled || liveThunder) && !conditions.reduceMotion;
        c.reduceMotion = conditions.reduceMotion;
        c.speedMultiplier = conditions.reduceMotion ? 0.55 : 1;
        c.swayScale = conditions.reduceMotion ? 0.35 : 1;
        c.gustScale = conditions.reduceMotion ? 0.3 : 1;
        return c;
    }
}

/// Owns one overlay per screen, the window tracker and the settled snow, and keeps them in step with
/// settings, screens and sleep. Twin of OverlayManager.swift.
internal sealed class OverlayManager
{
    readonly AppSettings settings;
    readonly SystemConditions conditions;
    readonly Gpu gpu;
    readonly WindowTracker tracker = new();
    public readonly SettledSnow settled = new();
    readonly PointerPlay pointer;
    bool trackerRunning;
    readonly List<ScreenOverlay> overlays = new();
    bool screensAsleep;
    bool screenLocked;
    bool fullScreenApp;
    double fullScreenCheckedAt = -1;
    OverlayConfig config;
    DispatcherTimer? minuteTimer;

    public OverlayManager(AppSettings settings, SystemConditions conditions, Gpu gpu)
    {
        this.settings = settings;
        this.conditions = conditions;
        this.gpu = gpu;
        pointer = new PointerPlay(settled);
        config = MakeConfig();
    }

    OverlayConfig MakeConfig() =>
        OverlayConfig.Make(settings, conditions, screensAsleep || screenLocked || fullScreenApp, DateTime.Now);

    public IReadOnlyList<ScreenOverlay> screens => overlays;
    public OverlayConfig currentConfig => config;

    public void start()
    {
        tracker.onSnapshot = snapshot =>
        {
            settled.update(snapshot);
        };
        settled.start();
        rebuildOverlays();
        AppActions.shared.handler = perform;
        settings.Changed += applyConfig;
        conditions.Changed += applyConfig;
        // Once a minute: anything that depends on the date (advent, seasons, Christmas Day, New Year).
        minuteTimer = new DispatcherTimer(TimeSpan.FromSeconds(60), DispatcherPriority.Background, (_, _) => applyConfig(),
                                          Dispatcher.CurrentDispatcher);
        minuteTimer.Start();
    }

    /// Display sleep and the lock screen: nothing of ours is visible, so draw nothing.
    public void setScreensAsleep(bool asleep) { screensAsleep = asleep; applyConfig(); }
    public void setLocked(bool locked) { screenLocked = locked; applyConfig(); }

    void perform(AppAction action)
    {
        // Every action needs the overlay on screen.
        if (!settings.snowEnabled) settings.snowEnabled = true;
        switch (action)
        {
            case AppAction.clearSnow: settled.clearAll(); break;
        }
    }

    public void rebuildOverlays()
    {
        foreach (var o in overlays) o.Dispose();
        overlays.Clear();
        Screens.Refresh();
        var seed = (ulong)Environment.TickCount64;
        foreach (var screen in Screens.all)
        {
            var overlay = new ScreenOverlay(gpu, screen, seed++);
            overlay.renderer.settled = settled;
            overlay.renderer.cursorUniform = pointer.cursorUniform;
            overlays.Add(overlay);
        }
        settled.updateScreens();
        Log.Write($"{(gpu.software ? "Software (WARP)" : "GPU")} drawing on {overlays.Count} screen(s): " +
                  string.Join(", ", Screens.all.Select(s => $"{s.pixels.width}x{s.pixels.height} @{s.dpiScale:0.##}" +
                                                            $" ground {s.visibleFrame.minY - s.frame.minY:0} pt up")));
        applyConfig();
    }

    public void applyConfig()
    {
        config = MakeConfig();
        var current = config;
        settled.intensity = current.intensity;
        settled.behindWindows = current.behindWindows;
        settled.pileOnWindows = current.pileOnWindows;
        settled.keepFrontWindowClear = settings.keepFrontWindowClear;
        settled.snowing = current.enabled;
        settled.precipitation = current.precipitation;
        pointer.cursorPlay = current.cursorPlay;
        pointer.snowing = current.enabled && current.precipitation == Precipitation.snow;

        // Window positions are only needed while it snows.
        if (current.enabled != trackerRunning)
        {
            trackerRunning = current.enabled;
            if (current.enabled) tracker.start(); else tracker.stop();
        }
        foreach (var o in overlays) Apply(o, current);
        updateChristmasDrift();
    }

    void Apply(ScreenOverlay overlay, OverlayConfig c)
    {
        var on = c.enabled && !c.disabledDisplays.Contains(overlay.screen.id);
        overlay.renderer.targetOpacity = on ? 1 : 0;
        overlay.renderer.tuning = new SnowTuning
        {
            intensity = c.intensity, speedMultiplier = c.speedMultiplier, swayScale = c.swayScale,
            gustScale = c.gustScale, storm = c.storm, precipitation = c.precipitation,
        };
        overlay.ExcludeFromCapture(!c.showInScreenRecordings);
        overlay.setBehindWindows(c.behindWindows);
    }

    /// "Drift until Christmas": the drift's ceiling for today.
    void updateChristmasDrift()
    {
        var ceiling = settings.driftUntilChristmas ? ChristmasDrift.ceiling(DateTime.Now) : null;
        settled.groundCeiling = (float)(ceiling ?? 1);
    }

    /// True while anything is (or is fading) on screen.
    public bool wantsFrames => overlays.Any(o => !o.renderer.faded);

    /// One frame for every screen. Called by the frame driver at the display's rate.
    public void Frame(double now)
    {
        conditions.Poll();
        if (now - fullScreenCheckedAt > 1.5)
        {
            fullScreenCheckedAt = now;
            var running = FullScreenAppRunning();
            if (running != fullScreenApp)
            {
                fullScreenApp = running;
                Log.Write(running ? "Paused for a full-screen app" : "Resumed after a full-screen app");
                applyConfig();
            }
        }
        if (trackerRunning) tracker.Poll(now);
        if (config.enabled) pointer.Step(now);
        foreach (var o in overlays)
        {
            if (o.renderer.faded)
            {
                o.Show(false);
                continue;
            }
            o.Render(now);
        }
    }

    /// Takes everything off the screen and stops all work.
    public void shutDown()
    {
        minuteTimer?.Stop();
        settings.Changed -= applyConfig;
        conditions.Changed -= applyConfig;
        foreach (var o in overlays) o.Dispose();
        overlays.Clear();
        if (trackerRunning) tracker.stop();
        trackerRunning = false;
        settled.stop();
        AppActions.shared.handler = null;
    }

    /// True while a game, a full-screen video or a presentation fills the screen. Windows answers this
    /// itself, so no window list or screen capture is needed. The Mac's overlay is likewise absent over
    /// full-screen apps.
    static bool FullScreenAppRunning() =>
        Native.SHQueryUserNotificationState(out var state) == 0 &&
        state is Native.QUNS_BUSY or Native.QUNS_RUNNING_D3D_FULL_SCREEN or Native.QUNS_PRESENTATION_MODE;

    /// For Copy Diagnostics.
    public string Describe() =>
        $"config: enabled {config.enabled}, paused {config.pausedReason ?? "no"}, intensity {config.intensity:0.00}, " +
        $"{config.precipitation}, {config.framesPerSecond} fps; full-screen app {fullScreenApp}; {settled.Describe()}";
}
