using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using CozyKit;
using Size = System.Windows.Size;

namespace SkyDrift;

/// The small kit the Windows UI is built from (no Swift twin: it stands in for SwiftUI's stacks, grids,
/// switches and segmented pickers). Standard controls (buttons, sliders, combo boxes, text boxes, check
/// boxes) wear WPF's own Fluent (Windows 11) styles; the few SwiftUI controls Windows lacks are drawn
/// here in the same colours. Light or dark follows the Windows app theme, like the Mac follows its
/// appearance.
internal static class UI
{
    public static bool dark { get; private set; }
    public static Color accent { get; private set; }
    public static Brush accentBrush = Brushes.SteelBlue, onAccent = Brushes.White, accentSoft = Brushes.LightBlue;
    public static Brush textPrimary = Brushes.Black, textSecondary = Brushes.Gray, textTertiary = Brushes.Gray;
    public static Brush windowBackground = Brushes.White, panelBackground = Brushes.White, sidebarBackground = Brushes.White;
    public static Brush cardBackground = Brushes.White, cardStroke = Brushes.LightGray, subtleFill = Brushes.Transparent;
    public static Brush subtleFillHover = Brushes.Transparent, stroke = Brushes.LightGray, quaternary = Brushes.LightGray;
    public static Brush selectedFill = Brushes.White, red = Brushes.Red, orange = Brushes.Orange;

    public static readonly FontFamily textFont = new("Segoe UI Variable Text, Segoe UI");
    public static readonly FontFamily displayFont = new("Segoe UI Variable Display, Segoe UI");
    public static readonly FontFamily monoFont = new("Cascadia Mono, Consolas");
    /// The symbols stand-in for SF Symbols: Unicode pictographs from the Windows symbol fonts, which WPF
    /// draws in one colour like a template image.
    public static readonly FontFamily symbolFont = new("Segoe UI Symbol, Segoe UI Emoji");

    // The type ramp, SwiftUI's styles at Windows sizes.
    public const double caption2 = 11, caption = 12, callout = 13, body = 14, headline = 14, title3 = 18, title2 = 22;

    static UI() => Refresh();

    /// Reads the Windows theme and accent colour again (called whenever a window opens).
    public static void Refresh()
    {
        dark = ReadDword(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme") == 0;
        accent = ReadAccent(dark);
        Color primary = dark ? Colors.White : Color.FromRgb(0x1A, 0x1A, 0x1A);
        accentBrush = Freeze(new SolidColorBrush(accent));
        onAccent = Freeze(new SolidColorBrush(dark ? Colors.Black : Colors.White));
        accentSoft = Freeze(new SolidColorBrush(Color.FromArgb(0x2E, accent.R, accent.G, accent.B)));
        textPrimary = Freeze(new SolidColorBrush(primary));
        textSecondary = Freeze(new SolidColorBrush(dark ? Color.FromArgb(0xC8, 255, 255, 255) : Color.FromArgb(0xA0, 0, 0, 0)));
        textTertiary = Freeze(new SolidColorBrush(dark ? Color.FromArgb(0x8A, 255, 255, 255) : Color.FromArgb(0x72, 0, 0, 0)));
        windowBackground = Freeze(new SolidColorBrush(dark ? Color.FromRgb(0x20, 0x20, 0x20) : Color.FromRgb(0xF3, 0xF3, 0xF3)));
        sidebarBackground = Freeze(new SolidColorBrush(dark ? Color.FromRgb(0x1C, 0x1C, 0x1C) : Color.FromRgb(0xEE, 0xEE, 0xEE)));
        panelBackground = Freeze(new SolidColorBrush(dark ? Color.FromRgb(0x2C, 0x2C, 0x2C) : Color.FromRgb(0xF9, 0xF9, 0xF9)));
        cardBackground = Freeze(new SolidColorBrush(dark ? Color.FromRgb(0x2B, 0x2B, 0x2B) : Color.FromRgb(0xFD, 0xFD, 0xFD)));
        cardStroke = Freeze(new SolidColorBrush(dark ? Color.FromArgb(0x1A, 255, 255, 255) : Color.FromArgb(0x14, 0, 0, 0)));
        subtleFill = Freeze(new SolidColorBrush(Color.FromArgb(0x10, primary.R, primary.G, primary.B)));
        subtleFillHover = Freeze(new SolidColorBrush(Color.FromArgb(0x1C, primary.R, primary.G, primary.B)));
        stroke = Freeze(new SolidColorBrush(Color.FromArgb(0x1F, primary.R, primary.G, primary.B)));
        quaternary = Freeze(new SolidColorBrush(Color.FromArgb(0x14, primary.R, primary.G, primary.B)));
        selectedFill = Freeze(new SolidColorBrush(dark ? Color.FromRgb(0x45, 0x45, 0x45) : Colors.White));
        red = Freeze(new SolidColorBrush(dark ? Color.FromRgb(0xFF, 0x99, 0xA4) : Color.FromRgb(0xC4, 0x2B, 0x1C)));
        orange = Freeze(new SolidColorBrush(dark ? Color.FromRgb(0xFC, 0xE1, 0x00) : Color.FromRgb(0x9D, 0x5D, 0x00)));
    }

    static Brush Freeze(SolidColorBrush b)
    {
        b.Freeze();
        return b;
    }

    static int? ReadDword(string key, string name)
    {
        try { return Registry.CurrentUser.OpenSubKey(key)?.GetValue(name) is int v ? v : null; }
        catch (Exception) { return null; }
    }

    /// The accent as Windows 11 uses it for controls: a darker shade on light, a lighter one on dark.
    static Color ReadAccent(bool dark)
    {
        try
        {
            if (Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent")
                    ?.GetValue("AccentPalette") is byte[] palette && palette.Length >= 32)
            {
                var i = dark ? 1 : 4; // Light2 on dark, Dark1 on light
                return Color.FromRgb(palette[i * 4], palette[i * 4 + 1], palette[i * 4 + 2]);
            }
        }
        catch (Exception) { }
        return dark ? Color.FromRgb(0x60, 0xCD, 0xFF) : Color.FromRgb(0x00, 0x5F, 0xB8);
    }

    /// Fonts, colours and WPF's Fluent control styles for a window's content.
    public static void Apply(FrameworkElement root)
    {
        TextElement.SetFontFamily(root, textFont);
        TextElement.SetFontSize(root, body);
        TextElement.SetForeground(root, textPrimary);
        try
        {
            var theme = dark ? "Dark" : "Light";
            root.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.{theme}.xaml"),
            });
        }
        catch (Exception e) { Log.Write($"Fluent styles unavailable, using the classic ones: {e.Message}"); }
    }

    /// A window in SkyDrift's look (Settings, the main window, the licence window and the others).
    public static Window MakeWindow(string title, double width, double height, bool resizable)
    {
        Refresh();
        var window = new Window
        {
            Title = title,
            Width = width,
            Height = height,
            Background = windowBackground,
            ResizeMode = resizable ? ResizeMode.CanResize : ResizeMode.CanMinimize,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            UseLayoutRounding = true,
            SnapsToDevicePixels = true,
        };
        TextOptions.SetTextFormattingMode(window, TextFormattingMode.Ideal);
        window.SourceInitialized += (_, _) => DarkTitleBar(window);
        if (AppIcon() is { } icon) window.Icon = icon;
        return window;
    }

    /// The window's title bar follows the dark theme (DWMWA_USE_IMMERSIVE_DARK_MODE), and Windows 11
    /// rounds its corners.
    public static void DarkTitleBar(Window window)
    {
        var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        if (hwnd == 0) return;
        int on = dark ? 1 : 0;
        Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, sizeof(int));
        int round = Native.DWMWCP_ROUND;
        Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
    }

    static ImageSource? appIcon;
    static bool appIconTried;

    static ImageSource? AppIcon()
    {
        if (appIconTried) return appIcon;
        appIconTried = true;
        try
        {
            using var stream = TextureLibrary.OpenResource("SkyDrift.ico");
            if (stream is null) return null;
            var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            appIcon = decoder.Frames.OrderByDescending(f => f.PixelWidth).FirstOrDefault();
            appIcon?.Freeze();
        }
        catch (Exception) { }
        return appIcon;
    }

    /// Brings a window to the front and gives it the keyboard (`NSApp.activate`, `makeKeyAndOrderFront`).
    public static void Activate(Window window)
    {
        if (!window.IsVisible) window.Show();
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
        var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        if (hwnd != 0) Native.SetForegroundWindow(hwnd);
    }

    // MARK: Text

    public static TextBlock Text(string text, double size = body, FontWeight? weight = null, Brush? brush = null,
                                 bool wrap = true)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis,
        };
        if (weight is { } w) block.FontWeight = w;
        if (brush is not null) block.Foreground = brush;
        if (size >= title3) block.FontFamily = displayFont;
        return block;
    }

    /// `.font(.caption).foregroundStyle(.secondary)`.
    public static TextBlock Caption(string text) => Text(text, caption, brush: textSecondary);
    public static TextBlock Secondary(string text, double size = body) => Text(text, size, brush: textSecondary);
    public static TextBlock Headline(string text) => Text(text, headline, FontWeights.SemiBold);
    public static TextBlock Title3(string text) => Text(text, title3, FontWeights.SemiBold);

    /// An SF Symbol's stand-in.
    public static TextBlock Icon(string symbol, double size = 16, Brush? brush = null)
    {
        var block = new TextBlock
        {
            Text = Symbols.glyph(symbol),
            FontFamily = symbolFont,
            FontSize = size,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
        };
        if (brush is not null) block.Foreground = brush;
        return block;
    }

    /// SwiftUI's `Label`: a symbol, then the title.
    public static Stack Label(string title, string symbol, double size = body, FontWeight? weight = null, Brush? brush = null)
    {
        var text = Text(title, size, weight, brush);
        return HStack(6, Icon(symbol, size + 1, brush), Flex(text));
    }

    // MARK: Layout

    public static Stack VStack(double spacing, params UIElement?[] children) => new Stack(false, spacing, children);
    public static Stack HStack(double spacing, params UIElement?[] children) => new Stack(true, spacing, children);

    /// SwiftUI's `Spacer()`: takes the room left in an HStack.
    public static FrameworkElement Spacer(double minLength = 0)
    {
        var spacer = new FrameworkElement { MinWidth = minLength };
        Stack.SetFlex(spacer, true);
        return spacer;
    }

    /// Marks a child of an HStack to take the room left (`.frame(maxWidth: .infinity)`).
    public static T Flex<T>(T element) where T : UIElement
    {
        Stack.SetFlex(element, true);
        return element;
    }

    public static FrameworkElement Divider() => new Border
    {
        Height = 1,
        Background = stroke,
        Margin = new Thickness(0, 2, 0, 2),
        SnapsToDevicePixels = true,
    };

    public static T Pad<T>(T element, double all) where T : FrameworkElement
    {
        element.Margin = new Thickness(all);
        return element;
    }

    public static T Help<T>(T element, string? help) where T : FrameworkElement
    {
        if (!string.IsNullOrEmpty(help))
        {
            element.ToolTip = help;
            ToolTipService.SetInitialShowDelay(element, 600);
        }
        return element;
    }

    /// `.disabled(!on)`: switches the element off and fades it as SwiftUI does.
    public static void Enable(UIElement element, bool on, double dim = 0.45)
    {
        element.IsEnabled = on;
        element.Opacity = on ? 1 : dim;
    }

    public static void Show(UIElement element, bool visible) =>
        element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

    /// A rounded card (`.background(.background.secondary, in: RoundedRectangle(...))` with a hairline).
    public static Border Card(UIElement content, double radius = 8, double padding = 12)
    {
        return new Border
        {
            Child = content,
            CornerRadius = new CornerRadius(radius),
            Background = cardBackground,
            BorderBrush = cardStroke,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(padding),
        };
    }

    /// A vertical scroll view with SkyDrift's padding.
    public static ScrollViewer Scroll(UIElement content) => new()
    {
        Content = content,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        Focusable = false,
    };

    // MARK: Controls

    public static Button Button(string title, Action action, bool small = false, string? help = null)
    {
        var button = new Button
        {
            Content = title,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Padding = small ? new Thickness(10, 3, 10, 4) : new Thickness(12, 5, 12, 6),
            FontSize = small ? callout : body,
            Focusable = true,
        };
        button.Click += (_, _) => action();
        Help(button, help);
        return button;
    }

    /// `.buttonStyle(.borderedProminent)`: Windows' accent button.
    public static Button AccentButton(string title, Action action, bool small = false)
    {
        var button = Button(title, action, small);
        button.SetResourceReference(FrameworkElement.StyleProperty, "AccentButtonStyle");
        return button;
    }

    /// `.buttonStyle(.link)`: accent text that acts on a click.
    public static FrameworkElement Link(string title, Action action, string? symbol = null, double size = caption)
    {
        var text = new TextBlock { Text = title, FontSize = size, Foreground = accentBrush, VerticalAlignment = VerticalAlignment.Center };
        FrameworkElement content = symbol is null ? text : HStack(4, Icon(symbol, size, accentBrush), text);
        var link = new Border { Child = content, Background = Brushes.Transparent, Cursor = Cursors.Hand, Focusable = true };
        link.MouseEnter += (_, _) => text.TextDecorations = TextDecorations.Underline;
        link.MouseLeave += (_, _) => text.TextDecorations = null;
        link.MouseLeftButtonUp += (_, e) =>
        {
            if (!link.IsEnabled) return;
            e.Handled = true;
            action();
        };
        link.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Enter or Key.Space) { e.Handled = true; action(); }
        };
        AutomationName(link, title);
        return link;
    }

    public static void AutomationName(DependencyObject element, string name) =>
        System.Windows.Automation.AutomationProperties.SetName(element, name);

    /// A switch with its title (and an optional caption under it), the switch at the trailing edge as
    /// Windows Settings has it: SwiftUI's `Toggle` in a grouped form.
    public static FrameworkElement ToggleRow(Live live, string title, string? caption, Func<bool> get, Action<bool> set,
                                             bool small = false, string? help = null)
    {
        var toggle = new Switch(small);
        AutomationName(toggle, title);
        toggle.changed = set;
        live.bind(() => toggle.isOn = get());
        var label = caption is null
            ? (UIElement)Text(title, small ? callout : body)
            : VStack(2, Text(title, small ? callout : body), Caption(caption));
        var row = HStack(12, Flex(label), toggle);
        // A click on the words flips it too, as on the Mac.
        row.Background = Brushes.Transparent;
        row.MouseLeftButtonUp += (_, e) =>
        {
            if (e.Handled || !row.IsEnabled || e.OriginalSource is DependencyObject source && IsInside(source, toggle)) return;
            toggle.Flip();
        };
        return Help(row, help);
    }

    static bool IsInside(DependencyObject element, DependencyObject container)
    {
        for (var e = element; e is not null; e = VisualTreeHelper.GetParent(e) ?? LogicalTreeHelper.GetParent(e))
            if (e == container) return true;
        return false;
    }

    /// `.toggleStyle(.checkbox)`.
    public static CheckBox Check(Live live, string title, Func<bool> get, Action<bool> set, string? help = null)
    {
        var box = new CheckBox { Content = title, VerticalAlignment = VerticalAlignment.Center, FontSize = callout };
        live.bind(() => box.IsChecked = get());
        box.Click += (_, _) => set(box.IsChecked == true);
        return Help(box, help);
    }

    /// SwiftUI's menu-style `Picker`: a combo box of titled values.
    public static ComboBox Picker<T>(Live live, IReadOnlyList<(string title, T value)> options, Func<T> get, Action<T> set,
                                     double minWidth = 150)
    {
        var box = new ComboBox { MinWidth = minWidth, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        foreach (var option in options) box.Items.Add(new ComboBoxItem { Content = option.title });
        live.bind(() =>
        {
            var value = get();
            var index = -1;
            for (int i = 0; i < options.Count; i++)
                if (EqualityComparer<T>.Default.Equals(options[i].value, value)) { index = i; break; }
            if (box.SelectedIndex != index) box.SelectedIndex = index;
        });
        box.SelectionChanged += (_, _) =>
        {
            if (Live.updating > 0 || box.SelectedIndex < 0) return;
            set(options[box.SelectedIndex].value);
        };
        return box;
    }

    /// A title on the left and a control on the right: `LabeledContent`, or a `Picker` in a form.
    public static FrameworkElement Row(string title, UIElement control, string? caption = null)
    {
        var label = caption is null ? (UIElement)Text(title) : VStack(2, Text(title), Caption(caption));
        return HStack(12, Flex(label), control);
    }

    public static Slider Slider(Live live, double min, double max, Func<double> get, Action<double> set, string? help = null)
    {
        var slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            VerticalAlignment = VerticalAlignment.Center,
            IsMoveToPointEnabled = true,
            SmallChange = (max - min) / 50,
            LargeChange = (max - min) / 10,
        };
        live.bind(() => slider.Value = get());
        slider.ValueChanged += (_, _) =>
        {
            if (Live.updating > 0) return;
            set(slider.Value);
        };
        return Help(slider, help);
    }

    /// A slider between two symbols (`minimumValueLabel`, `maximumValueLabel`).
    public static FrameworkElement SliderWithIcons(Slider slider, string few, string many, double fewSize = 13, double manySize = 15) =>
        HStack(8, Icon(few, fewSize, textSecondary), Flex(slider), Icon(many, manySize, textSecondary));

    /// A text field with a placeholder (`prompt:`). Returns the frame; the box is `field`.
    public static Grid TextField(string placeholder, out TextBox field, bool mono = false)
    {
        var box = new TextBox { VerticalContentAlignment = VerticalAlignment.Center, MinWidth = 60 };
        if (mono) box.FontFamily = monoFont;
        var hint = new TextBlock
        {
            Text = placeholder,
            Foreground = textTertiary,
            IsHitTestVisible = false,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 8, 1),
            TextTrimming = TextTrimming.CharacterEllipsis,
            FontSize = box.FontSize,
        };
        if (mono) hint.FontFamily = monoFont;
        box.TextChanged += (_, _) => Show(hint, box.Text.Length == 0);
        var grid = new Grid();
        grid.Children.Add(box);
        grid.Children.Add(hint);
        field = box;
        AutomationName(box, placeholder);
        return grid;
    }

    /// A small spinning wheel (`ProgressView().controlSize(.small)`).
    public static FrameworkElement Spinner() => new ProgressBar
    {
        IsIndeterminate = true,
        Width = 60,
        Height = 4,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// A button that opens a menu under itself (SwiftUI's `Menu`).
    public static Button MenuButton(string title, Func<ContextMenu> menu, string? help = null, bool chevron = true)
    {
        var button = Button(chevron ? title + "  \u02C5" : title, () => { }, small: true, help: help);
        button.Click += (_, _) =>
        {
            var m = menu();
            Apply(m);
            m.PlacementTarget = button;
            m.Placement = PlacementMode.Bottom;
            m.IsOpen = true;
        };
        return button;
    }

    public static MenuItem MenuItem(string title, Action action, bool isChecked = false, bool enabled = true, ImageSource? icon = null)
    {
        var item = new MenuItem { Header = title, IsChecked = isChecked, IsEnabled = enabled };
        if (icon is not null) item.Icon = new Image { Source = icon, Width = 28, Height = 16, Stretch = Stretch.UniformToFill };
        item.Click += (_, _) => action();
        return item;
    }

    /// A section title inside a menu (SwiftUI's `Section` in a `Menu`).
    public static MenuItem MenuHeader(string title) => new()
    {
        Header = title,
        IsEnabled = false,
        FontWeight = FontWeights.SemiBold,
        FontSize = caption,
    };

    /// A toy picture as an image (`Image(nsImage:).resizable().scaledToFit()`), or null.
    public static Image? Picture(string? name, double? height = null, double? width = null)
    {
        if (name is null || ToyPicture.image(name) is not { } source) return null;
        var image = new Image { Source = source, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        if (height is { } h) image.Height = h;
        if (width is { } w) image.Width = w;
        return image;
    }

    // MARK: Forms (SwiftUI's `Form` with `.formStyle(.grouped)`)

    /// A form: sections one under another in a scroll view.
    public static ScrollViewer Form(params UIElement?[] sections)
    {
        var stack = VStack(20, sections);
        stack.Margin = new Thickness(20, 16, 20, 20);
        return Scroll(stack);
    }

    /// One grouped section: an optional header over a card of rows with hairlines between them, and an
    /// optional footer under it.
    public static Stack Section(string? header, IEnumerable<UIElement?> rows, UIElement? footer = null) =>
        Section(header is null ? null : Text(header, callout, FontWeights.SemiBold), rows, footer);

    public static Stack Section(UIElement? header, IEnumerable<UIElement?> rows, UIElement? footer = null)
    {
        var list = new RowList();
        foreach (var row in rows) if (row is not null) list.Children.Add(row);
        var card = new Border
        {
            Child = list,
            CornerRadius = new CornerRadius(8),
            Background = cardBackground,
            BorderBrush = cardStroke,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16, 4, 16, 4),
        };
        if (header is FrameworkElement h) h.Margin = new Thickness(4, 0, 0, 0);
        if (footer is FrameworkElement f) f.Margin = new Thickness(4, 0, 4, 0);
        return VStack(8, header, card, footer);
    }

    public static TextBlock Footer(string text) => Caption(text);
}

/// A form section's rows: each visible row padded, with a hairline above all but the first. The lines
/// are kept in a drawing that arranging updates, so they follow rows that appear or change height.
internal sealed class RowList : Panel
{
    const double pad = 10;
    readonly DrawingGroup lines = new();

    protected override Size MeasureOverride(Size available)
    {
        double height = 0, width = 0;
        var first = true;
        foreach (UIElement child in InternalChildren)
        {
            if (child.Visibility == Visibility.Collapsed) continue;
            child.Measure(new Size(available.Width, double.PositiveInfinity));
            height += child.DesiredSize.Height + 2 * pad + (first ? 0 : 1);
            width = Math.Max(width, child.DesiredSize.Width);
            first = false;
        }
        return new Size(double.IsInfinity(available.Width) ? width : available.Width, height);
    }

    protected override Size ArrangeOverride(Size final)
    {
        double y = 0;
        var first = true;
        using var dc = lines.Open();
        foreach (UIElement child in InternalChildren)
        {
            if (child.Visibility == Visibility.Collapsed) continue;
            if (!first)
            {
                dc.DrawRectangle(UI.stroke, null, new System.Windows.Rect(0, y, final.Width, 1));
                y += 1;
            }
            y += pad;
            child.Arrange(new System.Windows.Rect(0, y, final.Width, child.DesiredSize.Height));
            y += child.DesiredSize.Height + pad;
            first = false;
        }
        return final;
    }

    protected override void OnRender(DrawingContext dc) => dc.DrawDrawing(lines);
}

/// SwiftUI's `VStack` and `HStack`: children one after another with a fixed gap, collapsed children
/// skipped. In a horizontal stack, children marked `Flex` (spacers, `maxWidth: .infinity`) share the
/// room left over; the others are centred vertically.
internal sealed class Stack : Panel
{
    public static readonly DependencyProperty FlexProperty = DependencyProperty.RegisterAttached(
        "Flex", typeof(bool), typeof(Stack), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsParentMeasure));

    public static void SetFlex(UIElement element, bool value) => element.SetValue(FlexProperty, value);
    public static bool GetFlex(UIElement element) => (bool)element.GetValue(FlexProperty);

    public readonly bool horizontal;
    public double spacing;

    public Stack(bool horizontal, double spacing, IEnumerable<UIElement?>? children = null)
    {
        this.horizontal = horizontal;
        this.spacing = spacing;
        if (children is null) return;
        foreach (var child in children)
        {
            if (child is null) continue;
            Add(child);
        }
    }

    public void Add(UIElement child)
    {
        if (horizontal && child is FrameworkElement fe && fe.ReadLocalValue(VerticalAlignmentProperty) == DependencyProperty.UnsetValue)
            fe.VerticalAlignment = VerticalAlignment.Center;
        Children.Add(child);
    }

    IEnumerable<UIElement> Visible => InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed);

    protected override Size MeasureOverride(Size available)
    {
        var visible = Visible.ToList();
        var gaps = spacing * Math.Max(0, visible.Count - 1);
        if (!horizontal)
        {
            double height = gaps, width = 0;
            foreach (var child in visible)
            {
                child.Measure(new Size(available.Width, double.PositiveInfinity));
                height += child.DesiredSize.Height;
                width = Math.Max(width, child.DesiredSize.Width);
            }
            return new Size(width, height);
        }
        double fixedWidth = 0, tallest = 0;
        var flex = new List<UIElement>();
        foreach (var child in visible)
        {
            if (GetFlex(child)) { flex.Add(child); continue; }
            child.Measure(new Size(double.PositiveInfinity, available.Height));
            fixedWidth += child.DesiredSize.Width;
            tallest = Math.Max(tallest, child.DesiredSize.Height);
        }
        var left = double.IsInfinity(available.Width) ? double.PositiveInfinity : Math.Max(0, available.Width - fixedWidth - gaps);
        double flexWidth = 0;
        foreach (var child in flex)
        {
            child.Measure(new Size(double.IsInfinity(left) ? left : left / flex.Count, available.Height));
            flexWidth += child.DesiredSize.Width;
            tallest = Math.Max(tallest, child.DesiredSize.Height);
        }
        return new Size(fixedWidth + gaps + flexWidth, tallest);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var visible = Visible.ToList();
        if (!horizontal)
        {
            double y = 0;
            foreach (var child in visible)
            {
                child.Arrange(new System.Windows.Rect(0, y, final.Width, child.DesiredSize.Height));
                y += child.DesiredSize.Height + spacing;
            }
            return final;
        }
        var gaps = spacing * Math.Max(0, visible.Count - 1);
        var flexCount = visible.Count(GetFlex);
        var fixedWidth = visible.Where(c => !GetFlex(c)).Sum(c => c.DesiredSize.Width);
        var share = flexCount == 0 ? 0 : Math.Max(0, final.Width - fixedWidth - gaps) / flexCount;
        double x = 0;
        foreach (var child in visible)
        {
            var w = GetFlex(child) ? share : child.DesiredSize.Width;
            child.Arrange(new System.Windows.Rect(x, 0, w, final.Height));
            x += w + spacing;
        }
        return final;
    }
}

/// SwiftUI's `LazyVGrid`: a fixed number of equal columns, or as many as fit at a minimum width
/// (`GridItem(.adaptive(minimum:))`). Each row is as tall as its tallest cell.
internal sealed class Tiles : Panel
{
    readonly int columns;
    readonly double minimum;
    readonly double spacing;
    readonly double? fixedWidth;

    /// `columns` equal flexible columns, or (columns 0) as many of at least `minimum` as fit. With
    /// `fixedWidth`, cells are that wide (`GridItem(.fixed)`).
    public Tiles(int columns, double spacing, double minimum = 100, double? fixedWidth = null)
    {
        this.columns = columns;
        this.spacing = spacing;
        this.minimum = minimum;
        this.fixedWidth = fixedWidth;
    }

    (int count, double width) Layout(double available)
    {
        if (fixedWidth is { } fw)
        {
            var c = columns > 0 ? columns : Math.Max(1, (int)((available + spacing) / (fw + spacing)));
            return (c, fw);
        }
        if (double.IsInfinity(available)) return (columns > 0 ? columns : 1, minimum);
        var count = columns > 0 ? columns : Math.Max(1, (int)Math.Floor((available + spacing) / (minimum + spacing)));
        return (count, Math.Max(0, (available - spacing * (count - 1)) / count));
    }

    List<UIElement> Visible => InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed).ToList();

    protected override Size MeasureOverride(Size available)
    {
        var (count, width) = Layout(available.Width);
        var visible = Visible;
        double height = 0;
        for (int row = 0; row * count < visible.Count; row++)
        {
            double tallest = 0;
            for (int i = row * count; i < Math.Min(visible.Count, (row + 1) * count); i++)
            {
                visible[i].Measure(new Size(width, double.PositiveInfinity));
                tallest = Math.Max(tallest, visible[i].DesiredSize.Height);
            }
            height += tallest + (row > 0 ? spacing : 0);
        }
        var used = Math.Min(count, visible.Count);
        var total = used * width + Math.Max(0, used - 1) * spacing;
        return new Size(double.IsInfinity(available.Width) || fixedWidth is not null ? total : available.Width, height);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var (count, width) = Layout(final.Width);
        var visible = Visible;
        double y = 0;
        for (int row = 0; row * count < visible.Count; row++)
        {
            var end = Math.Min(visible.Count, (row + 1) * count);
            double tallest = 0;
            for (int i = row * count; i < end; i++) tallest = Math.Max(tallest, visible[i].DesiredSize.Height);
            for (int i = row * count; i < end; i++)
                visible[i].Arrange(new System.Windows.Rect((i - row * count) * (width + spacing), y, width, tallest));
            y += tallest + spacing;
        }
        return final;
    }
}

/// SwiftUI's switch-style `Toggle`, which WPF lacks: a pill with a knob, drawn like Windows 11's.
/// `changed` fires only when the user flips it, never when `isOn` is set in code.
internal sealed class Switch : Border
{
    readonly Border knob;
    readonly bool small;
    bool on;
    bool hovered;
    public Action<bool>? changed;

    public Switch(bool small = false)
    {
        this.small = small;
        Width = small ? 34 : 40;
        Height = small ? 18 : 20;
        CornerRadius = new CornerRadius(Height / 2);
        BorderThickness = new Thickness(1);
        VerticalAlignment = VerticalAlignment.Center;
        HorizontalAlignment = HorizontalAlignment.Right;
        Focusable = true;
        Cursor = Cursors.Hand;
        knob = new Border { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        Child = knob;
        MouseEnter += (_, _) => { hovered = true; Update(); };
        MouseLeave += (_, _) => { hovered = false; Update(); };
        MouseLeftButtonUp += (_, e) =>
        {
            if (!IsEnabled) return;
            e.Handled = true;
            Focus();
            Flip();
        };
        KeyDown += (_, e) =>
        {
            if (e.Key is Key.Space or Key.Enter && IsEnabled) { e.Handled = true; Flip(); }
        };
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

    public void Flip()
    {
        if (!IsEnabled) return;
        isOn = !on;
        changed?.Invoke(on);
    }

    void Update()
    {
        var size = (small ? 10.0 : 12.0) + (hovered ? 2 : 0);
        knob.Width = knob.Height = size;
        knob.CornerRadius = new CornerRadius(size / 2);
        Background = on ? UI.accentBrush : (hovered ? UI.subtleFillHover : UI.subtleFill);
        BorderBrush = on ? UI.accentBrush : UI.textSecondary;
        knob.Background = on ? UI.onAccent : UI.textSecondary;
        var inset = (Height - 2 - size) / 2;
        knob.Margin = new Thickness(on ? Width - 2 - size - inset : inset, 0, 0, 0);
        System.Windows.Automation.AutomationProperties.SetItemStatus(this, on ? "On" : "Off");
    }
}

/// SwiftUI's segmented `Picker` (and the panel's tab bar): equal segments in a tinted track, the
/// chosen one raised. `changed` fires only on a click.
internal sealed class Segmented : Border
{
    readonly List<Border> items = new();
    readonly List<TextBlock> labels = new();
    int selected = -1;
    public Action<int>? changed;
    readonly bool accentText;

    public Segmented(IEnumerable<(string title, string? symbol)> options, bool small = false, bool accentText = false,
                     double radius = 8)
    {
        this.accentText = accentText;
        Background = UI.subtleFill;
        CornerRadius = new CornerRadius(radius);
        Padding = new Thickness(3);
        var grid = new UniformGrid { Rows = 1 };
        var index = 0;
        foreach (var (title, symbol) in options)
        {
            var i = index++;
            var text = new TextBlock
            {
                Text = title,
                FontSize = small ? UI.caption : UI.callout,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            labels.Add(text);
            UIElement content = symbol is null ? text : UI.HStack(5, UI.Icon(symbol, small ? UI.caption + 1 : UI.callout + 1), text);
            if (content is FrameworkElement fe) fe.HorizontalAlignment = HorizontalAlignment.Center;
            var item = new Border
            {
                Child = content,
                CornerRadius = new CornerRadius(Math.Max(2, radius - 2)),
                MinHeight = small ? 22 : 26,
                Padding = new Thickness(6, 2, 6, 2),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Margin = new Thickness(i == 0 ? 0 : 2, 0, 0, 0),
            };
            UI.AutomationName(item, title);
            item.MouseLeftButtonUp += (_, e) =>
            {
                if (!IsEnabled) return;
                e.Handled = true;
                if (selected == i) return;
                selectedIndex = i;
                changed?.Invoke(i);
            };
            item.MouseEnter += (_, _) => { if (selected != i) item.Background = UI.subtleFill; };
            item.MouseLeave += (_, _) => { if (selected != i) item.Background = Brushes.Transparent; };
            items.Add(item);
            grid.Children.Add(item);
        }
        Child = grid;
        Focusable = true;
        KeyDown += (_, e) =>
        {
            var step = e.Key is Key.Right ? 1 : e.Key is Key.Left ? -1 : 0;
            if (step == 0 || !IsEnabled || items.Count == 0) return;
            e.Handled = true;
            var next = Math.Clamp((selected < 0 ? 0 : selected) + step, 0, items.Count - 1);
            if (next == selected) return;
            selectedIndex = next;
            changed?.Invoke(next);
        };
    }

    public int selectedIndex
    {
        get => selected;
        set
        {
            selected = value;
            for (int i = 0; i < items.Count; i++)
            {
                var chosen = i == selected;
                items[i].Background = chosen ? UI.selectedFill : Brushes.Transparent;
                items[i].Effect = chosen ? new DropShadowEffect { BlurRadius = 3, ShadowDepth = 0.5, Direction = 270, Opacity = 0.18 } : null;
                var brush = chosen && accentText ? UI.accentBrush : UI.textPrimary;
                if (items[i].Child is Panel p)
                    foreach (var t in p.Children.OfType<TextBlock>()) t.Foreground = brush;
                labels[i].Foreground = brush;
                System.Windows.Automation.AutomationProperties.SetItemStatus(items[i], chosen ? "Selected" : "");
            }
        }
    }

    /// Binds to a list of values: the segment showing `get()`, `set` on a click.
    public static Segmented Bound<T>(Live live, IReadOnlyList<(string title, T value)> options, Func<T> get, Action<T> set,
                                     bool small = false)
    {
        var control = new Segmented(options.Select(o => (o.title, (string?)null)), small);
        live.bind(() =>
        {
            var value = get();
            var index = -1;
            for (int i = 0; i < options.Count; i++)
                if (EqualityComparer<T>.Default.Equals(options[i].value, value)) { index = i; break; }
            if (control.selectedIndex != index) control.selectedIndex = index;
        });
        control.changed = i => set(options[i].value);
        return control;
    }
}

/// What SwiftUI's `@ObservedObject` does for the views: keeps controls showing the current state. Each
/// control registers an update; `refresh` runs them all. A view refreshes while it is on screen, on any
/// settings change, when actions start or stop, and once a second (for the services, the trial clock
/// and the focus timer). `updating` is set while updates run, so controls can tell a change made in
/// code from one made by the user.
internal sealed class Live
{
    public static int updating;
    readonly List<Action> updates = new();

    public void bind(Action update)
    {
        updates.Add(update);
        Run(update);
    }

    public void refresh()
    {
        foreach (var update in updates.ToArray()) Run(update);
    }

    static void Run(Action update)
    {
        updating++;
        try { update(); }
        catch (Exception e) { Log.Write($"UI update failed: {e.Message}"); }
        finally { updating--; }
    }

    /// Keeps `root` up to date while it is visible.
    public void attach(FrameworkElement root, double seconds = 1)
    {
        DispatcherTimer? timer = null;
        Action handler = refresh;
        var attached = false;
        void Start()
        {
            if (attached) return;
            attached = true;
            AppSettings.shared.Changed += handler;
            AppActions.shared.RunningChanged += handler;
            timer ??= new DispatcherTimer(TimeSpan.FromSeconds(seconds), DispatcherPriority.Background, (_, _) => refresh(), root.Dispatcher);
            timer.Start();
            refresh();
        }
        void Stop()
        {
            if (!attached) return;
            attached = false;
            AppSettings.shared.Changed -= handler;
            AppActions.shared.RunningChanged -= handler;
            timer?.Stop();
        }
        root.IsVisibleChanged += (_, _) => { if (root.IsVisible) Start(); else Stop(); };
        if (root.IsVisible) Start();
    }
}

/// The SF Symbols the Mac UI names, as Unicode pictographs.
internal static class Symbols
{
    public static string glyph(string symbol) => symbol switch
    {
        "snowflake" or "snowflake.circle" => "\u2744",
        "cloud.snow" or "cloud.snow.fill" => "\U0001F328",
        "cloud.drizzle" or "cloud.heavyrain.fill" => "\U0001F327",
        "tree" => "\U0001F332",
        "circle.circle" => "\u25CE",
        "circle" => "\u25CB",
        "circle.fill" => "\u25CF",
        "gift" => "\U0001F381",
        "lightbulb" => "\U0001F4A1",
        "music.note" => "\u266A",
        "music.quarternote.3" => "\u266B",
        "flame" => "\U0001F525",
        "sparkles" or "sparkle" => "\u2728",
        "calendar" => "\U0001F4C5",
        "figure.skating" => "\u26F8",
        "moon.stars" => "\U0001F319",
        "moon.zzz" => "\U0001F4A4",
        "star" => "\u2606",
        "speaker" => "\U0001F508",
        "speaker.wave.2" => "\U0001F509",
        "speaker.wave.3" => "\U0001F50A",
        "figure.stand" => "\u26C4",
        "hare" => "\U0001F407",
        "tortoise" => "\U0001F422",
        "bell" => "\U0001F514",
        "figure.walk" => "\U0001F6B6",
        "hand.raised" => "\u270B",
        "hand.tap" => "\U0001F446",
        "hand.draw" => "\u270D",
        "hand.point.up.left" => "\u261D",
        "figure.run" => "\U0001F3C3",
        "wind" => "\U0001F343",
        "truck.box" => "\U0001F69C",
        "steeringwheel" => "\U0001F697",
        "square.stack.3d.down.forward" => "\u25A4",
        "xmark.circle" => "\u2715",
        "timer" => "\u23F1",
        "leaf" => "\U0001F342",
        "leaf.fill" => "\U0001F341",
        "camera.macro" => "\U0001F338",
        "ellipsis.circle" => "\u22EF",
        "gearshape" => "\u2699",
        "display.2" => "\U0001F5B5",
        "app.badge.checkmark" => "\u25A3",
        "folder" => "\U0001F4C1",
        "photo.on.rectangle" => "\U0001F5BC",
        "key" => "\U0001F511",
        "house" => "\U0001F3E0",
        "pawprint" => "\U0001F43E",
        "sun.max" => "\u2600",
        "scope" => "\u2316",
        "arrow.triangle.2.circlepath" => "\u21BB",
        "ladybug" => "\U0001F41E",
        "drop" => "\U0001F4A7",
        "shippingbox" => "\U0001F4E6",
        "archivebox" => "\U0001F5C3",
        "minus.circle" => "\u2296",
        "app" => "\u25A2",
        _ => "\u2022",
    };
}

/// Small things the UI remembers between launches, which the Mac keeps in UserDefaults: the panel's
/// tab, the toolbar's page, where windows were, and whether the main window has been shown.
/// %APPDATA%\SkyDrift\ui.json.
internal static class UIState
{
    static readonly string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SkyDrift", "ui.json");
    static JsonObject? values;

    static JsonObject Values
    {
        get
        {
            if (values is not null) return values;
            try
            {
                if (File.Exists(path) && JsonNode.Parse(File.ReadAllText(path)) is JsonObject o) return values = o;
            }
            catch (Exception) { }
            return values = new JsonObject();
        }
    }

    public static string? GetString(string key)
    {
        try { return Values[key]?.GetValue<string>(); }
        catch (Exception) { return null; }
    }

    public static bool GetBool(string key)
    {
        try { return Values[key]?.GetValue<bool>() ?? false; }
        catch (Exception) { return false; }
    }

    public static void Set(string key, JsonNode? value)
    {
        Values[key] = value;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, Values.ToJsonString());
        }
        catch (Exception e) { Log.Write($"UI state not saved: {e.Message}"); }
    }

    /// `setFrameAutosaveName`: remembers a window's place in physical pixels.
    public static void SaveFrame(string name, Window window)
    {
        var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        if (hwnd == 0 || window.WindowState != WindowState.Normal || !Native.GetWindowRect(hwnd, out var r)) return;
        Set(name, new JsonArray(r.left, r.top, r.width, r.height));
    }

    /// `setFrameUsingName`: puts a window back where it was, if that is still on a screen. False if
    /// there was no saved place.
    public static bool RestoreFrame(string name, Window window, bool size)
    {
        try
        {
            if (Values[name] is not JsonArray a || a.Count != 4) return false;
            var r = new Native.RECT
            {
                left = a[0]!.GetValue<int>(),
                top = a[1]!.GetValue<int>(),
            };
            r.right = r.left + a[2]!.GetValue<int>();
            r.bottom = r.top + a[3]!.GetValue<int>();
            var onScreen = Screens.all.Any(s => r.left < s.workPixels.right - 40 && r.right > s.workPixels.left + 40 &&
                                                 r.top >= s.workPixels.top - 8 && r.top < s.workPixels.bottom - 40);
            if (!onScreen) return false;
            var hwnd = new System.Windows.Interop.WindowInteropHelper(window).EnsureHandle();
            var flags = Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | (size ? 0 : Native.SWP_NOSIZE);
            Native.SetWindowPos(hwnd, 0, r.left, r.top, r.width, r.height, flags);
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            return true;
        }
        catch (Exception) { return false; }
    }
}

/// A small confirmation dialog (SwiftUI's `confirmationDialog`), with a destructive button.
internal static class Confirm
{
    public static bool Ask(Window? owner, string title, string message, string action)
    {
        var dialog = UI.MakeWindow("SkyDrift", 400, 200, resizable: false);
        dialog.SizeToContent = SizeToContent.Height;
        dialog.ShowInTaskbar = false;
        dialog.WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        if (owner is not null && owner.IsVisible) dialog.Owner = owner;
        var result = false;
        var cancel = UI.Button("Cancel", () => dialog.Close());
        cancel.IsCancel = true;
        var confirm = UI.AccentButton(action, () => { result = true; dialog.Close(); });
        confirm.IsDefault = true;
        var content = UI.VStack(12,
            UI.Text(title, UI.headline + 2, FontWeights.SemiBold),
            UI.Secondary(message),
            UI.HStack(8, UI.Spacer(), cancel, confirm));
        content.Margin = new Thickness(24, 20, 24, 20);
        UI.Apply(content);
        dialog.Content = content;
        dialog.ShowDialog();
        return result;
    }
}
