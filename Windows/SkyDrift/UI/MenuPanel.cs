// Twin of Sources/CozyApp/UI/MenuPanel.swift
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using CozyKit;

namespace SkyDrift;

/// The tray panel (the Mac's menu bar panel): the snow switch, three tabs and a footer. Also the main
/// window's Home page (`embedded`): wider, no footer.
internal sealed class MenuPanel
{
    readonly AppSettings settings;
    readonly SystemConditions conditions;
    readonly CallMonitor calls = CallMonitor.shared;
    readonly WeatherService weather = WeatherService.shared;
    readonly AppActions actions = AppActions.shared;
    readonly Wallpapers wallpapers = Wallpapers.shared;
    readonly LicenceManager licence = LicenceManager.shared;
    readonly SnowScheduler scheduler = SnowScheduler.shared;
    readonly RemoteControl remote = RemoteControl.shared;
    /// In the main window's Home page rather than the tray: wider, no footer.
    readonly bool embedded;
    readonly Live live = new();
    public readonly FrameworkElement view;
    /// Set by the tray panel's window: closes it.
    public Action? closePanel;

    /// The panel's three tabs (mock B, 19 Dec 2026): the weather and the desktop, the decorations
    /// that stay out, and the toys and visitors to play with.
    public enum Tab { weather, decorate, play }

    static string Title(Tab tab) => tab switch { Tab.weather => "Weather", Tab.decorate => "Decorate", _ => "Play" };
    static string SystemImage(Tab tab) => tab switch { Tab.weather => "cloud.snow", Tab.decorate => "tree", _ => "circle.circle" };

    /// `@AppStorage("menu.tab")`.
    static Tab tab
    {
        get => Enum.TryParse<Tab>(UIState.GetString("menu.tab"), out var t) ? t : Tab.weather;
        set => UIState.Set("menu.tab", value.ToString());
    }

    public MenuPanel(AppSettings settings, SystemConditions conditions, bool embedded = false)
    {
        this.settings = settings;
        this.conditions = conditions;
        this.embedded = embedded;

        var panel = Panel();
        var entry = new LicenceEntryView(compact: true);
        var quit = UI.Button("Quit", App.Quit, help: "Ctrl+Q");
        var unlicensed = UI.VStack(14,
            entry.view,
            embedded ? null : UI.Divider(),
            embedded ? null : UI.HStack(0, UI.Spacer(), quit));
        var body = new Grid();
        body.Children.Add(panel);
        body.Children.Add(unlicensed);
        live.bind(() =>
        {
            var runs = licence.runs;
            UI.Show(panel, runs);
            UI.Show(unlicensed, !runs);
        });
        view = Chrome(body);
        live.attach(view);
        panel.IsVisibleChanged += (_, _) =>
        {
            if (panel.IsVisible && !embedded) SurpriseWatcher.shared.seen();
        };
    }

    /// The tray panel's size, or the main window's wider column.
    FrameworkElement Chrome(FrameworkElement content)
    {
        if (embedded)
        {
            content.Margin = new Thickness(20);
            content.MaxWidth = 480;
            content.HorizontalAlignment = HorizontalAlignment.Left;
            return content;
        }
        content.Margin = new Thickness(16);
        content.Width = 360 - 32;
        return content;
    }

    FrameworkElement Panel()
    {
        var trial = new TrialLine();
        live.bind(() => UI.Show(trial.view, licence.state is LicenceManager.State.Trial));

        var snow = new Switch();
        UI.AutomationName(snow, "Snow");
        snow.changed = v => settings.snowEnabled = v;
        live.bind(() => snow.isOn = settings.snowEnabled);

        var countdown = UI.Caption("");
        countdown.Margin = new Thickness(0, -8, 0, 0);
        live.bind(() =>
        {
            var line = holidayLine;
            countdown.Text = line ?? "";
            UI.Show(countdown, line is not null);
        });

        var weatherTab = WeatherTab();
        var decorateTab = DecorateTab();
        var playTab = PlayTab();
        var tabs = new Segmented(Enum.GetValues<Tab>().Select(t => (Title(t), (string?)SystemImage(t))), accentText: true, radius: 10);
        tabs.changed = i =>
        {
            tab = (Tab)i;
            live.refresh();
        };
        live.bind(() =>
        {
            var current = tab;
            if (tabs.selectedIndex != (int)current) tabs.selectedIndex = (int)current;
            UI.Show(weatherTab, current == Tab.weather);
            UI.Show(decorateTab, current == Tab.decorate);
            UI.Show(playTab, current == Tab.play);
        });

        var note = UI.Label("", "leaf", UI.caption, brush: UI.textSecondary);
        var noteText = note.Children.OfType<TextBlock>().Last();
        live.bind(() =>
        {
            var text = conditionsNote;
            noteText.Text = text ?? "";
            UI.Show(note, text is not null);
        });

        return UI.VStack(14,
            trial.view,
            UI.HStack(8, UI.Label("Snow", "snowflake", UI.headline, FontWeights.SemiBold), UI.Spacer(), snow),
            countdown,
            tabs,
            weatherTab,
            decorateTab,
            playTab,
            note,
            embedded ? null : UI.Divider(),
            embedded ? null : Footer());
    }

    FrameworkElement WeatherTab()
    {
        var weatherOptions = Enum.GetValues<AppSettings.Weather>().Select(w => (AppSettings.Title(w), w)).ToList();
        var weatherPicker = Segmented.Bound(live, weatherOptions, () => settings.weather, w => settings.weather = w);
        live.bind(() => UI.Enable(weatherPicker, settings.snowEnabled));

        // Live weather: where the forecast comes from, and a city to use instead of the location.
        var liveStatusText = UI.Caption("");
        var cityFrame = UI.TextField("City, or leave empty for your location", out var city);
        city.FontSize = UI.callout;
        city.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) settings.weatherCity = city.Text;
        };
        var retry = UI.Button("Retry", () =>
        {
            if (settings.weatherCity != city.Text) settings.weatherCity = city.Text;
            else weather.retry();
        }, small: true);
        var liveSection = UI.VStack(6, liveStatusText, UI.HStack(6, UI.Flex(cityFrame), retry));
        liveSection.IsVisibleChanged += (_, _) =>
        {
            if (liveSection.IsVisible) city.Text = settings.weatherCity;
        };
        live.bind(() =>
        {
            UI.Show(liveSection, settings.weather == AppSettings.Weather.live);
            liveStatusText.Text = liveStatus;
        });

        // Seasons: which season, what falls, and the season's pictures.
        var seasonOptions = Enum.GetValues<AppSettings.SeasonChoice>()
            .Select(c => (char.ToUpperInvariant(c.ToString()[0]) + c.ToString()[1..], c)).ToList();
        var seasonPicker = Segmented.Bound(live, seasonOptions, () => settings.seasonChoice, c => settings.seasonChoice = c, small: true);
        var seasonText = UI.Caption("");
        var pictures = UI.ToggleRow(live, "Season pictures", null, () => settings.showSeasonPictures,
                                    v => settings.showSeasonPictures = v, small: true,
                                    help: "A picture on the front window and one on the ground, changing every day.");
        var seasonSection = UI.VStack(6, seasonPicker, seasonText, pictures);
        live.bind(() =>
        {
            UI.Show(seasonSection, settings.weather == AppSettings.Weather.seasons);
            seasonText.Text = seasonStatus;
            UI.Show(pictures, nonWinterSeason is not null);
            UI.Enable(seasonSection, settings.snowEnabled);
        });

        // How much falls, fog and thunder, and the presets.
        var fallText = UI.Text("");
        var amountText = UI.Text("", brush: UI.textSecondary);
        amountText.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
        var slider = UI.Slider(live, 0.05, SnowPreset.maxIntensity, () => settings.intensity, v => settings.intensity = v);
        var few = UI.Icon("cloud.snow", 13, UI.textSecondary);
        var many = UI.Icon("cloud.snow.fill", 15, UI.textSecondary);
        live.bind(() =>
        {
            fallText.Text = fallTitle;
            amountText.Text = intensityName;
            var icons = fallIcons;
            few.Text = Symbols.glyph(icons.few);
            many.Text = Symbols.glyph(icons.many);
            UI.AutomationName(slider, fallTitle);
        });
        var fog = UI.Check(live, "Fog", () => settings.fogEnabled, v => settings.fogEnabled = v,
                           help: "Soft banks of fog drift across the bottom of the screen.");
        var thunder = UI.Check(live, "Thunder", () => settings.thunderEnabled, v => settings.thunderEnabled = v,
                               help: "Lightning now and then, and its thunder if sound is on. Off with animation effects turned off.");
        var presets = UI.MenuButton("Presets", () =>
        {
            var menu = new ContextMenu();
            foreach (var preset in WeatherPreset.all)
                menu.Items.Add(UI.MenuItem(preset.title, () => settings.apply(preset)));
            return menu;
        }, help: "Weather, snowfall, fog, thunder, sound and a desktop scene in one go.");
        var fall = UI.VStack(6,
            UI.HStack(8, fallText, UI.Spacer(), amountText),
            UI.HStack(8, few, UI.Flex(slider), many),
            UI.HStack(12, fog, thunder, UI.Spacer(), presets));
        live.bind(() => UI.Enable(fall, settings.snowEnabled));

        // Pile on windows is off while the snow is behind them.
        var pile = new Switch();
        UI.AutomationName(pile, "Pile on windows");
        pile.changed = v => settings.pileOnWindows = v;
        var pileCaption = UI.Caption("Off while snow is behind windows.");
        var pileRow = UI.HStack(12, UI.Flex(UI.VStack(2, UI.Text("Pile on windows"), pileCaption)), pile);
        live.bind(() =>
        {
            pile.isOn = settings.pileOnWindows && !settings.behindWindows;
            UI.Show(pileCaption, settings.behindWindows);
            UI.Enable(pileRow, !settings.behindWindows);
        });
        var behind = UI.ToggleRow(live, "Snow behind windows", null, () => settings.behindWindows, v => settings.behindWindows = v);

        return UI.VStack(14,
            weatherPicker,
            liveSection,
            seasonSection,
            fall,
            pileRow,
            behind,
            WallpaperMenu(),
            UI.Divider(),
            FocusRow(settings, scheduler, live));
    }

    FrameworkElement DecorateTab()
    {
        var grid = new Tiles(4, 8);
        grid.Children.Add(ToyToggle("Tree", "tree", () => settings.showTree, v => settings.showTree = v,
                                    "A Christmas tree on the front window. Pick it up to put it anywhere."));
        grid.Children.Add(ToyToggle("Gift", "gift", () => settings.showGift, v => settings.showGift = v));
        grid.Children.Add(ToyToggle("Lights", "lightbulb", () => settings.showLights, v => settings.showLights = v,
                                    () => $"Lights along the top of the front window. {Shortcut.lights.label}"));
        grid.Children.Add(ToyToggle("Show", "music.note", () => settings.lightShow, v => settings.lightShow = v,
                                    "The window lights dance: chases and pulses on a beat."));
        grid.Children.Add(ToyToggle("Campfire", "flame", () => settings.showCampfire, v => settings.showCampfire = v));
        grid.Children.Add(ToyToggle("Stockings", "sparkles", () => settings.showStockings, v => settings.showStockings = v,
                                    "Stockings hang from the top of the screen."));
        grid.Children.Add(ToyToggle("Surprise", "calendar", () => settings.showAdvent, v => settings.showAdvent = v,
                                    "A new little picture every day from 1 to 24 December."));
        grid.Children.Add(ToyToggle("Rink", "figure.skating", () => settings.iceRink, v => settings.iceRink = v,
                                    "Spotify and Media Player freeze over, with skaters to push."));
        grid.Children.Add(ToyToggle("Sleigh", "moon.stars", () => settings.showSanta, v => settings.showSanta = v,
                                    "Santa's sleigh flies across now and then and drops a present."));
        grid.Children.Add(ActionButton("Ornaments", "star", () => performClosingPanel(AppAction.decorations), AppAction.decorations,
                                       "The decorations toolbar: drag ornaments onto the tree or anywhere, hats, scarves and more onto the snowmen, and set the tree's size."));
        grid.Children.Add(ToyToggle("Sound", "speaker.wave.2", () => settings.soundEnabled, v => settings.soundEnabled = v,
                                    "Quiet wind, fire crackle and sleigh bells. Volume is in Settings."));
        grid.Children.Add(ToyToggle("Music", "music.quarternote.3", () => settings.musicEnabled, v => settings.musicEnabled = v,
                                    () => $"Christmas carols on a music box. Volume is in Settings. {Shortcut.music.label}"));
        live.bind(() => UI.Enable(grid, settings.snowEnabled));
        return grid;
    }

    FrameworkElement PlayTab()
    {
        static void perform(AppAction action) => AppActions.shared.perform(action);
        bool running(AppAction action) => actions.running.Contains(action);
        var grid = new Tiles(4, 8);
        grid.Children.Add(ActionButton("Snowman", "figure.stand", () => perform(AppAction.snowman), null,
            () => $"Builds a snowman on the ground. Three snowballs dragged onto each other make one too. {Shortcut.snowman.label}"));
        grid.Children.Add(ActionButton("Snowball", "circle", () => perform(AppAction.snowball), null,
            "Drops a snowball on the front window. Push it, or drag it: along the drift it grows, and dropped on a bigger ball it stays on top. Three make a snowman."));
        grid.Children.Add(ActionButton("Fight", "circle.circle", () => perform(AppAction.snowballFight), AppAction.snowballFight,
            () => $"Two snowmen have a snowball fight. Join in: hold Ctrl and flick the pointer. {Shortcut.fight.label}"));
        grid.Children.Add(ActionButton("Fox", "hare", () => perform(AppAction.sendFox), AppAction.sendFox,
            () => $"The fox sneaks up for a snowman's scarf. Hit him with a snowball (Ctrl + flick) and he drops it. {Shortcut.fox.label}"));
        grid.Children.Add(ActionButton("Santa", "bell", () => perform(AppAction.callSanta), AppAction.callSanta,
            () => $"Santa climbs down a rope from the top of the screen and leaves a present. {Shortcut.santa.label}"));
        grid.Children.Add(ActionButton("Yeti", "figure.walk", () => perform(AppAction.yeti), AppAction.yeti,
            "Breaks the snowmen, chops the tree down and runs off with the ornaments and presents."));
        grid.Children.Add(ActionButton("Raccoon", "hand.raised", () => perform(AppAction.treeThief), AppAction.treeThief,
            "Makes off with the tree until two snowmen see him off."));
        grid.Children.Add(ActionButton("Ginger", "figure.run", () => perform(AppAction.gingerbread), AppAction.gingerbread,
            () => $"A gingerbread man runs along the snow. Touch him with the pointer three times to catch him. {Shortcut.gingerbread.label}"));
        var plough = ActionButton("Plough", "truck.box", () => perform(AppAction.plough), AppAction.plough,
            () => nonWinterSeason == Season.autumn
                ? $"A gardener blows the fallen leaves off the bottom of the screen. {Shortcut.plough.label}"
                : $"Clears the snow along the bottom of the screen. {Shortcut.plough.label}");
        live.bind(() =>
        {
            var autumn = nonWinterSeason == Season.autumn;
            plough.title = autumn ? "Leaves" : "Plough";
            plough.symbol = autumn ? "wind" : "truck.box";
        });
        grid.Children.Add(plough);
        grid.Children.Add(ActionButton("Drive", "steeringwheel", () => perform(AppAction.drivePlough), AppAction.drivePlough,
            () => running(AppAction.drivePlough) ? "Park the plough."
                : $"The plough follows the pointer along the window top or ground under it, clearing the snow. {Shortcut.drive.label}"));
        grid.Children.Add(ActionButton("Bury", "square.stack.3d.down.forward", () => performClosingPanel(AppAction.bury), AppAction.bury,
            () => running(AppAction.bury) ? "Dig out now." : "Snow buries the screen, then a plough digs you out. Click or press Esc to stop."));
        grid.Children.Add(ActionButton("Frost", "snowflake.circle", () => performClosingPanel(AppAction.frost), AppAction.frost,
            () => running(AppAction.frost) ? "Thaw now." : "Frost covers the screen. Drag to scrape it off; it thaws by itself."));

        var clear = UI.Help(UI.Link("Clear snowballs", () => perform(AppAction.clearSnowballs), "xmark.circle"),
                            "Removes snowballs and snowmen.");
        var tab = UI.VStack(10, grid, UI.HStack(8, clear, UI.Spacer(), UI.Caption("Ctrl + flick throws")));
        live.bind(() => UI.Enable(tab, settings.snowEnabled));
        return tab;
    }

    FrameworkElement Footer()
    {
        var settingsButton = UI.Button("Settings…", () =>
        {
            closePanel?.Invoke();
            SettingsWindow.shared.show();
        }, small: true, help: "Ctrl+,");
        var open = UI.Button("Open SkyDrift", () =>
        {
            closePanel?.Invoke();
            MainWindow.shared.show();
        }, small: true);
        var more = UI.MenuButton("\u22EF", () =>
        {
            var menu = new ContextMenu();
            menu.Items.Add(UI.MenuItem("Gift SkyDrift to a friend…", () => OpenURL(LicenceEntryView.giftURL)));
            if (Updater.shared.isAvailable)
                menu.Items.Add(UI.MenuItem("Check for Updates…", () => Updater.shared.checkForUpdates()));
            var diagnostics = UI.MenuItem("Copy Diagnostics", Diagnostics.copyToPasteboard);
            diagnostics.ToolTip = "Copies screen, taskbar and window-position details (no window titles or contents) for bug reports.";
            menu.Items.Add(diagnostics);
            return menu;
        }, help: "Gift SkyDrift, check for updates, copy diagnostics", chevron: false);
        UI.AutomationName(more, "More");
        var quit = UI.Button("Quit", App.Quit, small: true, help: "Ctrl+Q");
        return UI.HStack(12, settingsButton, open, UI.Spacer(), more, quit);
    }

    /// Bury and frost take over the screen and stop at a click, so the panel gets out of the way
    /// first; otherwise the click that closes the panel would land on the snow and stop it.
    void performClosingPanel(AppAction action)
    {
        if (embedded)
        {
            AppActions.shared.perform(action);
            return;
        }
        closePanel?.Invoke();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, () => AppActions.shared.perform(action));
    }

    public static void OpenURL(Uri url)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true }); }
        catch (Exception e) { Log.Write($"Could not open {url}: {e.Message}"); }
    }

    string liveStatus => weather.status switch
    {
        WeatherService.Status.Idle or WeatherService.Status.Locating => "Finding your approximate location…",
        WeatherService.Status.Denied => "Location is off for this app. Type a city, or allow it in Settings > Privacy & security > Location.",
        WeatherService.Status.Loading => "Getting the forecast…",
        WeatherService.Status.Ready ready =>
            $"Now{(weather.place is { } place ? $" in {place}" : "")}: {ready.state.summary}. Forecast from {weather.source}.",
        WeatherService.Status.Failed failed => $"{failed.message}. Showing snow. Type a city or retry.",
        _ => "",
    };

    /// "12 sleeps until Christmas · Today: a robin", in December (or always, if it is close).
    string? holidayLine
    {
        get
        {
            if (!settings.holidayExtras) return null;
            var calendar = new SeasonCalendar();
            var now = DateTime.UtcNow;
            var days = calendar.daysUntilChristmas(now);
            if (days > 40) return null;
            var line = calendar.countdownText(now);
            if (settings.showAdvent && calendar.adventDay(now) is { } day && Advent.item(day) is { } item)
                line += $" · Today: {item.title}";
            return line;
        }
    }

    string seasonStatus
    {
        get
        {
            var prefix = settings.seasonChoice == AppSettings.SeasonChoice.auto ? "By the calendar: " : "";
            return settings.currentSeason(DateTime.Now) switch
            {
                Season.winter => prefix + "Winter snow.",
                Season.spring => prefix + "Spring blossom petals.",
                Season.summer => prefix + "Summer fireflies and butterflies.",
                _ => prefix + "Autumn leaves.",
            };
        }
    }

    (string few, string many) fallIcons => nonWinterSeason switch
    {
        Season.spring => ("camera.macro", "camera.macro"),
        Season.summer => ("sparkle", "sparkles"),
        Season.autumn => ("leaf", "leaf.fill"),
        _ => settings.weather == AppSettings.Weather.rain ? ("cloud.drizzle", "cloud.heavyrain.fill") : ("cloud.snow", "cloud.snow.fill"),
    };

    FrameworkElement WallpaperMenu()
    {
        var button = UI.MenuButton("", () =>
        {
            var menu = new ContextMenu();
            menu.Items.Add(UI.MenuItem("Your own wallpaper", wallpapers.restore, isChecked: wallpapers.current is null,
                                       enabled: wallpapers.current is not null));
            foreach (var season in Season.allCases)
            {
                menu.Items.Add(new Separator());
                var name = season.rawValue;
                menu.Items.Add(UI.MenuHeader(char.ToUpperInvariant(name[0]) + name[1..]));
                foreach (var scene in Wallpapers.scenes.Where(s => s.season == season))
                {
                    var id = scene.id;
                    menu.Items.Add(UI.MenuItem(scene.title, () => wallpapers.apply(id), isChecked: wallpapers.current == id,
                                               icon: wallpapers.thumbnail(id)));
                }
            }
            return menu;
        }, help: "Puts one of the painted scenes on your desktop. \"Your own wallpaper\" puts yours back.");
        var error = UI.Caption("");
        live.bind(() =>
        {
            button.Content = wallpapers.title(wallpapers.current) + "  \u02C5";
            UI.Enable(button, wallpapers.available);
            error.Text = wallpapers.lastError ?? "";
            UI.Show(error, wallpapers.lastError is not null);
        });
        return UI.VStack(4, UI.HStack(8, UI.Text("Wallpaper"), UI.Spacer(), button), error);
    }

    /// The season falling instead of snow, when Seasons is picked and it is not winter.
    Season? nonWinterSeason
    {
        get
        {
            if (settings.weather != AppSettings.Weather.seasons) return null;
            var season = settings.currentSeason(DateTime.Now);
            return season == Season.winter ? null : season;
        }
    }

    string fallTitle => nonWinterSeason switch
    {
        Season.spring => "Petals",
        Season.summer => "Fireflies",
        Season.autumn => "Leaves",
        _ => settings.weather == AppSettings.Weather.rain ? "Rainfall" : "Snowfall",
    };

    string intensityName
    {
        get
        {
            var i = settings.intensity;
            if (nonWinterSeason is not null)
                return i < 0.25 ? "A few" : i < 0.55 ? "Some" : i < 0.85 ? "Many" : i < 1.05 ? "Lots" : "Loads";
            return i < 0.25 ? "Light" : i < 0.55 ? "Steady" : i < 0.85 ? "Heavy" : i < 1.05 ? "Blizzard" : "Whiteout";
        }
    }

    string? conditionsNote
    {
        get
        {
            var notes = new List<string>();
            if (settings.fadeDuringCalls && calls.inCall)
                notes.Add(calls.cameraInUse ? "Paused: camera in use" : "Paused: microphone in use");
            if (conditions.lowPowerMode) notes.Add("Battery saver: lighter snow at 30 fps");
            else if (conditions.onBattery) notes.Add("On battery: 30 fps");
            if (conditions.reduceMotion) notes.Add("Animation effects off: gentler snow");
            if (remote.focusFilterPaused) notes.Add("Resting for your Focus");
            if (!scheduler.focusRunning && settings.snowOnlyWhenAway && scheduler.quietReason is { } reason) notes.Add(reason);
            return notes.Count == 0 ? null : string.Join(" · ", notes);
        }
    }

    // MARK: Tiles

    /// A square button that is filled with the accent colour while its decoration is out.
    Tile ToyToggle(string title, string symbol, Func<bool> get, Action<bool> set, string? help = null) =>
        ToyToggle(title, symbol, get, set, help is null ? null : () => help);

    Tile ToyToggle(string title, string symbol, Func<bool> get, Action<bool> set, Func<string>? help)
    {
        var tile = new Tile(title, symbol);
        tile.action = () => set(!get());
        live.bind(() =>
        {
            var on = get();
            tile.isOn = on;
            var putting = on ? $"Put away the {title.ToLowerInvariant()}" : $"Put out the {title.ToLowerInvariant()}";
            tile.ToolTip = help is null ? putting : $"{putting}\n{help()}";
        });
        return tile;
    }

    /// A square button for a one-off action, matching `ToyToggle`. Lit while the action is running.
    Tile ActionButton(string title, string symbol, Action action, AppAction? runningAction, string? help) =>
        ActionButton(title, symbol, action, runningAction, help is null ? null : () => help);

    Tile ActionButton(string title, string symbol, Action action, AppAction? runningAction, Func<string>? help)
    {
        var tile = new Tile(title, symbol) { action = action };
        live.bind(() =>
        {
            tile.isOn = runningAction is { } r && actions.running.Contains(r);
            tile.ToolTip = help?.Invoke();
        });
        return tile;
    }

    // MARK: Focus

    /// The focus timer (25 minutes clear, a 5-minute flurry for the break) and step-away snow.
    public static FrameworkElement FocusRow(AppSettings settings, SnowScheduler scheduler, Live live)
    {
        var label = UI.Label("Focus timer", "timer", UI.callout);
        var labelText = label.Children.OfType<TextBlock>().Last();
        var button = new Button
        {
            Content = label,
            HorizontalAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(10, 3, 10, 4),
        };
        button.Click += (_, _) => scheduler.toggleFocus();
        var clock = new TextBlock { FontSize = UI.callout, Foreground = UI.textSecondary, VerticalAlignment = VerticalAlignment.Center };
        clock.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
        live.bind(() =>
        {
            labelText.Text = scheduler.focusRunning ? "Stop focus" : "Focus timer";
            button.ToolTip = $"25 minutes with the screen clear, then a 5-minute flurry for your break, over and over. {Shortcut.focus.label}";
            if (scheduler.focusStartedAt is { } started)
            {
                clock.Text = FocusTimer.text(FocusTimer.phase(started, DateTime.UtcNow));
                UI.Show(clock, true);
            }
            else
            {
                UI.Show(clock, false);
            }
        });
        var away = UI.ToggleRow(live, "Snow only when I step away", null, () => settings.snowOnlyWhenAway,
                                v => settings.snowOnlyWhenAway = v, small: true);
        live.bind(() => away.ToolTip =
            $"Snow starts after {settings.awayMinutes} minutes without the keyboard or mouse, and clears when you're back. The minutes are in Settings > General.");
        return UI.VStack(6, UI.HStack(10, button, clock, UI.Spacer()), away);
    }
}

/// The square used by both toy toggles and action buttons: symbol over a caption. On is a solid accent
/// fill with contrasting text, so the state reads at a glance on any wallpaper behind the panel.
internal sealed class Tile : Border
{
    readonly TextBlock icon;
    readonly TextBlock caption;
    bool on;
    bool hovered;
    public Action? action;

    public Tile(string title, string symbol)
    {
        icon = UI.Icon(symbol, 20);
        caption = new TextBlock
        {
            Text = title,
            FontSize = UI.caption,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        Child = UI.VStack(4, icon, caption);
        ((FrameworkElement)Child).VerticalAlignment = VerticalAlignment.Center;
        MinHeight = 56;
        CornerRadius = new CornerRadius(8);
        BorderThickness = new Thickness(1);
        Padding = new Thickness(2, 6, 2, 6);
        Cursor = Cursors.Hand;
        Focusable = true;
        UI.AutomationName(this, title);
        MouseEnter += (_, _) => { hovered = true; Update(); };
        MouseLeave += (_, _) => { hovered = false; Update(); };
        MouseLeftButtonUp += (_, e) =>
        {
            if (!IsEnabled) return;
            e.Handled = true;
            action?.Invoke();
        };
        KeyDown += (_, e) =>
        {
            if (e.Key is Key.Enter or Key.Space && IsEnabled) { e.Handled = true; action?.Invoke(); }
        };
        ToolTipService.SetInitialShowDelay(this, 600);
        Update();
    }

    public bool isOn
    {
        get => on;
        set
        {
            if (on == value) return;
            on = value;
            Update();
        }
    }

    public string title
    {
        set
        {
            caption.Text = value;
            UI.AutomationName(this, value);
        }
    }

    public string symbol { set => icon.Text = Symbols.glyph(value); }

    void Update()
    {
        Background = on ? UI.accentBrush : (hovered ? UI.subtleFillHover : UI.subtleFill);
        BorderBrush = on ? UI.accentBrush : UI.stroke;
        TextElement.SetForeground(this, on ? UI.onAccent : UI.textPrimary);
        icon.Foreground = on ? UI.onAccent : UI.textPrimary;
        caption.Foreground = on ? UI.onAccent : UI.textPrimary;
        caption.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
        System.Windows.Automation.AutomationProperties.SetItemStatus(this, on ? "On" : "Off");
    }
}

/// The tray panel's window: borderless, rounded, over everything, just above the tray icon (or beside
/// it, with the taskbar on another edge). It closes when it loses focus, like Windows' own flyouts.
internal sealed class MenuPanelWindow
{
    public static readonly MenuPanelWindow shared = new();
    Window? window;
    MenuPanel? panel;
    double hiddenAt = -1;
    Native.RECT anchor;
    bool hasAnchor;

    public bool isOpen => window?.IsVisible ?? false;

    /// A left click on the tray icon, at a point in physical pixels (App.onTrayClick).
    public void toggle(Native.POINT point)
    {
        var rect = Native.TrayIconRect(App.control, 1) ?? new Native.RECT
        {
            left = point.x - 8, right = point.x + 8, top = point.y - 8, bottom = point.y + 8,
        };
        toggle(rect);
    }

    /// The same with the tray icon's rectangle in global points, y up.
    public void toggle(Rect iconRect) => toggle(Screens.ToPixels(iconRect));

    public void toggle(Native.RECT iconPixels)
    {
        // The click on the icon took the focus away and closed the panel a moment ago: leave it closed.
        if (isOpen) { close(); return; }
        if (Clock.now - hiddenAt < 0.35) return;
        anchor = iconPixels;
        hasAnchor = true;
        show();
    }

    public void show()
    {
        if (window is null) Build();
        var w = window!;
        w.Opacity = 0;
        w.Show();
        Place();
        w.Opacity = 1;
        UI.Activate(w);
    }

    public void close()
    {
        if (window is { IsVisible: true } w)
        {
            hiddenAt = Clock.now;
            w.Hide();
        }
    }

    void Build()
    {
        UI.Refresh();
        panel = new MenuPanel(AppSettings.shared, SystemConditions.shared) { closePanel = close };
        var card = new Border
        {
            Child = panel.view,
            Background = UI.panelBackground,
            CornerRadius = new CornerRadius(12),
            BorderBrush = UI.dark ? new SolidColorBrush(Color.FromArgb(0x33, 0, 0, 0)) : new SolidColorBrush(Color.FromArgb(0x24, 0, 0, 0)),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(16),
            Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Direction = 270, Opacity = UI.dark ? 0.45 : 0.22 },
        };
        UI.Apply(card);
        var w = new Window
        {
            Title = "SkyDrift",
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            Topmost = true,
            SizeToContent = SizeToContent.WidthAndHeight,
            Content = card,
            ShowActivated = true,
            UseLayoutRounding = true,
        };
        TextOptions.SetTextFormattingMode(w, TextFormattingMode.Ideal);
        w.Deactivated += (_, _) => close();
        w.Closing += (_, e) =>
        {
            e.Cancel = true;
            close();
        };
        w.SizeChanged += (_, _) => { if (w.IsVisible) Place(); };
        w.PreviewKeyDown += (_, e) =>
        {
            var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            if (e.Key == Key.Escape) { close(); e.Handled = true; }
            else if (ctrl && e.Key == Key.Q) { e.Handled = true; App.Quit(); }
            else if (ctrl && e.Key == Key.OemComma) { e.Handled = true; close(); SettingsWindow.shared.show(); }
        };
        window = w;
    }

    /// Puts the panel next to the tray icon, on the side away from the taskbar, inside the work area.
    void Place()
    {
        if (window is null) return;
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == 0) return;
        var a = hasAnchor ? anchor : DefaultAnchor();
        var center = new Native.POINT { x = (a.left + a.right) / 2, y = (a.top + a.bottom) / 2 };
        var screen = Screens.all.FirstOrDefault(s => center.x >= s.pixels.left && center.x < s.pixels.right &&
                                                     center.y >= s.pixels.top && center.y < s.pixels.bottom) ?? Screens.main;
        if (screen is null) return;
        var scale = System.Windows.Media.VisualTreeHelper.GetDpi(window).DpiScaleX;
        // The window includes a 16-point margin for the shadow; the card sits 12 points from the taskbar.
        var shadow = (int)Math.Round(16 * scale);
        var gap = (int)Math.Round(12 * scale) - shadow;
        int width = (int)Math.Round(window.ActualWidth * scale), height = (int)Math.Round(window.ActualHeight * scale);
        var work = screen.workPixels;
        int x, y;
        if (a.top >= work.bottom - 2)            // taskbar at the bottom (Windows 11 always)
        {
            x = center.x - width / 2;
            y = work.bottom - height - gap;
        }
        else if (a.bottom <= work.top + 2)       // at the top
        {
            x = center.x - width / 2;
            y = work.top + gap;
        }
        else if (a.right <= work.left + 2)       // on the left
        {
            x = work.left + gap;
            y = center.y - height / 2;
        }
        else if (a.left >= work.right - 2)       // on the right
        {
            x = work.right - width - gap;
            y = center.y - height / 2;
        }
        else                                     // in the overflow flyout or the taskbar auto-hides
        {
            x = center.x - width / 2;
            y = a.top - height - gap;
            if (y < work.top) y = a.bottom + gap;
        }
        x = Math.Clamp(x, work.left - shadow, Math.Max(work.left - shadow, work.right - width + shadow));
        y = Math.Clamp(y, work.top - shadow, Math.Max(work.top - shadow, work.bottom - height + shadow));
        Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    /// Bottom right of the main screen, where the tray usually is.
    static Native.RECT DefaultAnchor()
    {
        var work = Screens.main?.workPixels ?? new Native.RECT { right = 1920, bottom = 1040 };
        return new Native.RECT { left = work.right - 60, right = work.right - 40, top = work.bottom + 4, bottom = work.bottom + 24 };
    }
}
