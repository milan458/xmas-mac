// Twin of Sources/CozyApp/UI/DecorationsToolbar.swift
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using CozyKit;

namespace SkyDrift;

/// The decorations toolbar: a small floating window with every ornament, to drag onto the tree or
/// anywhere on the screen, and the tree's size; and, on its Snowmen page, hats, scarves and things to
/// hold, to drag onto the snowmen. Opened from the tray panel, the Toys page and Settings > Toys; it
/// stays over other windows until closed, and keeps its place. Clicking it doesn't take the focus from
/// the app in front (the Mac's non-activating panel).
internal sealed class DecorationsToolbar
{
    public static readonly DecorationsToolbar shared = new();
    const string frameName = "SkyDriftDecorations";
    Window? panel;

    /// Set by the overlay: a press on an ornament in the toolbar, at this global point (points, y up). The
    /// new ornament follows the pointer until the button comes up.
    public Action<Ornament.Kind, Double2>? onTake { get; set; }
    /// The same for something a snowman wears.
    public Action<Wear, Double2>? onTakeWear { get; set; }
    /// The toolbar's frame (global points, y up) while it is open, for putting ornaments back; null when closed.
    public Action<Rect?>? onFrame { get; set; }
    /// It opened or closed.
    public Action? onOpenChange { get; set; }

    public bool isOpen => panel?.IsVisible ?? false;

    public void toggle()
    {
        if (isOpen) panel?.Close();
        else show();
    }

    public void show()
    {
        if (panel is null)
        {
            var w = UI.MakeWindow("Decorations", 420, 230, resizable: false);
            w.WindowStyle = WindowStyle.ToolWindow;
            w.SizeToContent = SizeToContent.WidthAndHeight;
            w.Topmost = true;
            w.ShowInTaskbar = false;
            w.ShowActivated = false;
            var content = new DecorationsView(AppSettings.shared).view;
            UI.Apply(content);
            w.Content = content;
            w.SourceInitialized += (_, _) =>
            {
                // Never activated by a click: the app in front keeps the keyboard.
                var hwnd = new WindowInteropHelper(w).Handle;
                var style = Native.GetWindowLongPtr(hwnd, Native.GWL_EXSTYLE);
                Native.SetWindowLongPtr(hwnd, Native.GWL_EXSTYLE, style | (nint)Native.WS_EX_NOACTIVATE);
            };
            if (!UIState.RestoreFrame(frameName, w, size: false))
            {
                // Bottom right of the main screen, clear of the taskbar.
                w.WindowStartupLocation = WindowStartupLocation.Manual;
                w.Loaded += (_, _) => PlaceDefault(w);
            }
            w.LocationChanged += (_, _) => Moved(w);
            w.SizeChanged += (_, _) => Moved(w);
            w.Closing += (_, e) =>
            {
                e.Cancel = true;
                UIState.SaveFrame(frameName, w);
                w.Hide();
                onFrame?.Invoke(null);
                w.Dispatcher.BeginInvoke(() => onOpenChange?.Invoke());
            };
            panel = w;
        }
        panel.Show();
        onFrame?.Invoke(frame);
        onOpenChange?.Invoke();
    }

    void Moved(Window w)
    {
        if (!w.IsVisible) return;
        onFrame?.Invoke(frame);
    }

    /// The window's frame in global points (y up), or null while it is closed.
    public Rect? frame
    {
        get
        {
            if (panel is not { IsVisible: true } w) return null;
            var hwnd = new WindowInteropHelper(w).Handle;
            return hwnd != 0 && Native.GetWindowRect(hwnd, out var r) ? Screens.ToGlobal(r) : null;
        }
    }

    static void PlaceDefault(Window w)
    {
        var hwnd = new WindowInteropHelper(w).Handle;
        if (hwnd == 0 || Screens.main is not { } screen || !Native.GetWindowRect(hwnd, out var r)) return;
        var margin = (int)Math.Round(24 * screen.dpiScale);
        var work = screen.workPixels;
        Native.SetWindowPos(hwnd, 0, work.right - r.width - margin, work.bottom - r.height - margin, 0, 0,
                            Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
    }
}

internal static class OrnamentKindTitles
{
    extension(Ornament.Kind kind)
    {
        public string title => kind switch
        {
            Ornament.Kind.baubleRed => "Red bauble",
            Ornament.Kind.baubleGold => "Gold bauble",
            Ornament.Kind.baubleBlue => "Blue bauble",
            Ornament.Kind.baubleGreen => "Green bauble",
            Ornament.Kind.star => "Star (for the top)",
            Ornament.Kind.bell => "Bell",
            Ornament.Kind.candycane => "Candy cane",
            Ornament.Kind.pinecone => "Pine cone",
            Ornament.Kind.gingerbread => "Gingerbread",
            Ornament.Kind.robin => "Robin",
            Ornament.Kind.icicle => "Icicle",
            Ornament.Kind.snowflake => "Snowflake",
            Ornament.Kind.heart => "Heart",
            _ => "Little present",
        };
    }
}

/// The toolbar's content. The Tree page: the ornaments in two rows, the tree's switch and size, then
/// the tree's visitors with their speeds. The Snowmen page: what they can wear and hold.
internal sealed class DecorationsView
{
    readonly AppSettings settings;
    readonly AppActions actions = AppActions.shared;
    readonly Live live = new();
    public readonly FrameworkElement view;

    /// `@AppStorage("decorations.page")`.
    static string page
    {
        get => UIState.GetString("decorations.page") ?? "tree";
        set => UIState.Set("decorations.page", value);
    }

    static Tiles Wells() => new(7, 6, fixedWidth: 46);

    public DecorationsView(AppSettings settings)
    {
        this.settings = settings;
        var picker = Segmented.Bound(live, new (string, string)[] { ("Tree", "tree"), ("Snowmen", "snowmen") },
                                     () => page, p => page = p);
        UI.AutomationName(picker, "Decorate");
        var tree = Tree();
        var snowmen = Snowmen();
        live.bind(() =>
        {
            UI.Show(snowmen, page == "snowmen");
            UI.Show(tree, page != "snowmen");
        });
        picker.changed += _ => live.refresh();
        var stack = UI.VStack(12, picker, tree, snowmen);
        stack.Margin = new Thickness(14);
        stack.Width = 392;
        view = stack;
        live.attach(view);
    }

    FrameworkElement Snowmen()
    {
        var wells = Wells();
        foreach (var wear in Wear.allCases)
        {
            var w = wear;
            wells.Children.Add(new PictureWell(w.file, w.title, p => DecorationsToolbar.shared.onTakeWear?.Invoke(w, p)));
        }
        static void perform(AppAction a) => AppActions.shared.perform(a);
        return UI.VStack(12,
            wells,
            UI.Caption("Drag one onto a snowman: a new hat replaces his old one. Drag it off him to take it off, or onto another snowman."),
            UI.Divider(),
            UI.HStack(8,
                UI.Button("Build a snowman", () => perform(AppAction.snowman), small: true, help: "Builds a snowman on the ground to dress."),
                UI.Spacer(),
                UI.Button("As in Settings", () => perform(AppAction.dressSnowmen), small: true,
                          help: "Every snowman back in the hat, scarf and things chosen in Settings > Toys."),
                UI.Button("Take all off", () => perform(AppAction.undressSnowmen), small: true,
                          help: "Takes everything off every snowman.")));
    }

    FrameworkElement Tree()
    {
        var wells = Wells();
        foreach (var kind in Ornament.Kind.allCases)
        {
            var k = kind;
            wells.Children.Add(new PictureWell(k.file, k.title, p => DecorationsToolbar.shared.onTake?.Invoke(k, p)));
        }
        static void perform(AppAction a) => AppActions.shared.perform(a);

        var treeSwitch = new Switch(small: true) { changed = v => settings.showTree = v };
        UI.AutomationName(treeSwitch, "Tree");
        var size = UI.Slider(live, AppSettings.treeSizes.lowerBound, AppSettings.treeSizes.upperBound,
                             () => settings.treeSize, v => settings.treeSize = v,
                             help: "The tree's size. A big tree on a window needs room above it, or it stands on the ground.");
        UI.AutomationName(size, "Tree size");
        live.bind(() =>
        {
            treeSwitch.isOn = settings.showTree;
            UI.Enable(size, settings.showTree);
        });
        var treeRow = UI.HStack(10,
            UI.Text("Tree", UI.callout), treeSwitch,
            UI.Icon("tree", UI.caption, UI.textSecondary),
            UI.Flex(size),
            UI.Icon("tree", UI.title3, UI.textSecondary));

        return UI.VStack(12,
            wells,
            UI.Caption("Drag one onto the tree or anywhere on the screen, as many as you like. Drop one back here to put it away."),
            UI.Divider(),
            treeRow,
            UI.HStack(8,
                UI.Button("Decorate the tree", () => perform(AppAction.decorateTree), small: true,
                          help: "Every ornament on the tree, the star on top."),
                UI.Spacer(),
                UI.Button("Put all away", () => perform(AppAction.clearOrnaments), small: true,
                          help: "Takes every ornament off the tree and the desktop.")),
            UI.Divider(),
            visitor(AppAction.yeti, "Yeti", "yeti_smug", () => settings.yetiSpeed, v => settings.yetiSpeed = v,
                    "Breaks the snowmen, chops the tree down and runs off with the ornaments and presents."),
            visitor(AppAction.treeThief, "Raccoon", "thief_smug", () => settings.thiefSpeed, v => settings.thiefSpeed = v,
                    "Makes off with the tree until two snowmen see him off."));
    }

    /// A visitor: his button (lit while he is here) and how fast he goes.
    FrameworkElement visitor(AppAction action, string title, string picture, Func<double> get, Action<double> set, string help)
    {
        var image = (FrameworkElement?)UI.Picture(picture, 28, 28) ?? new FrameworkElement { Width = 28, Height = 28 };
        var button = UI.Button(title, () => AppActions.shared.perform(action), small: true, help: help);
        button.Width = 86;
        button.HorizontalContentAlignment = HorizontalAlignment.Left;
        live.bind(() => button.Content = actions.running.Contains(action) ? "Send away" : title);
        var speed = UI.Slider(live, AppSettings.visitorSpeeds.lowerBound, AppSettings.visitorSpeeds.upperBound, get, set,
                              help: $"How fast the {title.ToLowerInvariant()} moves.");
        UI.AutomationName(speed, $"{title}'s speed");
        return UI.HStack(10, image, button,
            UI.Icon("tortoise", UI.caption, UI.textSecondary),
            UI.Flex(speed),
            UI.Icon("hare", UI.caption, UI.textSecondary));
    }
}

/// One ornament, or one thing for a snowman, in the toolbar. Pressing on it takes a new one, which
/// follows the pointer. The press is taken even though the toolbar never becomes active.
internal sealed class PictureWell : Border
{
    public PictureWell(string file, string title, Action<Double2> onPress)
    {
        Width = Height = 46;
        CornerRadius = new CornerRadius(8);
        Background = UI.subtleFill;
        Cursor = Cursors.Hand;
        if (UI.Picture(file) is { } image)
        {
            image.Margin = new Thickness(5);
            Child = image;
        }
        UI.Help(this, title);
        UI.AutomationName(this, title);
        MouseEnter += (_, _) => Background = UI.accentSoft;
        MouseLeave += (_, _) => Background = UI.subtleFill;
        MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            onPress(Pointer.location);
        };
    }
}
