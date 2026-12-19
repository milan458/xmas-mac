// Twin of Sources/CozyApp/UI/MainWindow.swift
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CozyKit;

namespace SkyDrift;

/// The pages of the main window (docs/CHANGE_PLAN.md, 2.3). Built from the views the panel and
/// Settings already use, so nothing is duplicated.
internal enum MainPage { home, toys, pet, scenes, holidays, displays, apps, folders, general, licence }

internal static class MainPageExtensions
{
    extension(MainPage page)
    {
        public string title => page switch
        {
            MainPage.home => "Home",
            MainPage.toys => "Toys",
            MainPage.pet => "Fox",
            MainPage.scenes => "Scenes",
            MainPage.holidays => "Seasons and holidays",
            MainPage.displays => "Displays",
            MainPage.apps => "Apps",
            MainPage.folders => "Folders",
            MainPage.general => "General",
            _ => "Licence",
        };

        public string symbol => page switch
        {
            MainPage.home => "house",
            MainPage.toys => "snowflake",
            MainPage.pet => "pawprint",
            MainPage.scenes => "photo.on.rectangle",
            MainPage.holidays => "star",
            MainPage.displays => "display.2",
            MainPage.apps => "app.badge.checkmark",
            MainPage.folders => "folder",
            MainPage.general => "gearshape",
            _ => "key",
        };
    }

    extension(MainPage)
    {
        public static IReadOnlyList<MainPage> play => [MainPage.home, MainPage.toys, MainPage.pet, MainPage.scenes];
        public static IReadOnlyList<MainPage> setup =>
            [MainPage.holidays, MainPage.displays, MainPage.apps, MainPage.folders, MainPage.general, MainPage.licence];
    }
}

/// The window's content: a sidebar of pages (play first, then Settings) and the page beside it.
internal sealed class MainWindowView
{
    readonly AppSettings settings;
    readonly SystemConditions conditions;
    readonly bool firstLaunch;
    readonly Dictionary<MainPage, FrameworkElement> pages = new();
    readonly Dictionary<MainPage, Border> items = new();
    readonly ContentControl detail = new() { Focusable = false };
    readonly TextBlock heading;
    MainPage page;
    public readonly FrameworkElement view;

    public MainWindowView(AppSettings settings, SystemConditions conditions, MainPage page, bool firstLaunch)
    {
        this.settings = settings;
        this.conditions = conditions;
        this.firstLaunch = firstLaunch;
        this.page = page;

        var list = UI.VStack(2);
        foreach (var item in MainPage.play) list.Add(Item(item));
        var settingsHeader = UI.Text("Settings", UI.caption, FontWeights.SemiBold, UI.textSecondary);
        settingsHeader.Margin = new Thickness(12, 14, 0, 4);
        list.Add(settingsHeader);
        foreach (var item in MainPage.setup) list.Add(Item(item));
        list.Margin = new Thickness(8, 12, 8, 12);
        var sidebar = new Border
        {
            Width = 210,
            Background = UI.sidebarBackground,
            Child = UI.Scroll(list),
        };

        heading = UI.Text("", UI.title2, FontWeights.SemiBold);
        heading.Margin = new Thickness(20, 16, 20, 0);
        var right = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(heading, Dock.Top);
        right.Children.Add(heading);
        right.Children.Add(detail);

        var root = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(sidebar, Dock.Left);
        root.Children.Add(sidebar);
        root.Children.Add(right);
        UI.Apply(root);
        view = root;
        select(page);
    }

    Border Item(MainPage item)
    {
        var marker = new Border
        {
            Width = 3,
            Height = 16,
            CornerRadius = new CornerRadius(1.5),
            Background = UI.accentBrush,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Hidden,
        };
        var row = UI.HStack(10, marker, UI.Icon(item.symbol, 15), UI.Flex(UI.Text(item.title, wrap: false)));
        var border = new Border
        {
            Child = row,
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(0, 7, 8, 7),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Focusable = true,
            Tag = marker,
        };
        UI.AutomationName(border, item.title);
        border.MouseEnter += (_, _) => { if (page != item) border.Background = UI.subtleFill; };
        border.MouseLeave += (_, _) => { if (page != item) border.Background = Brushes.Transparent; };
        border.MouseLeftButtonUp += (_, _) => select(item);
        border.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Enter or Key.Space) { e.Handled = true; select(item); }
        };
        items[item] = border;
        return border;
    }

    public void select(MainPage item)
    {
        page = item;
        foreach (var (key, border) in items)
        {
            var chosen = key == item;
            border.Background = chosen ? UI.subtleFillHover : Brushes.Transparent;
            ((Border)border.Tag).Visibility = chosen ? Visibility.Visible : Visibility.Hidden;
            System.Windows.Automation.AutomationProperties.SetItemStatus(border, chosen ? "Selected" : "");
        }
        heading.Text = item.title;
        if (!pages.TryGetValue(item, out var content))
        {
            content = Detail(item);
            pages[item] = content;
        }
        detail.Content = content;
    }

    FrameworkElement Detail(MainPage item) => item switch
    {
        MainPage.home => Home(),
        MainPage.toys => ToyGallery.make(settings),
        MainPage.pet => PetPage.make(settings),
        MainPage.scenes => SceneSettings.make(),
        MainPage.holidays => HolidaySettings.make(settings),
        MainPage.displays => DisplaySettings.make(settings),
        MainPage.apps => AppExclusionSettings.make(settings),
        MainPage.folders => FolderIconSettings.make(),
        MainPage.general => GeneralSettings.make(settings),
        _ => LicenceSettings.make(),
    };

    FrameworkElement Home()
    {
        var picture = HomePicture.make(settings);
        picture.Margin = new Thickness(20, 16, 20, 0);
        var tour = UI.Button("Take the tour", () => TourView.show(Window.GetWindow(view), settings));
        tour.Margin = new Thickness(20, 0, 20, 0);
        FrameworkElement? note = null;
        if (firstLaunch)
        {
            note = UI.Label("Snow is on. It settles on this window too.", "snowflake", UI.callout, brush: UI.textSecondary);
            note.Margin = new Thickness(20, 0, 20, 0);
        }
        var panel = new MenuPanel(settings, conditions, embedded: true).view;
        return UI.Scroll(UI.VStack(12, picture, tour, note, panel));
    }
}

/// The main window: opened on first launch, by starting SkyDrift again while it runs, and from "Open
/// SkyDrift" in the tray panel. Closing it doesn't quit; the snow runs with no window open.
internal sealed class MainWindow
{
    public static readonly MainWindow shared = new();
    const string shownKey = "mainWindowShown";
    const string frameName = "SkyDriftMain";
    Window? window;

    /// True until the window has been shown once on this PC.
    public static bool neverShown => !UIState.GetBool(shownKey);

    MainWindowView? view;

    /// Opens the window; a page given goes to that page even if the window is already open (links,
    /// the panel's buttons).
    public void show(MainPage? page = null)
    {
        if (window is not null && page is MainPage chosen) view?.select(chosen);
        if (window is null)
        {
            var view = new MainWindowView(AppSettings.shared, SystemConditions.shared, page ?? MainPage.home,
                                          firstLaunch: neverShown);
            this.view = view;
            var w = UI.MakeWindow("SkyDrift", 820, 600, resizable: true);
            w.MinWidth = 720;
            w.MinHeight = 540;
            w.Content = view.view;
            UIState.RestoreFrame(frameName, w, size: true);
            w.Deactivated += (_, _) => UIState.SaveFrame(frameName, w);
            w.Closing += (_, e) =>
            {
                e.Cancel = true;
                UIState.SaveFrame(frameName, w);
                w.Hide();
            };
            // "Show SkyDrift in the taskbar": a taskbar button while the window is open.
            void Taskbar() => w.ShowInTaskbar = AppSettings.shared.showInDock;
            Taskbar();
            AppSettings.shared.Changed += Taskbar;
            window = w;
        }
        UIState.Set(shownKey, true);
        UI.Activate(window);
    }
}

/// The top of Home: one of SkyDrift's own painted scenes, the one on the desktop if SkyDrift put it
/// there, else one for the season, changing each day.
internal static class HomePicture
{
    public static FrameworkElement make(AppSettings settings)
    {
        var wallpapers = Wallpapers.shared;
        var live = new Live();
        var picture = new Border
        {
            Height = 170,
            MaxWidth = 480,
            HorizontalAlignment = HorizontalAlignment.Left,
            CornerRadius = new CornerRadius(14),
        };
        var caption = new TextBlock { FontSize = UI.caption, FontWeight = FontWeights.Medium, Foreground = UI.textPrimary };
        var capsule = new Border
        {
            Child = caption,
            Padding = new Thickness(8, 4, 8, 4),
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(UI.dark ? Color.FromArgb(0xC0, 0x2C, 0x2C, 0x2C) : Color.FromArgb(0xD0, 0xF9, 0xF9, 0xF9)),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(10),
        };
        var grid = new Grid { MaxWidth = 480, HorizontalAlignment = HorizontalAlignment.Left };
        grid.Children.Add(picture);
        grid.Children.Add(capsule);
        string? shown = null;
        live.bind(() =>
        {
            var current = scene(settings);
            var image = current is { } s ? wallpapers.thumbnail(s.id, 480) : null;
            UI.Show(grid, image is not null);
            if (current is not { } chosen || image is null || chosen.id == shown) return;
            shown = chosen.id;
            picture.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
            picture.Width = 480;
            caption.Text = chosen.title;
            UI.AutomationName(grid, chosen.title);
        });
        live.attach(grid, seconds: 5);
        return grid;
    }

    static Wallpapers.Scene? scene(AppSettings settings)
    {
        var wallpapers = Wallpapers.shared;
        if (wallpapers.current is { } current && Wallpapers.scenes.Any(s => s.id == current))
            return Wallpapers.scenes.First(s => s.id == current);
        var season = settings.currentSeason(DateTime.Now);
        var choices = Wallpapers.scenes.Where(s => s.season == season).ToList();
        if (choices.Count == 0) return Wallpapers.scenes.Count > 0 ? Wallpapers.scenes[0] : null;
        var day = DateTime.Now.DayOfYear;
        return choices[day % choices.Count];
    }
}
