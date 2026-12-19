// Twin of Sources/CozyApp/UI/SettingsView.swift
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CozyKit;

namespace SkyDrift;

/// The Settings window (Ctrl+, from the panel): a row of tabs over a grouped form, as on the Mac.
internal sealed class SettingsWindow
{
    public static readonly SettingsWindow shared = new();
    Window? window;

    static readonly (string title, string symbol, Func<AppSettings, FrameworkElement> make)[] tabs =
    {
        ("General", "gearshape", s => GeneralSettings.make(s)),
        ("Displays", "display.2", s => DisplaySettings.make(s)),
        ("Apps", "app.badge.checkmark", s => AppExclusionSettings.make(s)),
        ("Folders", "folder", _ => FolderIconSettings.make()),
        ("Toys", "snowflake", s => ToySettings.make(s)),
        ("Scenes", "photo.on.rectangle", _ => SceneSettings.make()),
        ("Holidays", "star", s => HolidaySettings.make(s)),
        ("Licence", "key", _ => LicenceSettings.make()),
    };

    public void show()
    {
        if (window is null) Build();
        UI.Activate(window!);
    }

    void Build()
    {
        var w = UI.MakeWindow("SkyDrift Settings", 760, 640, resizable: true);
        w.MinWidth = 520;
        w.MinHeight = 360;
        var pages = new FrameworkElement?[tabs.Length];
        var host = new ContentControl { Focusable = false };
        var bar = new Segmented(tabs.Select(t => (t.title, (string?)t.symbol)), small: true, accentText: true);
        bar.Margin = new Thickness(16, 12, 16, 4);
        void Select(int i)
        {
            pages[i] ??= tabs[i].make(AppSettings.shared);
            host.Content = pages[i];
            bar.selectedIndex = i;
        }
        bar.changed = Select;
        var root = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(bar, Dock.Top);
        root.Children.Add(bar);
        root.Children.Add(host);
        UI.Apply(root);
        w.Content = root;
        Select(0);
        w.Closing += (_, e) =>
        {
            e.Cancel = true;
            w.Hide();
        };
        window = w;
    }
}

internal static class GeneralSettings
{
    public static FrameworkElement make(AppSettings settings)
    {
        var live = new Live();
        var cost = CostMonitor.shared;
        var updater = Updater.shared;
        string? loginError = null;

        // Section 1: the taskbar, what it costs, sign-in.
        var costText = new TextBox
        {
            IsReadOnly = true,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Foreground = UI.textSecondary,
            FontSize = UI.caption,
            Padding = new Thickness(0),
            TextWrapping = TextWrapping.Wrap,
        };
        costText.Typography.NumeralAlignment = FontNumeralAlignment.Tabular;
        live.bind(() => { if (costText.Text != cost.line) costText.Text = cost.line; });
        var costRow = UI.VStack(2,
            UI.Text("What SkyDrift costs right now"),
            costText,
            UI.Caption("CPU is a share of the whole processor, as Task Manager shows it, averaged over 10 seconds."));

        var loginText = UI.Caption("");
        var login = UI.ToggleRow(live, "Open at sign-in", null, () => LoginItem.isEnabled, enabled =>
        {
            loginError = LoginItem.set(enabled);
            live.refresh();
        });
        live.bind(() =>
        {
            if (loginError is not null)
            {
                loginText.Text = loginError;
                loginText.Foreground = UI.red;
                UI.Show(loginText, true);
            }
            else if (LoginItem.needsApproval)
            {
                loginText.Text = "Allow it in Settings > Apps > Startup.";
                loginText.Foreground = UI.textSecondary;
                UI.Show(loginText, true);
            }
            else
            {
                UI.Show(loginText, false);
            }
        });

        var first = UI.Section((string?)null, new UIElement?[]
        {
            UI.ToggleRow(live, "Show SkyDrift in the taskbar",
                         "Off, SkyDrift lives only in the notification area. Open its window from the SkyDrift icon there.",
                         () => settings.showInDock, v => settings.showInDock = v),
            costRow,
            UI.VStack(4, login, loginText),
        });

        // Section 2: staying out of the way.
        var awayPicker = UI.Row("Start snowing after", UI.Picker(live, new (string, int)[]
        {
            ("1 minute", 1), ("2 minutes", 2), ("5 minutes", 5), ("10 minutes", 10), ("15 minutes", 15),
        }, () => settings.awayMinutes, v => settings.awayMinutes = v));
        live.bind(() => UI.Show(awayPicker, settings.snowOnlyWhenAway));
        var second = UI.Section((string?)null, new UIElement?[]
        {
            UI.ToggleRow(live, "Fade out during calls",
                         "While a camera or microphone is in use. Only device status is read; no permission is needed.",
                         () => settings.fadeDuringCalls, v => settings.fadeDuringCalls = v),
            UI.ToggleRow(live, "Keep the front window clear", "No snow settles on the window you're working in.",
                         () => settings.keepFrontWindowClear, v => settings.keepFrontWindowClear = v),
            UI.ToggleRow(live, "Snow only when I step away", "It clears the moment you touch the keyboard or mouse.",
                         () => settings.snowOnlyWhenAway, v => settings.snowOnlyWhenAway = v),
            awayPicker,
            UI.ToggleRow(live, "Show in screen recordings", "Turn off to keep snow out of screenshots and screen sharing.",
                         () => settings.showInScreenRecordings, v => settings.showInScreenRecordings = v),
        });

        // Section 3: the plough and the pointer.
        var third = UI.Section((string?)null, new UIElement?[]
        {
            UI.Row("Plough the bottom", UI.Picker(live, new (string, int)[]
            {
                ("Never", 0), ("Every 15 minutes", 15), ("Every 30 minutes", 30), ("Every hour", 60),
            }, () => settings.autoPloughMinutes, v => settings.autoPloughMinutes = v)),
            UI.ToggleRow(live, "Play with the pointer",
                         "Pass through the snow, leaves or petals on a window top or the taskbar and they fall off. A quick sweep kicks up the drift and parts the falling snow; resting on the drift melts a dip.",
                         () => settings.cursorPlay, v => settings.cursorPlay = v),
        });

        // Updates.
        var versionText = UI.Text("");
        var checkedText = UI.Caption("");
        var checkButton = UI.Button("Check for Updates…", () => updater.checkForUpdates());
        var automatic = UI.ToggleRow(live, "Check for updates automatically", null,
                                     () => updater.automaticallyChecks, v => updater.automaticallyChecks = v);
        var download = UI.ToggleRow(live, "Download and install updates automatically", "Installed the next time SkyDrift quits.",
                                    () => updater.automaticallyDownloads, v => updater.automaticallyDownloads = v);
        var checkRow = UI.HStack(12, UI.Flex(UI.VStack(2, versionText, checkedText)), checkButton);
        var noUpdates = UI.Caption("");
        live.bind(() =>
        {
            var available = updater.isAvailable;
            UI.Show(checkRow, available);
            UI.Show(automatic, available);
            UI.Show(download, available);
            UI.Show(noUpdates, !available);
            versionText.Text = $"SkyDrift {updater.currentVersion}";
            noUpdates.Text = $"SkyDrift {updater.currentVersion}. This build does not update itself.";
            if (updater.lastChecked is { } checkedAt) checkedText.Text = $"Last checked {Dates.relative(checkedAt)}.";
            UI.Show(checkedText, updater.lastChecked is not null);
            checkButton.IsEnabled = updater.canCheck;
            UI.Enable(download, updater.automaticallyChecks);
        });
        var updates = UI.Section("Updates", new UIElement?[] { checkRow, automatic, download, noUpdates });

        // Sound.
        var volume = UI.SliderWithIcons(UI.Slider(live, 0, 1, () => settings.soundVolume, v => settings.soundVolume = v),
                                        "speaker", "speaker.wave.3");
        UI.AutomationName(volume, "Volume");
        live.bind(() => UI.Enable(volume, settings.soundEnabled || settings.musicEnabled));
        var sound = UI.Section("Sound", new UIElement?[]
        {
            UI.ToggleRow(live, "Sound", "Quiet wind, fire crackle and sleigh bells.",
                         () => settings.soundEnabled, v => settings.soundEnabled = v),
            UI.ToggleRow(live, "Christmas music",
                         "Jingle Bells, Deck the Halls, We Wish You a Merry Christmas and Silent Night on a music box. Stops in calls and full-screen video.",
                         () => settings.musicEnabled, v => settings.musicEnabled = v),
            volume,
        });

        var form = UI.Form(first, second, third, updates, sound);
        live.attach(form);
        return form;
    }
}

internal static class DisplaySettings
{
    public static FrameworkElement make(AppSettings settings)
    {
        var live = new Live();
        var holder = new ContentControl { Focusable = false };
        string? shown = null;
        live.bind(() =>
        {
            var screens = Screens.all;
            var signature = string.Join("|", screens.Select(s => s.id));
            if (signature == shown) return;
            shown = signature;
            var names = Native.MonitorNames();
            var list = new List<UIElement?>();
            var index = 0;
            foreach (var screen in screens)
            {
                index++;
                var id = screen.id;
                var name = names.TryGetValue(id, out var friendly) ? friendly : $"Display {index}";
                if (screen.primary) name += " (main)";
                list.Add(UI.ToggleRow(live, name, $"{screen.pixels.width} × {screen.pixels.height}",
                    () => !settings.disabledDisplays.Contains(id),
                    on =>
                    {
                        var disabled = settings.disabledDisplays;
                        if (on) disabled.RemoveAll(d => d == id);
                        else if (!disabled.Contains(id)) disabled.Add(id);
                        settings.disabledDisplays = disabled;
                    }));
            }
            holder.Content = UI.Section("Snow on", list);
        });
        var form = UI.Form(holder);
        live.attach(form);
        return form;
    }
}

internal static class AppExclusionSettings
{
    public static FrameworkElement make(AppSettings settings)
    {
        var live = new Live();
        var empty = UI.Secondary("No apps. Snow shows over every app.");
        var list = new StackPanel();
        string? shown = null;
        live.bind(() =>
        {
            var apps = settings.excludedApps;
            UI.Show(empty, apps.Count == 0);
            var signature = string.Join("|", apps);
            if (signature == shown) return;
            shown = signature;
            list.Children.Clear();
            foreach (var app in apps)
            {
                var name = app;
                var remove = UI.Button("\u2212", () =>
                {
                    var current = settings.excludedApps;
                    current.RemoveAll(a => a == name);
                    settings.excludedApps = current;
                }, small: true, help: "Show snow over this app again");
                UI.AutomationName(remove, $"Remove {AppName(name)}");
                var row = UI.HStack(10, UI.Icon("app", 18, UI.textSecondary), UI.Flex(UI.Text(AppName(name), wrap: false)), remove);
                row.Margin = new Thickness(0, 3, 0, 3);
                list.Children.Add(row);
            }
        });
        var add = UI.Button("Add App…", () => addApp(settings));
        add.HorizontalAlignment = HorizontalAlignment.Right;
        var form = UI.Form(UI.Section("Hide snow while these apps are in front", new UIElement?[] { UI.VStack(4, empty, list) }, add));
        live.attach(form);
        return form;
    }

    /// "zoom.exe" shows as "zoom".
    static string AppName(string process) =>
        process.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? process[..^4] : process;

    static void addApp(AppSettings settings)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Programs (*.exe)|*.exe",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Multiselect = true,
            Title = "Hide snow while these apps are in front",
        };
        if (dialog.ShowDialog() != true) return;
        var apps = settings.excludedApps;
        foreach (var file in dialog.FileNames)
        {
            var id = Path.GetFileName(file).ToLowerInvariant();
            if (!apps.Contains(id)) apps.Add(id);
        }
        settings.excludedApps = apps;
    }
}

/// Christmas folder icons: pick a style, choose folders, put the standard icon back any time.
internal static class FolderIconSettings
{
    public static FrameworkElement make()
    {
        var icons = FolderIcons.shared;
        var live = new Live();
        var style = FolderStyle.snowy;
        var message = UI.Caption("");
        UI.Show(message, false);
        void Say(string text)
        {
            message.Text = text;
            UI.Show(message, true);
        }

        // The styles, three to a row.
        var grid = new Tiles(3, 8);
        var wells = new List<(FolderStyle style, Border border)>();
        foreach (var option in FolderStyle.allCases)
        {
            var o = option;
            var picture = UI.Picture($"folder_{o.rawValue}", height: 64);
            var border = new Border
            {
                Child = UI.VStack(4, picture, new TextBlock { Text = o.title, FontSize = UI.caption, HorizontalAlignment = HorizontalAlignment.Center }),
                Padding = new Thickness(6),
                CornerRadius = new CornerRadius(8),
                Cursor = System.Windows.Input.Cursors.Hand,
            };
            UI.AutomationName(border, o.title);
            border.MouseLeftButtonUp += (_, _) =>
            {
                style = o;
                live.refresh();
            };
            wells.Add((o, border));
            grid.Children.Add(border);
        }
        live.bind(() =>
        {
            foreach (var (s, border) in wells)
            {
                var chosen = s == style;
                border.Background = chosen ? UI.accentSoft : Brushes.Transparent;
                border.BorderBrush = chosen ? UI.accentBrush : UI.stroke;
                border.BorderThickness = new Thickness(chosen ? 2 : 1);
            }
        });

        var choose = UI.Button("Choose Folders…", () =>
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog
            {
                Multiselect = true,
                Title = $"Choose folders to give the {style.title.ToLowerInvariant()} icon.",
            };
            if (dialog.ShowDialog() != true || dialog.FolderNames.Length == 0) return;
            var urls = dialog.FolderNames;
            var failed = icons.dress(urls, style);
            if (failed.Count == 0)
                Say(urls.Length == 1 ? "Done." : $"Done: {urls.Length} folders.");
            else
                Say($"Couldn't change {string.Join(", ", failed.Select(f => Path.GetFileName(f)))}. Some system folders can't have their icon changed.");
            live.refresh();
        });

        var top = UI.Section((string?)null, new UIElement?[] { grid, choose, message },
            UI.Footer("Changes the icon File Explorer shows for the folders you choose. Nothing inside them changes."));

        // Automatic.
        var dressHome = UI.Button("Dress Desktop, Documents and Downloads", () =>
        {
            var result = icons.dressHomeFolders(style);
            Say(result.failed == 0
                ? $"Done: {result.done} folders."
                : $"Done: {result.done} folders. {result.failed} couldn't be changed.");
            live.refresh();
        });
        var autoCaption = UI.Caption("");
        var autoSwitch = new Switch { changed = v => icons.autoDressDesktop = v };
        UI.AutomationName(autoSwitch, "Dress new Desktop folders");
        var autoRow = UI.HStack(12, UI.Flex(UI.VStack(2, UI.Text("Dress new Desktop folders"), autoCaption)), autoSwitch);
        var autoStyle = UI.Row("Style for new folders",
            UI.Picker(live, FolderStyle.allCases.Select(s => (s.title, s)).ToList(), () => icons.autoStyle, s => icons.autoStyle = s));
        var restoreToggle = UI.ToggleRow(live, "Put icons back after the holidays", null,
                                         () => icons.restoreAfterHolidays, v => icons.restoreAfterHolidays = v);
        var date = new DatePicker { MinWidth = 150, HorizontalAlignment = HorizontalAlignment.Right };
        date.SelectedDateChanged += (_, _) =>
        {
            if (Live.updating > 0 || date.SelectedDate is not { } d) return;
            icons.restoreDate = d;
        };
        var dateRow = UI.Row("On", date);
        live.bind(() =>
        {
            autoSwitch.isOn = icons.autoDressDesktop;
            autoCaption.Text = $"New folders on the Desktop get the {icons.autoStyle.title.ToLowerInvariant()} icon.";
            UI.Show(autoStyle, icons.autoDressDesktop);
            UI.Show(dateRow, icons.restoreAfterHolidays);
            if (date.SelectedDate != icons.restoreDate.Date) date.SelectedDate = icons.restoreDate.Date;
        });
        var automatic = UI.Section("Automatic", new UIElement?[] { dressHome, autoRow, autoStyle, restoreToggle, dateRow },
            UI.Footer("Only folders directly inside these places. Code projects, apps and hidden folders are left alone."));

        // Dressed folders.
        var dressedList = new StackPanel();
        var dressed = UI.Section("Dressed folders", new UIElement?[]
        {
            dressedList,
            UI.Button("Restore All", () => { icons.restoreAll(); live.refresh(); }),
        });
        string? shown = null;
        live.bind(() =>
        {
            UI.Show(dressed, icons.dressed.Count > 0);
            var signature = string.Join("|", icons.dressed.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key}={p.Value}"));
            if (signature == shown) return;
            shown = signature;
            dressedList.Children.Clear();
            foreach (var path in icons.dressed.Keys.OrderBy(k => k, StringComparer.Ordinal))
            {
                var p = path;
                var picture = UI.Picture($"folder_{icons.dressed[p].rawValue}", 22, 22);
                var name = UI.Help(UI.Text(Path.GetFileName(p.TrimEnd('\\', '/')), wrap: false), p);
                var row = UI.HStack(8, picture, UI.Flex(name), UI.Button("Restore", () => { icons.restore(p); live.refresh(); }, small: true));
                row.Margin = new Thickness(0, 3, 0, 3);
                dressedList.Children.Add(row);
            }
        });

        var form = UI.Form(top, automatic, dressed);
        live.attach(form);
        return form;
    }
}

/// Winter toys: what the snowman wears, which toys are on, and how to play with them.
internal static class ToySettings
{
    public static FrameworkElement make(AppSettings settings)
    {
        var live = new Live();
        static void perform(AppAction a) => AppActions.shared.perform(a);
        static FrameworkElement buttons(params Button[] list)
        {
            var wrap = new WrapPanel();
            foreach (var b in list)
            {
                b.Margin = new Thickness(0, 0, 8, 6);
                wrap.Children.Add(b);
            }
            return wrap;
        }
        FrameworkElement speed(string title, Func<double> get, Action<double> set) =>
            UI.Row(title, new Border
            {
                Width = 220,
                Child = UI.SliderWithIcons(UI.Slider(live, AppSettings.visitorSpeeds.lowerBound, AppSettings.visitorSpeeds.upperBound, get, set),
                                           "tortoise", "hare"),
            });

        var snowman = UI.Section("Snowman", new UIElement?[]
        {
            UI.Row("Scarf", UI.Picker(live, SnowmanScarf.allCases.Select(s => (s.title, s)).ToList(),
                                      () => settings.snowmanScarf, v => settings.snowmanScarf = v)),
            UI.ToggleRow(live, "Hat", null, () => settings.snowmanHat, v => settings.snowmanHat = v),
            UI.Row("Holding", UI.Picker(live, SnowmanHolding.allCases.Select(h => (h.title, h)).ToList(),
                                        () => settings.snowmanHolding, v => settings.snowmanHolding = v)),
            buttons(UI.Button("Build a snowman", () => perform(AppAction.snowman)),
                    UI.Button("Snowball fight", () => perform(AppAction.snowballFight)),
                    UI.Button("Gingerbread man", () => perform(AppAction.gingerbread)),
                    UI.Button("Send the fox", () => perform(AppAction.sendFox)),
                    UI.Button("Call Santa", () => perform(AppAction.callSanta)),
                    UI.Button("Yeti", () => perform(AppAction.yeti)),
                    UI.Button("Tree thief", () => perform(AppAction.treeThief))),
            speed("Yeti's speed", () => settings.yetiSpeed, v => settings.yetiSpeed = v),
            speed("Raccoon's speed", () => settings.thiefSpeed, v => settings.thiefSpeed = v),
            buttons(UI.Button("Decorate the tree", () => perform(AppAction.decorateTree)),
                    UI.Button("Decorations toolbar", () => perform(AppAction.decorations)),
                    UI.Button("Put ornaments away", () => perform(AppAction.clearOrnaments))),
        });

        FrameworkElement captioned(string title, string caption, Func<bool> get, Action<bool> set) =>
            UI.ToggleRow(live, title, caption, get, set);

        var toys = UI.Section("Toys", new UIElement?[]
        {
            captioned("Fox companion", "A little fox lives on your desktop: he walks the bottom of the screen and the tops of windows, rides a window you move, naps while you work and jumps down when his window closes. Click him and he laughs.",
                      () => settings.foxCompanion, v => settings.foxCompanion = v),
            captioned("The fox", "Comes now and then for a snowman's scarf. Hit it with a snowball to make it drop it.",
                      () => settings.foxEnabled, v => settings.foxEnabled = v),
            captioned("Icicles while you're away", "They grow along the top of the screen and window tops when the PC is left alone, and snow settles faster. They melt when you're back.",
                      () => settings.iciclesEnabled, v => settings.iciclesEnabled = v),
            UI.Button("Grow icicles now", () => perform(AppAction.previewIcicles),
                      help: "Shows them fully grown for half a minute, then they drip and melt."),
            captioned("Light show", "The window lights run chases and pulses on a beat instead of twinkling.",
                      () => settings.lightShow, v => settings.lightShow = v),
            captioned("Ice rink on Spotify and Media Player", "The bottom of the player window freezes over, with skaters you can push with the pointer.",
                      () => settings.iceRink, v => settings.iceRink = v),
            captioned("Campfire on the taskbar", "The campfire sits on the taskbar instead of on the ground.",
                      () => settings.campfireOnDock, v => settings.campfireOnDock = v),
            captioned("Throw snowballs", "Hold Ctrl and flick the pointer.", () => settings.throwEnabled, v => settings.throwEnabled = v),
            captioned("Snowblower", "Hold Shift and move the pointer over snow.", () => settings.snowblowerEnabled, v => settings.snowblowerEnabled = v),
        });

        static FrameworkElement shortcut(string keys, string text)
        {
            var key = UI.Text(keys, UI.callout, FontWeights.SemiBold);
            key.Width = 150;
            return UI.HStack(8, key, UI.Flex(UI.Text(text, UI.callout, brush: UI.textSecondary)));
        }
        var play = UI.Section("How to play", new UIElement?[]
        {
            shortcut("Ctrl + flick", "Throw a snowball where you flick."),
            shortcut("Shift + move", "Run the snowblower over snow on a window top or the ground."),
            shortcut("Alt + sweep", "Roll a snowball out of the drift. Push it; it grows as it rolls."),
            shortcut("Drag a snowball", "Pick it up and drop it on a bigger one. Stack three for a snowman, as big as its balls. Dragged along the drift, it grows."),
            shortcut("Brush the snow", "Move the pointer through the snow, leaves or petals on a window top or the taskbar and they fall to the bottom."),
            shortcut("Drive", "In the panel: the plough follows the pointer along the window or ground under it."),
            shortcut("Gingerbread", "Touch him with the pointer three times to catch him."),
        });

        var reset = UI.Button("Put the keys back as they were", () => settings.hotKeyLetters = new Dictionary<string, string>());
        live.bind(() => UI.Show(reset, settings.hotKeyLetters.Count > 0));
        var keyRows = new List<UIElement?> { UI.ToggleRow(live, "Keyboard shortcuts", null, () => settings.shortcutsEnabled, v => settings.shortcutsEnabled = v) };
        foreach (var item in Shortcut.allCases) keyRows.Add(ShortcutKeyRow.make(item, settings, live));
        keyRows.Add(reset);
        var keys = UI.Section("Keyboard shortcuts", keyRows,
            UI.Footer("Ctrl, Alt and the Windows key together, from any app. Pick another letter for any of them, or Off. SkyDrift hears only these keys, so no permission is needed. If another app already uses one, that app keeps it."));

        var form = UI.Form(snowman, toys, play, keys);
        live.attach(form);
        return form;
    }
}

/// The painted scenes: on the desktop as wallpaper, and in the screen saver.
internal static class SceneSettings
{
    public static FrameworkElement make()
    {
        var wallpapers = Wallpapers.shared;
        var saver = ScreenSaverInstaller.shared;
        var live = new Live();

        // Wallpaper.
        var scenes = UI.VStack(10);
        foreach (var season in Season.allCases)
        {
            var list = Wallpapers.scenes.Where(s => s.season == season).ToList();
            if (list.Count == 0) continue;
            var name = season.rawValue;
            scenes.Add(UI.Text(char.ToUpperInvariant(name[0]) + name[1..], UI.caption, FontWeights.SemiBold, UI.textSecondary));
            var grid = new Tiles(0, 10, minimum: 120);
            foreach (var scene in list) grid.Children.Add(SceneTile(scene, wallpapers, live));
            scenes.Add(grid);
        }
        var own = UI.Button("Your own wallpaper", () => wallpapers.restore());
        var ownText = UI.Caption("");
        var error = UI.Text("", UI.caption, brush: UI.red);
        var notPackaged = UI.Secondary("The scenes are only in the packaged app.");
        var ownRow = UI.HStack(12, own, UI.Spacer(), ownText);
        live.bind(() =>
        {
            var available = wallpapers.available;
            UI.Show(scenes, available);
            UI.Show(ownRow, available);
            UI.Show(notPackaged, !available);
            own.IsEnabled = wallpapers.current is not null;
            ownText.Text = wallpapers.current is null ? "Your own picture is on the desktop." : "Click another scene to change it.";
            error.Text = wallpapers.lastError ?? "";
            UI.Show(error, available && wallpapers.lastError is not null);
        });
        var wallpaper = UI.Section("Wallpaper", new UIElement?[] { UI.VStack(10, scenes, ownRow, error, notPackaged) },
            UI.Footer("Click a scene to put it on the desktop of every display, under the snow. \"Your own wallpaper\" puts back the picture you had."));

        // Screen saver.
        var status = UI.Text("", brush: UI.textSecondary);
        var install = UI.Button("Install Screen Saver", () => { if (saver.install()) saver.openSystemSettings(); });
        var update = UI.Button("Update Screen Saver", () => saver.install());
        var choose = UI.Button("Choose in Screen Saver Settings…", () => saver.openSystemSettings());
        var start = UI.Button("Start Now", () => saver.startNow());
        var remove = UI.Button("Remove", () => saver.uninstall());
        var saverMessage = UI.Text("", UI.caption, brush: UI.red);
        live.bind(() =>
        {
            var state = saver.state;
            status.Text = state switch
            {
                ScreenSaverInstaller.State.unavailable => "Only in the packaged app",
                ScreenSaverInstaller.State.notInstalled => "Not installed",
                ScreenSaverInstaller.State.outdated => "An older version is installed",
                _ => "Installed",
            };
            UI.Show(install, state == ScreenSaverInstaller.State.notInstalled);
            UI.Show(update, state == ScreenSaverInstaller.State.outdated);
            UI.Show(choose, state == ScreenSaverInstaller.State.installed);
            UI.Show(start, state == ScreenSaverInstaller.State.installed);
            UI.Show(remove, state is ScreenSaverInstaller.State.installed or ScreenSaverInstaller.State.outdated);
            saverMessage.Text = saver.message ?? "";
            UI.Show(saverMessage, saver.message is not null);
        });
        var saverSection = UI.Section("Screen saver", new UIElement?[]
        {
            UI.Row("Status", status),
            UI.HStack(8, install, update, choose, start, UI.Spacer(), remove),
            saverMessage,
        }, UI.Footer("The same scenes, with snow, petals, fireflies or leaves falling, when your PC is idle. Install adds it to Windows; then pick SkyDrift in Screen Saver Settings (Windows only lets you choose the screen saver there). Its Settings… button there chooses the scenes and how often they change. Start Now shows whichever screen saver is chosen."));

        var form = UI.Form(wallpaper, saverSection);
        form.IsVisibleChanged += (_, _) => { if (form.IsVisible) saver.refresh(); };
        live.attach(form);
        return form;
    }

    static FrameworkElement SceneTile(Wallpapers.Scene scene, Wallpapers wallpapers, Live live)
    {
        var id = scene.id;
        var picture = new Border
        {
            CornerRadius = new CornerRadius(6),
            Background = UI.quaternary,
            ClipToBounds = true,
        };
        var frame = new Border { CornerRadius = new CornerRadius(6), Child = picture };
        var title = UI.Text(scene.title, UI.caption, wrap: false);
        var tile = new Border { Child = UI.VStack(4, frame, title), Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand };
        UI.AutomationName(tile, scene.title);
        tile.SizeChanged += (_, e) => picture.Height = e.NewSize.Width * 9 / 16;
        tile.MouseLeftButtonUp += (_, _) => wallpapers.apply(id);
        var loaded = false;
        live.bind(() =>
        {
            if (!loaded && wallpapers.thumbnail(id, 128) is { } image)
            {
                loaded = true;
                picture.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
            }
            var current = wallpapers.current == id;
            frame.BorderBrush = current ? UI.accentBrush : UI.stroke;
            frame.BorderThickness = new Thickness(current ? 3 : 1);
            title.Foreground = current ? UI.textPrimary : UI.textSecondary;
            tile.ToolTip = current ? "On your desktop now" : $"Put {scene.title} on the desktop";
        });
        return tile;
    }
}

internal static class HolidaySettings
{
    public static FrameworkElement make(AppSettings settings)
    {
        var live = new Live();
        static void perform(AppAction a) => AppActions.shared.perform(a);
        var toggles = UI.Section((string?)null, new UIElement?[]
        {
            UI.ToggleRow(live, "Holiday extras",
                         "Christmas countdown in the panel, Santa all day on Christmas Day, fireworks for the first minutes of New Year.",
                         () => settings.holidayExtras, v => settings.holidayExtras = v),
            UI.ToggleRow(live, "Advent surprise (1 to 24 December)",
                         "A new picture every day. A dot on the SkyDrift icon in the notification area says it's out, until you open the panel.",
                         () => settings.showAdvent, v => settings.showAdvent = v),
            UI.ToggleRow(live, "Drift until Christmas",
                         "From 1 December the drift along the bottom grows a little deeper each day, with a marker counting down to the 25th.",
                         () => settings.driftUntilChristmas, v => settings.driftUntilChristmas = v),
            UI.ToggleRow(live, "Southern hemisphere (for Seasons)", null,
                         () => settings.southernHemisphere, v => settings.southernHemisphere = v),
        });
        var tryIt = UI.Section("Try it now", new UIElement?[]
        {
            UI.HStack(8,
                UI.Button("New Year fireworks", () => perform(AppAction.previewNewYear)),
                UI.Button("Christmas Day Santa", () => perform(AppAction.previewChristmas)),
                UI.Button("Wake-up snow puff", () => perform(AppAction.previewNotchPuff))),
        });
        var form = UI.Form(toggles, tryIt);
        live.attach(form);
        return form;
    }
}

/// One Ctrl-Alt-Win shortcut with a menu of letters. Taking a letter another shortcut has turns that
/// one off until it is given another.
internal static class ShortcutKeyRow
{
    public static FrameworkElement make(Shortcut shortcut, AppSettings settings, Live live)
    {
        var options = new List<(string, string)> { ("Off", "") };
        options.AddRange(HotKeyLetters.all.Select(letter => (Shortcut.modifiersSymbol + letter, letter)));
        var picker = UI.Picker(live, options,
            () => Shortcut.keys(settings.hotKeyLetters).TryGetValue(shortcut.name, out var key) ? key : "",
            letter =>
            {
                var chosen = settings.hotKeyLetters;
                if (letter.Length > 0)
                    foreach (var (name, key) in chosen.ToList())
                        if (key == letter && name != shortcut.name) chosen[name] = "";
                if (letter == shortcut.defaultKey) chosen.Remove(shortcut.name);
                else chosen[shortcut.name] = letter;
                // Its own default letter may still be another shortcut's choice: keep it explicit then.
                if (letter == shortcut.defaultKey && chosen.Values.Contains(letter)) chosen[shortcut.name] = letter;
                settings.hotKeyLetters = chosen;
            }, minWidth: 170);
        return UI.Row(shortcut.title, picker);
    }
}
