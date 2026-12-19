// Twin of Sources/CozyApp/UI/TourView.swift
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CozyKit;

namespace SkyDrift;

/// "Take the tour" from Home: a few pages, each with a picture and something to try at once. Never
/// shown by itself; the first launch stays a window with the snow already falling (docs/PLAN.md, 4).
internal static class TourView
{
    readonly record struct Page(string title, string text, string? scene, string? picture);

    static readonly Page[] pages =
    {
        new("Snow that settles",
            "Snow piles up on your window tops and the taskbar. Drag a window slowly and the snow rides along; shake it and the snow falls off onto whatever is below.",
            "winter_village", null),
        new("Pick your weather",
            "Snow, rain, the real forecast where you are, or the seasons: leaves in autumn, petals in spring.",
            "autumn_lane", null),
        new("Play with it",
            "Roll a snowball out of the drift with Alt, stack three for a snowman, or drive the plough along the bottom of the screen.",
            null, "plough"),
        new("Christmas visitors",
            "Santa climbs down from the top of the screen with a present, the fox comes for a snowman's scarf, and a gingerbread man runs along the snow.",
            null, "santa_rope_wave"),
        new("Scenes for your desktop",
            "Twelve painted scenes for your wallpaper and screen saver, from a snowy village to a summer beach.",
            "winter_cabin", null),
        new("Always in the notification area",
            "The SkyDrift icon by the clock has the quick controls. Ctrl-Alt-Win shortcuts work from any app. Close this window any time; the snow keeps falling.",
            "winter_lanterns", null),
    };

    /// Shows the tour as a sheet on `owner`.
    public static void show(Window? owner, AppSettings settings)
    {
        var window = UI.MakeWindow("SkyDrift", 520, 560, resizable: false);
        window.ShowInTaskbar = false;
        if (owner is { IsVisible: true })
        {
            window.Owner = owner;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        var live = new Live();
        var page = 0;

        var picture = new Border { Height = 220, CornerRadius = new CornerRadius(14), ClipToBounds = true };
        var count = UI.Text("", UI.caption, FontWeights.Medium, UI.textSecondary);
        var title = UI.Text("", UI.title2, FontWeights.SemiBold);
        var text = UI.Secondary("");
        var tryIt = new ContentControl { MinHeight = 28, Focusable = false };

        var close = UI.Button("Close", window.Close);
        close.IsCancel = true;
        Action refresh = () => { };
        var back = UI.Button("Back", () => { page--; refresh(); });
        var next = UI.AccentButton("Next", () => { page++; refresh(); });
        var done = UI.AccentButton("Done", window.Close);
        var buttons = UI.HStack(8, close, UI.Spacer(), back, next, done);

        // Something to try on each page, done at once on the desktop behind the window.
        var weatherPicker = Segmented.Bound(live, Enum.GetValues<AppSettings.Weather>().Select(w => (AppSettings.Title(w), w)).ToList(),
                                            () => settings.weather, w => settings.weather = w);
        weatherPicker.MaxWidth = 320;
        weatherPicker.HorizontalAlignment = HorizontalAlignment.Left;
        static void perform(AppAction a) => AppActions.shared.perform(a);
        var tries = new FrameworkElement?[]
        {
            null,
            weatherPicker,
            UI.HStack(8, UI.Button("Build a snowman", () => perform(AppAction.snowman)),
                         UI.Button("Drive the plough", () => perform(AppAction.drivePlough))),
            UI.HStack(8, UI.Button("Call Santa", () => perform(AppAction.callSanta)),
                         UI.Button("Send the fox", () => perform(AppAction.sendFox)),
                         UI.Button("Gingerbread man", () => perform(AppAction.gingerbread))),
            Wallpapers.shared.available
                ? UI.Button("Use this scene as my wallpaper", () => Wallpapers.shared.apply("winter_cabin"))
                : null,
            null,
        };

        void Update()
        {
            var current = pages[page];
            picture.Child = null;
            picture.Background = UI.quaternary;
            if (current.scene is { } scene && Wallpapers.shared.thumbnail(scene, 520) is { } image)
            {
                picture.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
            }
            else if (UI.Picture(current.picture) is { } toy)
            {
                toy.Margin = new Thickness(24);
                picture.Child = toy;
            }
            count.Text = $"{page + 1} of {pages.Length}";
            title.Text = current.title;
            text.Text = current.text;
            tryIt.Content = tries[page];
            UI.Show(back, page > 0);
            UI.Show(next, page < pages.Length - 1);
            UI.Show(done, page == pages.Length - 1);
            next.IsDefault = page < pages.Length - 1;
            done.IsDefault = page == pages.Length - 1;
        }

        refresh = Update;

        var body = UI.VStack(16, picture, count, title, text, tryIt);
        var root = new DockPanel { LastChildFill = true, Margin = new Thickness(24) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(body);
        UI.Apply(root);
        window.Content = root;
        Update();
        live.attach(root);
        window.ShowDialog();
    }
}
