using System.Runtime.InteropServices;
using CozyKit;

namespace SkyDrift;

/// Keyboard shortcuts that work from any program: Ctrl + Alt + Windows key plus a letter, the Windows
/// form of the Mac's Control-Option-Command. All three are needed: Ctrl + Alt alone is AltGr on many
/// European keyboards (it types @, € and {), and Windows itself owns most Win + letter combinations.
/// Registered with `RegisterHotKey`, which hears only these exact key combinations, so no hook sees
/// any other keystroke. Twin of the `Shortcut` enum in HotKeys.swift.
internal enum Shortcut : uint
{
    santa = 1, fox, drive, plough, lights, snowman, gingerbread, fight, music, snow, focus,
}

internal static class ShortcutExtensions
{
    extension(Shortcut)
    {
        /// Shown before every key.
        public static string modifiersSymbol => "Ctrl+Alt+Win+";

        public static IReadOnlyList<Shortcut> allCases => Enum.GetValues<Shortcut>();

        public static Dictionary<string, string> defaultKeys =>
            Shortcut.allCases.ToDictionary(s => s.name, s => s.defaultKey);

        /// Every shortcut's key after the user's changes; a missing one is off.
        public static Dictionary<string, string> keys(Dictionary<string, string>? chosen = null) =>
            HotKeyLetters.resolve(Shortcut.defaultKeys, chosen ?? AppSettings.shared.hotKeyLetters);
    }

    extension(Shortcut shortcut)
    {
        /// The key it starts with. The user can give it another in Settings > Toys (docs/CHANGE_PLAN.md, 2.8).
        public string defaultKey => shortcut switch
        {
            Shortcut.santa => "S",
            Shortcut.fox => "F",
            Shortcut.drive => "D",
            Shortcut.plough => "P",
            Shortcut.lights => "L",
            Shortcut.snowman => "B",
            Shortcut.gingerbread => "G",
            Shortcut.fight => "T",
            Shortcut.music => "M",
            Shortcut.snow => "X",
            _ => "O",
        };

        public string title => shortcut switch
        {
            Shortcut.santa => "Call Santa down his rope",
            Shortcut.fox => "Send the fox for a scarf",
            Shortcut.drive => "Drive the plough (again to park)",
            Shortcut.plough => "Plough the bottom of the screen",
            Shortcut.lights => "Lights on or off",
            Shortcut.snowman => "Build a snowman",
            Shortcut.gingerbread => "Send the gingerbread man",
            Shortcut.fight => "Snowball fight",
            Shortcut.music => "Christmas music on or off",
            Shortcut.snow => "Snow on or off",
            _ => "Focus timer on or off",
        };

        /// The name it is stored under.
        public string name => shortcut.ToString();

        /// The letter it uses now, or null when it is off.
        public string? key => Shortcut.keys().TryGetValue(shortcut.name, out var k) ? k : null;

        /// "Ctrl+Alt+Win+S", or "" when it is off.
        public string label => shortcut.key is { } k ? Shortcut.modifiersSymbol + k : "";
    }

    /// Swift's `Shortcut(rawValue:)`.
    public static Shortcut? from(uint rawValue) =>
        Enum.IsDefined(typeof(Shortcut), rawValue) ? (Shortcut)rawValue : null;
}

internal sealed class HotKeys
{
    public static readonly HotKeys shared = new();

    public Action<Shortcut>? onShortcut { get; set; }
    /// Shortcuts another program already holds; they are left to that program.
    public HashSet<Shortcut> unavailable { get; private set; } = new();

    /// The ids registered now on the control window.
    readonly List<int> refs = new();
    /// The keys registered now, to re-register when the user changes one.
    Dictionary<string, string> registered = new();
    bool handlerInstalled;

    const uint modifiers = Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_WIN | Native.MOD_NOREPEAT;

    public void setEnabled(bool enabled)
    {
        if (enabled && refs.Count > 0 && !sameKeys(registered, Shortcut.keys())) unregister();
        if (enabled && refs.Count == 0) register();
        else if (!enabled && refs.Count > 0) unregister();
    }

    static bool sameKeys(Dictionary<string, string> a, Dictionary<string, string> b) =>
        a.Count == b.Count && a.All(e => b.TryGetValue(e.Key, out var v) && v == e.Value);

    void register()
    {
        if (App.control == 0) return;
        installHandler();
        unavailable = new();
        registered = Shortcut.keys();
        foreach (var shortcut in Shortcut.allCases)
        {
            if (!registered.TryGetValue(shortcut.name, out var key) || !HotKeyLetters.keyCodes.ContainsKey(key)) continue;
            // Letters and digits are their own virtual-key codes ('A' is 0x41, '0' is 0x30) on every layout.
            var vk = (uint)char.ToUpperInvariant(key[0]);
            var id = (int)shortcut;
            if (Native.RegisterHotKey(App.control, id, modifiers, vk))
            {
                refs.Add(id);
            }
            else
            {
                unavailable.Add(shortcut);
                Log.Write($"{shortcut.label} is taken by another program ({Marshal.GetLastWin32Error()})");
            }
        }
    }

    void unregister()
    {
        foreach (var id in refs) Native.UnregisterHotKey(App.control, id);
        refs.Clear();
        registered = new();
    }

    void installHandler()
    {
        if (handlerInstalled) return;
        handlerInstalled = true;
        App.controlMessages[Native.WM_HOTKEY] = (wParam, _) =>
        {
            if (ShortcutExtensions.from((uint)wParam) is { } shortcut)
                App.wpf?.Dispatcher.BeginInvoke(() => shared.onShortcut?.Invoke(shortcut));
            return 0;
        };
    }
}
