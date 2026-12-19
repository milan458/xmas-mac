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

    public static OverlayConfig Make(AppSettings settings, SystemConditions conditions, bool screensAsleep, DateTime now,
                                     bool previewChristmas = false, bool previewFireworks = false)
    {
        var c = new OverlayConfig();
        var calls = CallMonitor.shared;
        if (settings.fadeDuringCalls && calls.inCall)
            c.pausedReason = calls.cameraInUse ? "Camera in use" : "Microphone in use";
        else if (FrontApp.shared.bundleID is string front &&
                 settings.excludedApps.Any(a => string.Equals(a, front, StringComparison.OrdinalIgnoreCase)))
            c.pausedReason = "Hidden for the app in front";
        else if (RemoteControl.shared.focusFilterPaused)
            c.pausedReason = "Resting for your Focus";
        else
            // The focus timer's clear stretch, or waiting for the user to step away.
            c.pausedReason = SnowScheduler.shared.quietReason;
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
                if (WeatherService.shared.current is { } live)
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
        if (SnowScheduler.shared.flurry) userIntensity = Math.Max(userIntensity, 1);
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
    readonly ToySystem toys;
    readonly EffectsSystem effects = new();
    readonly ExtrasSystem extras;
    readonly CompanionSystem companion;
    readonly PlaySystem play;
    /// Each screen's own layers that hold GPU resources or per-screen state.
    readonly Dictionary<ScreenOverlay, (EffectsLayer effects, WeatherLayers weather)> screenLayers = new();
    nint windowBeforeEffect;
    double lastAutoPlough = Clock.now;
    DateTime? previewChristmasUntil;
    DateTime? previewFireworksUntil;
    DispatcherTimer? thunderTimer;
    readonly Random thunderRNG = new();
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
        toys = new ToySystem(settled);
        extras = new ExtrasSystem(settled);
        companion = new CompanionSystem(settled);
        companion.extras = extras;
        companion.toys = toys;
        play = new PlaySystem(settled, toys);
        companion.play = play;
        config = MakeConfig();
    }

    OverlayConfig MakeConfig()
    {
        var now = DateTime.Now;
        return OverlayConfig.Make(settings, conditions, screensAsleep || screenLocked || fullScreenApp, now,
                                  previewChristmas: (previewChristmasUntil ?? DateTime.MinValue) > now,
                                  previewFireworks: (previewFireworksUntil ?? DateTime.MinValue) > now);
    }

    public IReadOnlyList<ScreenOverlay> screens => overlays;
    public OverlayConfig currentConfig => config;

    public void start()
    {
        tracker.onSnapshot = snapshot =>
        {
            settled.update(snapshot);
            toys.update(snapshot);
            extras.update(snapshot);
            play.update(snapshot);
            companion.update(snapshot);
        };
        settled.start();
        rebuildOverlays();
        AppActions.shared.handler = perform;
        toys.onPloughFinished = refreshRunning;
        toys.onBlowLeaves = (nozzle, direction) => extras.blowLeaves(nozzle, direction);
        toys.onCatchPointer = _ => catchPointerChanged();
        companion.onCatchPointer = _ => catchPointerChanged();
        play.onRunningChange = () =>
        {
            refreshRunning();
            // One fox at a time: the companion steps out while the scarf fox visits.
            companion.stepAside = play.foxVisiting;
        };
        // One fox: while the companion is about, he is the one who goes for the snowman's scarf.
        play.companionHit = p => companion.hit(p);
        var toolbar = DecorationsToolbar.shared;
        toolbar.onTake = (kind, point) =>
        {
            if (!settings.snowEnabled) settings.snowEnabled = true;
            toys.takeOrnament(kind, point);
        };
        toolbar.onTakeWear = (wear, point) =>
        {
            if (!settings.snowEnabled) settings.snowEnabled = true;
            toys.takeWear(wear, point);
        };
        toolbar.onFrame = frame => toys.putAwayRect = frame;
        toolbar.onOpenChange = refreshRunning;
        toys.onSnowmanBuilt = (head, radius) => play.celebrateSnowman(head, radius);
        effects.onInteractiveChange = interactive =>
        {
            // Hand focus back to whatever the user was in once the effect is over.
            if (interactive)
            {
                var front = Native.GetForegroundWindow();
                if (!overlays.Any(o => o.hwnd == front)) windowBeforeEffect = front;
            }
            else
            {
                if (windowBeforeEffect != 0) Native.SetForegroundWindow(windowBeforeEffect);
                windowBeforeEffect = 0;
            }
            for (var i = 0; i < overlays.Count; i++) overlays[i].setInteractive(interactive, takeKeys: i == 0);
            refreshRunning();
            App.WakeFrames();
        };
        effects.onDugOut = () =>
        {
            settled.clearAll();
            toys.clearSnowballs();
        };
        settings.Changed += applyConfig;
        conditions.Changed += applyConfig;
        CallMonitor.shared.Changed += applyConfig;
        FrontApp.shared.Changed += applyConfig;
        WeatherService.shared.Changed += applyConfig;
        SnowScheduler.shared.Changed += applyConfig;
        RemoteControl.shared.Changed += applyConfig;
        HotKeys.shared.onShortcut = handle;
        scheduleFirstRunPlough();
        // Once a minute: the auto plough, and anything that depends on the date (advent, seasons,
        // Christmas Day, New Year).
        minuteTimer = new DispatcherTimer(TimeSpan.FromSeconds(60), DispatcherPriority.Background, (_, _) =>
        {
            autoPloughIfDue();
            applyConfig();
        }, Dispatcher.CurrentDispatcher);
        minuteTimer.Start();
    }


    /// Display sleep and the lock screen: nothing of ours is visible, so draw nothing.
    public void setScreensAsleep(bool asleep)
    {
        screensAsleep = asleep;
        applyConfig();
        if (!asleep) puffSoon();
    }

    public void setLocked(bool locked)
    {
        screenLocked = locked;
        applyConfig();
        if (!locked) puffSoon();
    }

    static void After(double seconds, Action action)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher.CurrentDispatcher)
            { Interval = TimeSpan.FromSeconds(seconds) };
        timer.Tick += (_, _) => { timer.Stop(); action(); };
        timer.Start();
    }

    /// On the very first launch, once a little snow has settled, the plough drives across the bottom
    /// of the screen: the first thing a new user sees the app do by itself.
    void scheduleFirstRunPlough()
    {
        if (settings.firstRunPloughDone) return;
        After(25, () =>
        {
            if (!settings.snowEnabled || !config.enabled) return;
            settings.firstRunPloughDone = true;
            toys.startPlough();
            refreshRunning();
        });
    }

    /// A puff of snow from the top of the screen once the overlay is back after wake or unlock.
    void puffSoon() => After(1.2, () =>
    {
        if (!config.enabled || !settings.showStockings) return;
        extras.puffFromNotch();
    });

    /// Settings > General: the plough clears the bottom every so many minutes, if there is snow to clear.
    void autoPloughIfDue()
    {
        var minutes = settings.autoPloughMinutes;
        var now = Clock.now;
        if (minutes <= 0 || !config.enabled || toys.plough is not null || effects.effect is not null) return;
        if (now - lastAutoPlough < minutes * 60.0 - 5) return;
        if (Screens.main is not { } mainScreen) return;
        var frame = mainScreen.frame;
        double deepest = 0;
        for (var i = 1; i <= 9; i++)
            if (settled.groundHeight(frame.minX + frame.width * i / 10) is double h) deepest = Math.Max(deepest, h);
        if (deepest <= 10) return;
        lastAutoPlough = now;
        toys.startPlough();
        refreshRunning();
    }

    /// A Control-Alt-Windows shortcut, from any app.
    void handle(Shortcut shortcut)
    {
        switch (shortcut)
        {
            case Shortcut.santa: perform(AppAction.callSanta); break;
            case Shortcut.fox: perform(AppAction.sendFox); break;
            case Shortcut.drive: perform(AppAction.drivePlough); break;
            case Shortcut.plough: perform(AppAction.plough); break;
            case Shortcut.snowman: perform(AppAction.snowman); break;
            case Shortcut.gingerbread: perform(AppAction.gingerbread); break;
            case Shortcut.fight: perform(AppAction.snowballFight); break;
            case Shortcut.lights:
                if (!settings.snowEnabled) settings.snowEnabled = true;
                settings.showLights = !settings.showLights;
                break;
            case Shortcut.music:
                if (!settings.snowEnabled) settings.snowEnabled = true;
                settings.musicEnabled = !settings.musicEnabled;
                break;
            case Shortcut.snow: settings.snowEnabled = !settings.snowEnabled; break;
            case Shortcut.focus: SnowScheduler.shared.toggleFocus(); break;
        }
    }

    /// Sound follows what is on screen; a quarter-second timer runs only while sound is on.
    DispatcherTimer? soundTimer;
    readonly WindModel soundWind = new();

    void updateSound()
    {
        var on = settings.soundEnabled && config.enabled;
        if (on && soundTimer is null)
        {
            soundTimer = new DispatcherTimer(TimeSpan.FromSeconds(0.25), DispatcherPriority.Background, (_, _) => feedSound(),
                                             Dispatcher.CurrentDispatcher);
            soundTimer.Start();
        }
        else if (!on)
        {
            soundTimer?.Stop();
            soundTimer = null;
        }
        feedSound();
    }

    void feedSound()
    {
        var current = config;
        var on = settings.soundEnabled && current.enabled;
        SoundSystem.shared.volume = (float)settings.soundVolume;
        var snowing = current.precipitation == Precipitation.snow;
        var falling = current.precipitation != Precipitation.none;
        var burst = soundWind.burst(Clock.now, current.storm);
        SoundSystem.shared.update(enabled: on,
            wind: falling ? (float)(0.03 + 0.05 * current.intensity + 0.12 * current.storm) * (snowing ? 1 : 0.5f) : 0,
            gust: (float)(current.storm * burst),
            rain: current.precipitation == Precipitation.rain ? (float)Math.Min(1, 0.4 + 0.6 * current.intensity) : 0,
            fire: current.showCampfire ? 0.7f : 0,
            bells: toys.sleigh is not null ? 0.8f : 0);
    }

    public void perform(AppAction action)
    {
        // Every action needs the overlay on screen.
        if (!settings.snowEnabled) settings.snowEnabled = true;
        switch (action)
        {
            case AppAction.snowball: toys.addSnowball(); break;
            case AppAction.snowman: toys.buildSnowman(); break;
            case AppAction.clearSnowballs: toys.clearSnowballs(); break;
            case AppAction.clearSnow: settled.clearAll(); break;
            case AppAction.plough:
                toys.startPlough();
                lastAutoPlough = Clock.now;
                break;
            case AppAction.bury:
                // Pressing Bury again while buried digs straight out.
                if (effects.effect is EffectsSystem.Effect.Bury) effects.cancel(); else effects.startBury();
                break;
            case AppAction.frost: effects.startFrost(); break;
            case AppAction.previewNewYear:
                previewFireworksUntil = DateTime.Now.AddSeconds(25);
                applyConfig();
                After(26, applyConfig);
                break;
            case AppAction.previewChristmas:
                previewChristmasUntil = DateTime.Now.AddMinutes(10);
                applyConfig();
                toys.sendSantaSoon();
                break;
            case AppAction.previewNotchPuff: extras.puffFromNotch(); break;
            case AppAction.yeti or AppAction.treeThief or AppAction.decorateTree:
                // They all want the tree out.
                if (!settings.showTree)
                {
                    settings.showTree = true;
                    applyConfig();
                }
                if (action == AppAction.yeti) play.sendYeti();
                else if (action == AppAction.treeThief) play.sendTreeThief();
                else toys.decorateTree();
                break;
            case AppAction.drivePlough: play.toggleDrive(); break;
            case AppAction.gingerbread: play.sendGingerbreadMan(); break;
            case AppAction.snowballFight: play.startFight(); break;
            case AppAction.previewIcicles: play.growIciclesNow(); break;
            case AppAction.callSanta: play.callSanta(); break;
            case AppAction.sendFox:
                if (!settings.foxEnabled) settings.foxEnabled = true;
                play.foxEnabled = true;
                play.sendFox();
                break;
            case AppAction.foxBall or AppAction.foxRoll or AppAction.foxNap or AppAction.foxWake or AppAction.foxFind:
                if (!settings.foxCompanion) settings.foxCompanion = true;
                applyConfig();
                switch (action)
                {
                    case AppAction.foxBall: companion.throwBall(); break;
                    case AppAction.foxRoll: companion.rollOver(); break;
                    case AppAction.foxNap: companion.nap(); break;
                    case AppAction.foxWake: companion.wake(); break;
                    default: companion.findAgain(); break;
                }
                break;
            case AppAction.clearOrnaments: toys.clearOrnaments(); break;
            case AppAction.undressSnowmen: toys.undressSnowmen(); break;
            case AppAction.dressSnowmen: toys.dressSnowmenAsSettings(); break;
            case AppAction.decorations: DecorationsToolbar.shared.toggle(); break;
        }
        refreshRunning();
        App.WakeFrames();
    }

    /// Which lasting actions are under way, for the panel's buttons.

    public void refreshRunning()
    {
        var running = new HashSet<AppAction>();
        if (toys.plough is not null) running.Add(AppAction.plough);
        if (play.drive is not null) running.Add(AppAction.drivePlough);
        if (play.hasGingerbreadMan) running.Add(AppAction.gingerbread);
        if (play.isFighting) running.Add(AppAction.snowballFight);
        if (play.santaOnRope) running.Add(AppAction.callSanta);
        if (play.foxVisiting) running.Add(AppAction.sendFox);
        if (play.yetiVisiting) running.Add(AppAction.yeti);
        if (play.thiefVisiting) running.Add(AppAction.treeThief);
        if (DecorationsToolbar.shared.isOpen) running.Add(AppAction.decorations);
        switch (effects.effect)
        {
            case EffectsSystem.Effect.Bury:
                if (effects.cancelledAt is null) running.Add(AppAction.bury);
                break;
            case EffectsSystem.Effect.Frost f:
                if (f.thawAt > Clock.now) running.Add(AppAction.frost);
                break;
        }
        if (!AppActions.shared.running.SetEquals(running)) AppActions.shared.running = running;
    }

    /// The overlays take the pointer while it is over a snowball or the fox (or one is held).
    public void catchPointerChanged()
    {
        var catches = toys.catchesPointer || companion.catchesPointer;
        foreach (var o in overlays) o.setCatchesPointer(catches && config.enabled);
        App.WakeFrames();
    }


    public void rebuildOverlays()
    {
        foreach (var o in overlays) o.Dispose();
        foreach (var layers in screenLayers.Values) layers.effects.Dispose();
        screenLayers.Clear();
        overlays.Clear();
        Screens.Refresh();
        var seed = (ulong)Environment.TickCount64;
        foreach (var screen in Screens.all)
        {
            var overlay = new ScreenOverlay(gpu, screen, seed++);
            var renderer = overlay.renderer;
            renderer.settled = settled;
            renderer.toyLayers.Add(new ToyLayer(toys));
            renderer.toyLayers.Add(extras);
            renderer.toyLayers.Add(play);
            renderer.toyLayers.Add(companion);
            var effectsLayer = new EffectsLayer(effects);
            var weather = new WeatherLayers(settled);
            renderer.overLayers.Add(effectsLayer);
            renderer.overLayers.Add(weather);
            renderer.cursorUniform = extras.cursorUniform;
            screenLayers[overlay] = (effectsLayer, weather);
            overlay.onDrag = (a, b) => effectsLayer.scrape(a, b);
            overlay.onClick = () =>
            {
                // A click stops the bury; during frost a click is a scrape.
                if (effects.effect is EffectsSystem.Effect.Bury bury && Clock.now - bury.start > 1) effects.cancel();
            };
            overlay.onEscape = () => effects.cancel();
            // Double-click thaws the frost; for the bury it is just a click.
            overlay.onDoubleClick = () => effects.cancel();
            overlay.onPress = point =>
            {
                if (toys.grabSnowball(point)) return true;
                return companion.press(point);
            };
            overlay.onRelease = () =>
            {
                toys.releaseSnowball();
                companion.release();
            };
            overlays.Add(overlay);
        }
        settled.updateScreens();
        toys.updateScreens();
        extras.updateScreens();
        play.updateScreens();
        companion.updateScreens();
        Log.Write($"{(gpu.software ? "Software (WARP)" : "GPU")} drawing on {overlays.Count} screen(s): " +
                  string.Join(", ", Screens.all.Select(s => $"{s.pixels.width}x{s.pixels.height} @{s.dpiScale:0.##}" +
                                                            $" ground {s.visibleFrame.minY - s.frame.minY:0} pt up")));
        applyConfig();
    }


    public void applyConfig()
    {
        // Starts or stops the once-a-second check as step-away snow is switched on or off.
        SnowScheduler.shared.update();
        config = MakeConfig();
        var current = config;
        settled.intensity = current.intensity;
        settled.behindWindows = current.behindWindows;
        settled.pileOnWindows = current.pileOnWindows;
        settled.keepFrontWindowClear = settings.keepFrontWindowClear;
        settled.snowing = current.enabled;
        settled.precipitation = current.precipitation;
        toys.showTree = current.showTree;
        toys.treeScale = current.treeSize;
        toys.showGift = current.showGift;
        // Santa drops by only while it snows (owner, 17 Dec 2026); Call Santa still brings him any time.
        var snowing = current.enabled && current.precipitation == Precipitation.snow;
        toys.showSanta = current.showSanta && snowing;
        toys.frequentSanta = current.christmasDay;
        extras.showStockings = current.showStockings;
        extras.showSeasonPictures = current.showSeasonPictures;
        if (current.season != extras.season && current.season is Season season && season != Season.winter)
        {
            // Out of winter: the snow lying about melts away so the leaves or petals land on clear ground.
            settled.meltAll(1000);
        }
        extras.season = current.season;
        toys.autumn = current.season == Season.autumn;
        extras.intensity = current.intensity;
        extras.cursorPlay = current.cursorPlay;
        extras.snowing = snowing;
        extras.raining = current.enabled && current.precipitation == Precipitation.rain;
        extras.fireworksOn = current.fireworks && current.enabled;
        extras.advent = current.advent is string file && Advent.items.Any(i => i.file == file)
            ? Advent.items.First(i => i.file == file) : null;
        updateSound();
        WeatherService.shared.city = settings.weatherCity;
        WeatherService.shared.active = settings.snowEnabled && settings.weather == AppSettings.Weather.live;
        // Music stops with the snow: in calls, full-screen games, asleep or locked.
        MusicPlayer.shared.volume = (float)settings.soundVolume;
        MusicPlayer.shared.setPlaying(settings.musicEnabled && current.enabled);
        HotKeys.shared.setEnabled(settings.shortcutsEnabled);
        toys.showCampfire = current.showCampfire;
        toys.campfireOnDock = settings.campfireOnDock;
        toys.showLights = current.showLights;
        toys.behindWindows = current.behindWindows;
        toys.lightShow = settings.lightShow;
        toys.snowmanDefaults = SnowmanWardrobe.defaultsFor(settings.snowmanHat, settings.snowmanScarf, settings.snowmanHolding);

        play.yetiSpeed = settings.yetiSpeed;
        play.thiefSpeed = settings.thiefSpeed;
        play.foxEnabled = settings.foxEnabled;
        play.santaVisits = current.showSanta && snowing;
        play.throwEnabled = settings.throwEnabled;
        play.snowblowerEnabled = settings.snowblowerEnabled;
        play.iciclesEnabled = settings.iciclesEnabled && current.precipitation == Precipitation.snow;
        play.iceRinkEnabled = settings.iceRink;
        play.behindWindows = current.behindWindows;
        play.scarf = settings.snowmanScarf;
        play.hat = settings.snowmanHat;
        play.holding = settings.snowmanHolding;
        companion.behindWindows = current.behindWindows;
        companion.enabled = settings.foxCompanion && current.enabled;
        companion.liveliness = settings.foxLiveliness;
        companion.skin = settings.foxSkin;
        companion.scarfFile = settings.snowmanScarf.file;
        companion.snowing = extras.snowing;
        companion.raining = extras.raining;
        play.companionHeist = companion.enabled ? id => companion.stealScarf(id) : null;
        // Outside Seasons mode, snow means winter to him.
        companion.season = current.season ?? (current.precipitation == Precipitation.snow ? Season.winter : null);

        // Window positions are only needed while it snows.
        if (current.enabled != trackerRunning)
        {
            trackerRunning = current.enabled;
            if (current.enabled) tracker.start(); else tracker.stop();
        }
        CallMonitor.shared.watching = settings.snowEnabled && settings.fadeDuringCalls;
        foreach (var o in overlays) Apply(o, current);
        catchPointerChanged();
        updateThunder(current);
        updateChristmasDrift(current);
        App.WakeFrames();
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
        if (screenLayers.TryGetValue(overlay, out var layers))
            layers.weather.setFog(on && c.fog, drift: !c.reduceMotion);
        // Nothing to pick up while the snow is going away.
        if (!on) overlay.setCatchesPointer(false);
    }

    /// "Drift until Christmas": the drift's ceiling for today, and the marker counting the days.
    void updateChristmasDrift(OverlayConfig current)
    {
        var now = DateTime.Now;
        var ceiling = settings.driftUntilChristmas ? ChristmasDrift.ceiling(now) : null;
        settled.groundCeiling = (float)(ceiling ?? 1);
        var text = ceiling is null ? null : ChristmasDrift.markerText(now);
        var height = SettledSnow.groundFullDepth * (ceiling ?? 1);
        var shown = current.enabled && current.precipitation == Precipitation.snow ? text : null;
        for (var i = 0; i < overlays.Count; i++)
            if (screenLayers.TryGetValue(overlays[i], out var layers))
                layers.weather.setDriftMarker(i == 0 ? shown : null, height, Screens.scale);
    }

    /// Lightning every half minute or so while there is thunder, and its sound a moment later.

    void updateThunder(OverlayConfig current)
    {
        var on = current.thunder && current.enabled;
        if (!on)
        {
            thunderTimer?.Stop();
            thunderTimer = null;
            return;
        }
        if (thunderTimer is not null) return;
        var now = Clock.now;
        var rng = new SystemRandomNumberGenerator();
        var delay = Math.Max(1, Thunder.nextStrike(now, ref rng) - now);
        thunderTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher.CurrentDispatcher)
            { Interval = TimeSpan.FromSeconds(delay) };
        thunderTimer.Tick += (_, _) =>
        {
            thunderTimer?.Stop();
            thunderTimer = null;
            var latest = config;
            if (!latest.thunder || !latest.enabled) return;
            foreach (var o in overlays)
                if (o.isShown && screenLayers.TryGetValue(o, out var layers)) layers.weather.flash();
            companion.thunder += 1;
            if (settings.soundEnabled)
            {
                var soundDelay = Thunder.soundDelay.lowerBound + thunderRNG.NextDouble() *
                                 (Thunder.soundDelay.upperBound - Thunder.soundDelay.lowerBound);
                After(soundDelay, SoundSystem.shared.thunder);
            }
            App.WakeFrames();
            updateThunder(latest);
        };
        thunderTimer.Start();
    }

    public ToySystem toySystem => toys;
    public ExtrasSystem extrasSystem => extras;
    public EffectsSystem effectsSystem => effects;
    public CompanionSystem companionSystem => companion;
    public PlaySystem playSystem => play;

    /// True while anything is (or is fading) on screen.
    public bool wantsFrames => overlays.Any(o => !o.renderer.faded);

    /// One frame for every screen. Called by the frame driver at the display's rate.
    public void Frame(double now)
    {
        conditions.Poll();
        if (now - fullScreenCheckedAt > 1.5)
        {
            fullScreenCheckedAt = now;
            // SkyDrift's own screen saver covers the screens too: step aside for it.
            var running = FullScreenAppRunning() || ScreenSaver.isRunning;
            if (running != fullScreenApp)
            {
                fullScreenApp = running;
                Log.Write(running ? "Paused for a full-screen app" : "Resumed after a full-screen app");
                applyConfig();
            }
        }
        if (trackerRunning) tracker.Poll(now);
        foreach (var o in overlays)
        {
            if (o.renderer.faded)
            {
                o.Show(false);
                continue;
            }
            o.Render(now);
            CostMonitor.shared.frameDrawn(o.renderer, o.renderer.flakesDrawn, now);
        }
    }

    /// Takes everything off the screen and stops all work.
    public void shutDown()
    {
        minuteTimer?.Stop();
        settings.Changed -= applyConfig;
        conditions.Changed -= applyConfig;
        CallMonitor.shared.Changed -= applyConfig;
        FrontApp.shared.Changed -= applyConfig;
        WeatherService.shared.Changed -= applyConfig;
        SnowScheduler.shared.Changed -= applyConfig;
        RemoteControl.shared.Changed -= applyConfig;
        soundTimer?.Stop();
        soundTimer = null;
        HotKeys.shared.onShortcut = null;
        HotKeys.shared.setEnabled(false);
        MusicPlayer.shared.setPlaying(false);
        WeatherService.shared.active = false;
        SoundSystem.shared.update(enabled: false, wind: 0, gust: 0, rain: 0, fire: 0, bells: 0);
        thunderTimer?.Stop();
        thunderTimer = null;
        foreach (var o in overlays) o.Dispose();
        foreach (var layers in screenLayers.Values) layers.effects.Dispose();
        screenLayers.Clear();
        overlays.Clear();
        if (trackerRunning) tracker.stop();
        trackerRunning = false;
        settled.stop();
        AppActions.shared.handler = null;
        DecorationsToolbar.shared.onTake = null;
        DecorationsToolbar.shared.onTakeWear = null;
        DecorationsToolbar.shared.onFrame = null;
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
