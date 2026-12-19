// Twin of Sources/CozyApp/UI/ToyGallery.swift
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SkyDrift;

/// The main window's Toys page (docs/CHANGE_PLAN.md, 2.3): every toy as a tile with its picture, one
/// line, and its button or switch. Pictures are the finished art the toys themselves use; a toy
/// without one shows a symbol.
internal static class ToyGallery
{
    public static FrameworkElement make(AppSettings settings)
    {
        var live = new Live();
        var actions = AppActions.shared;

        FrameworkElement action(AppAction action, string title, string? picture, string symbol, string line, Shortcut? shortcut = null)
        {
            var button = UI.Button("Go", () => AppActions.shared.perform(action), small: true);
            button.HorizontalAlignment = HorizontalAlignment.Right;
            var tile = new ToyTile(title, line, picture, symbol, shortcut, button);
            live.bind(() =>
            {
                var running = actions.running.Contains(action);
                button.Content = running ? "Stop" : "Go";
                tile.lit = running;
            });
            return tile;
        }

        FrameworkElement toggle(string title, string? picture, string symbol, string line, Func<bool> get, Action<bool> set)
        {
            var control = new Switch(small: true) { changed = set };
            UI.AutomationName(control, title);
            var tile = new ToyTile(title, line, picture, symbol, null, control);
            live.bind(() =>
            {
                control.isOn = get();
                tile.lit = control.isOn;
            });
            return tile;
        }

        FrameworkElement section(string title, string caption, params FrameworkElement[] tiles)
        {
            var grid = new Tiles(0, 12, minimum: 170);
            foreach (var tile in tiles) grid.Children.Add(tile);
            return UI.VStack(10, UI.VStack(2, UI.Title3(title), UI.Secondary(caption, UI.callout)), grid);
        }

        var content = UI.VStack(22,
            section("Play now", "Each one starts at once, on your desktop.",
                action(AppAction.callSanta, "Call Santa", "santa_rope_wave", "bell",
                       "Climbs down from the top of the screen with a present.", Shortcut.santa),
                action(AppAction.snowman, "Build a snowman", "hat", "figure.stand",
                       "Three balls, a scarf and a hat, on the ground.", Shortcut.snowman),
                action(AppAction.snowball, "Roll a snowball", null, "circle.fill",
                       "Push it, or drag it onto a bigger one. Three make a snowman."),
                action(AppAction.snowballFight, "Snowball fight", null, "circle.circle",
                       "Two snowmen throw at each other. Join in with Ctrl and a flick.", Shortcut.fight),
                action(AppAction.gingerbread, "Gingerbread man", "gingerbread_run", "figure.run",
                       "Runs along the snow. Touch him three times to catch him.", Shortcut.gingerbread),
                action(AppAction.sendFox, "Send the fox", "fox_sneak", "hare",
                       "Sneaks up for a snowman's scarf. A snowball makes him drop it.", Shortcut.fox),
                action(AppAction.drivePlough, "Drive the plough", "plough", "steeringwheel",
                       "Follows the pointer and clears the snow under it.", Shortcut.drive),
                action(AppAction.plough, "Plough the bottom", "snowblower", "truck.box",
                       "Clears the drift along the bottom of the screen.", Shortcut.plough),
                action(AppAction.bury, "Bury the desktop", null, "square.stack.3d.down.forward",
                       "Snow fills the screen, then a plough digs you out. Esc stops it."),
                action(AppAction.frost, "Frost the screen", null, "snowflake.circle",
                       "Drag to scrape it off; it thaws by itself."),
                action(AppAction.previewIcicles, "Grow icicles", "icicles_2", "drop",
                       "Fully grown for half a minute, then they drip and melt.")),
            section("The tree", "Dress it, or let someone come for it.",
                action(AppAction.decorateTree, "Decorate the tree", "orn_star", "star",
                       "Every ornament on the tree, the star on top. Drag them off and about."),
                action(AppAction.decorations, "Decorations toolbar", "orn_bauble_red", "shippingbox",
                       "Fourteen ornaments to drag onto the tree or anywhere, and the tree's size."),
                action(AppAction.clearOrnaments, "Put them away", null, "archivebox",
                       "Takes every ornament off the tree and the desktop."),
                action(AppAction.yeti, "Yeti", "yeti_smug", "figure.walk",
                       "Hates snowmen and trees: breaks the snowmen, chops the tree, runs off with the ornaments and gifts."),
                action(AppAction.treeThief, "Tree thief", "thief_smug", "hand.raised",
                       "A raccoon makes off with the tree. Two snowmen pop up to see him off.")),
            section("On your desktop", "Stay until you turn them off.",
                toggle("Christmas tree", "tree", "tree", "Sways a little. Shake its window and it topples.",
                       () => settings.showTree, v => settings.showTree = v),
                toggle("Gift", "gift", "gift", "A present on your desktop, to open.",
                       () => settings.showGift, v => settings.showGift = v),
                toggle("Campfire", "campfire_logs", "flame", "A log fire that crackles (with Sound on).",
                       () => settings.showCampfire, v => settings.showCampfire = v),
                toggle("Window lights", "bulb", "lightbulb", "Along the top of the front window.",
                       () => settings.showLights, v => settings.showLights = v),
                toggle("Light show", null, "music.note", "The lights chase and pulse on a beat.",
                       () => settings.lightShow, v => settings.lightShow = v),
                toggle("Santa's sleigh", "sleigh", "moon.stars", "Flies across now and then and drops a present.",
                       () => settings.showSanta, v => settings.showSanta = v),
                toggle("Stockings", "stocking_red", "sparkles", "Hang from the top of the screen.",
                       () => settings.showStockings, v => settings.showStockings = v),
                toggle("Ice rink", "ice_rink", "figure.skating", "Spotify and Media Player freeze over, with skaters to push.",
                       () => settings.iceRink, v => settings.iceRink = v),
                toggle("Advent surprise", "advent_snowglobe", "calendar", "A new little picture every day, 1 to 24 December.",
                       () => settings.showAdvent, v => settings.showAdvent = v)),
            section("With the pointer", "No buttons: just move.",
                toggle("Throw snowballs", null, "hand.point.up.left", "Hold Ctrl and flick the pointer.",
                       () => settings.throwEnabled, v => settings.throwEnabled = v),
                toggle("Snowblower", "snowblower", "wind", "Hold Shift and move over snow.",
                       () => settings.snowblowerEnabled, v => settings.snowblowerEnabled = v),
                toggle("Pointer in the snow", null, "hand.draw", "A quick pointer parts the falling snow; a resting one melts the drift.",
                       () => settings.cursorPlay, v => settings.cursorPlay = v),
                toggle("Fox companion", "fox_companion", "pawprint", "Lives on your desktop and window tops. Click him.",
                       () => settings.foxCompanion, v => settings.foxCompanion = v),
                toggle("The fox visits", "fox_smug", "hare", "Now and then, for a snowman's scarf.",
                       () => settings.foxEnabled, v => settings.foxEnabled = v),
                toggle("Icicles while you're away", "icicles_1", "drop", "They grow when the PC is left alone.",
                       () => settings.iciclesEnabled, v => settings.iciclesEnabled = v)),
            UI.HStack(12,
                UI.Button("Clear snowballs and snowmen", () => AppActions.shared.perform(AppAction.clearSnowballs)),
                UI.Spacer(),
                UI.Caption("Snowman's scarf, hat and keyboard shortcuts are in Settings > Toys.")));
        content.Margin = new Thickness(20);
        var view = UI.Scroll(content);
        live.attach(view);
        return view;
    }
}

/// One toy: its picture (or symbol) in a tinted well, its name and control, a line about it, and its
/// shortcut. Outlined in the accent colour while it is out or running.
internal sealed class ToyTile : Border
{
    bool isLit;

    public ToyTile(string title, string line, string? picture, string symbol, Shortcut? shortcut, FrameworkElement control)
    {
        var well = new Border { CornerRadius = new CornerRadius(10), Background = UI.quaternary, Height = 84 };
        if (UI.Picture(picture) is { } image)
        {
            image.Margin = new Thickness(10);
            well.Child = image;
        }
        else
        {
            well.Child = UI.Icon(symbol, 30, UI.textSecondary);
        }
        control.VerticalAlignment = VerticalAlignment.Center;
        var label = shortcut is { } s ? s.label : "";
        var shortcutText = label.Length > 0
            ? new TextBlock { Text = label, FontSize = UI.caption2, FontFamily = UI.monoFont, Foreground = UI.textTertiary }
            : null;
        Child = UI.VStack(8,
            well,
            UI.HStack(4, UI.Flex(UI.Text(title, UI.headline, FontWeights.SemiBold)), control),
            UI.Caption(line),
            shortcutText);
        Padding = new Thickness(10);
        CornerRadius = new CornerRadius(12);
        Background = UI.cardBackground;
        lit = false;
    }

    public bool lit
    {
        get => isLit;
        set
        {
            isLit = value;
            BorderBrush = value ? UI.accentBrush : UI.cardStroke;
            BorderThickness = new Thickness(value ? 1.5 : 1);
        }
    }
}

/// The toys' own pictures, loaded once for the tiles.
internal static class ToyPicture
{
    static readonly Dictionary<string, BitmapSource?> cache = new();

    public static BitmapSource? image(string name)
    {
        if (cache.TryGetValue(name, out var cached)) return cached;
        BitmapSource? image = null;
        try
        {
            using var stream = TextureLibrary.OpenResource($"Toys/{name}.png");
            if (stream is not null)
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.StreamSource = stream;
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                bitmap.EndInit();
                // Big atlases are scaled down: the UI shows them at a few hundred pixels at most.
                image = bitmap.PixelWidth > 1024
                    ? new TransformedBitmap(bitmap, new ScaleTransform(1024.0 / bitmap.PixelWidth, 1024.0 / bitmap.PixelWidth))
                    : bitmap;
                image.Freeze();
            }
        }
        catch (Exception e) { Log.Write($"Picture {name} unreadable: {e.Message}"); }
        cache[name] = image;
        return image;
    }
}
