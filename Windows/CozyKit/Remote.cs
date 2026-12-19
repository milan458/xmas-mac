// Twin of Sources/CozyKit/Remote.swift
using System.Globalization;

namespace CozyKit;

/// Something another app asks SkyDrift to do: a skydrift:// link (Shortcuts' Open URL, Raycast,
/// Alfred, a script) or a Shortcuts action. The app turns each into a setting or a toy.
public abstract record RemoteCommand
{
    private RemoteCommand() { }

    /// Snow on, off, or toggled (nil).
    public sealed record Snow(bool? value) : RemoteCommand;
    /// "snow", "rain", "live" or "seasons".
    public sealed record Weather(string name) : RemoteCommand;
    /// The snowfall slider, 0...1.
    public sealed record Intensity(double value) : RemoteCommand;
    public sealed record ToyCommand(Toy value) : RemoteCommand;
    /// The focus timer on, off, or toggled (nil).
    public sealed record Focus(bool? value) : RemoteCommand;
    /// Open SkyDrift's window, at a page if one is named ("home", "toys", "scenes"...).
    public sealed record Open(string? page) : RemoteCommand;
    /// A weather preset by id (WeatherPreset.all).
    public sealed record Preset(string id) : RemoteCommand;

    // Swift's case constructors.
    public static RemoteCommand snow(bool? value) => new Snow(value);
    public static RemoteCommand weather(string name) => new Weather(name);
    public static RemoteCommand intensity(double value) => new Intensity(value);
    public static RemoteCommand toy(Toy toy) => new ToyCommand(toy);
    public static RemoteCommand focus(bool? value) => new Focus(value);
    public static RemoteCommand open(string? page) => new Open(page);
    public static RemoteCommand preset(string id) => new Preset(id);

    public enum Toy { santa, plough, bury, digout, fox, snowman, gingerbread, fight, frost, clear }

    /// Swift's `Toy(rawValue:)`; nil for unknown text.
    public static Toy? toyFrom(string rawValue)
    {
        foreach (var t in allToys) if (t.rawValue == rawValue) return t;
        return null;
    }

    /// `Toy.allCases`.
    public static readonly IReadOnlyList<Toy> allToys = Enum.GetValues<Toy>();

    public const string scheme = "skydrift";
    public static readonly IReadOnlyList<string> weathers = ["snow", "rain", "live", "seasons"];

    /// The slider's named steps, as the panel names them.
    public static readonly IReadOnlyList<(string name, double value)> intensities =
    [
        ("light", 0.15), ("steady", 0.4), ("heavy", 0.7), ("blizzard", 1.0), ("whiteout", 1.5),
    ];

    /// skydrift://snow/on, skydrift://weather/rain, skydrift://intensity/heavy or /0.5,
    /// skydrift://toy/santa (or just skydrift://santa), skydrift://focus/start, skydrift://open/toys.
    public static RemoteCommand? parse(Uri url)
    {
        if (url.Scheme.ToLowerInvariant() != scheme) return null;
        var host = url.IsAbsoluteUri ? url.Host : "";
        var parts = new List<string> { host };
        parts.AddRange(Uri.UnescapeDataString(url.AbsolutePath).Split('/', StringSplitOptions.RemoveEmptyEntries));
        parts = parts.Select(p => p.ToLowerInvariant()).Where(p => p.Length > 0).ToList();
        if (parts.Count == 0) return open(null);
        var head = parts[0];
        var arg = parts.Count > 1 ? parts[1] : null;
        switch (head)
        {
            case "snow":
            {
                if (!onOff(arg, out var state)) return null;
                return snow(state);
            }
            case "weather":
                if (arg is null || !weathers.Contains(arg)) return null;
                return weather(arg);
            case "intensity":
            {
                if (arg is null) return null;
                foreach (var named in intensities) if (named.name == arg) return intensity(named.value);
                if (!double.TryParse(arg, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent,
                                     CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value)) return null;
                // 0...1.5, or a percentage (100 is Blizzard).
                var max = SnowPreset.maxIntensity;
                return intensity(Math.Min(max, Math.Max(0, value > max ? value / 100 : value)));
            }
            case "focus":
            {
                if (!onOff(arg, out var state)) return null;
                return focus(state);
            }
            case "open":
                return open(arg);
            case "preset":
                if (arg is null || WeatherPreset.named(arg) is null) return null;
                return preset(arg);
            case "toy":
            {
                if (arg is null || toyFrom(arg) is not { } t) return null;
                return toy(t);
            }
            default:
                if (toyFrom(head) is { } h) return toy(h);
                return null;
        }
    }

    /// Parses a link given as text, as `URL(string:)` does; nil when it is not a URL.
    public static RemoteCommand? parse(string url)
        => Uri.TryCreate(url, UriKind.Absolute, out var u) ? parse(u) : null;

    /// nil (no word, or "toggle") means toggle. Swift returns `.some(nil)` for that; here the result is
    /// true with `state` null. Unknown words return false.
    private static bool onOff(string? word, out bool? state)
    {
        switch (word)
        {
            case null: case "toggle": state = null; return true;
            case "on": case "start": case "true": case "1": state = true; return true;
            case "off": case "stop": case "false": case "0": state = false; return true;
            default: state = null; return false;
        }
    }

    /// The link that does this, for the help text and Copy Link buttons.
    public Uri url
    {
        get
        {
            static string state(bool? value) => value is { } v ? (v ? "on" : "off") : "toggle";
            string path = this switch
            {
                Snow s => "snow/" + state(s.value),
                Weather w => "weather/" + w.name,
                Intensity i => "intensity/" + (intensities.Where(n => n.value == i.value).Select(n => n.name).FirstOrDefault()
                                                ?? ((int)(i.value * 100).rounded()).ToString(CultureInfo.InvariantCulture)),
                ToyCommand t => "toy/" + t.value.rawValue,
                Focus f => "focus/" + (f.value is { } v ? (v ? "start" : "stop") : "toggle"),
                Open o => "open" + (o.page is { } p ? "/" + p : ""),
                Preset p => "preset/" + p.id,
                _ => throw new InvalidOperationException(),
            };
            return new Uri($"{scheme}://{path}");
        }
    }
}

public static class RemoteCommandToyExtensions
{
    extension(RemoteCommand.Toy toy)
    {
        public string rawValue => toy == RemoteCommand.Toy.digout ? "dig-out" : toy.ToString();
    }
}

/// The letters and digits a Control-Option-Command shortcut can use, with their ANSI key codes
/// (the kVK_ANSI_ constants, which are the same on every Mac keyboard layout's physical keys).
public static class HotKeyLetters
{
    public static readonly IReadOnlyDictionary<string, int> keyCodes = new Dictionary<string, int>
    {
        ["A"] = 0, ["S"] = 1, ["D"] = 2, ["F"] = 3, ["H"] = 4, ["G"] = 5, ["Z"] = 6, ["X"] = 7, ["C"] = 8, ["V"] = 9,
        ["B"] = 11, ["Q"] = 12, ["W"] = 13, ["E"] = 14, ["R"] = 15, ["Y"] = 16, ["T"] = 17,
        ["1"] = 18, ["2"] = 19, ["3"] = 20, ["4"] = 21, ["6"] = 22, ["5"] = 23, ["9"] = 25, ["7"] = 26, ["8"] = 28, ["0"] = 29,
        ["O"] = 31, ["U"] = 32, ["I"] = 34, ["P"] = 35, ["L"] = 37, ["J"] = 38, ["K"] = 40, ["N"] = 45, ["M"] = 46,
    };

    /// A to Z, then 0 to 9.
    public static readonly IReadOnlyList<string> all = keyCodes.Keys.OrderBy(k => char.IsDigit(k[0]))
        .ThenBy(k => k, StringComparer.Ordinal).ToList();

    /// The keys after the user's changes: a chosen letter wins; a default letter someone else
    /// chose is dropped (that shortcut is off until given another). An empty string turns one off.
    public static Dictionary<string, string> resolve(IReadOnlyDictionary<string, string> defaults,
                                                     IReadOnlyDictionary<string, string> chosen)
    {
        var result = new Dictionary<string, string>();
        var taken = chosen.Values.Where(v => v.Length > 0).ToHashSet();
        foreach (var (name, letter) in defaults)
        {
            if (chosen.TryGetValue(name, out var mine))
            {
                if (mine.Length > 0 && keyCodes.ContainsKey(mine)) result[name] = mine;
            }
            else if (!taken.Contains(letter))
            {
                result[name] = letter;
            }
        }
        return result;
    }
}
