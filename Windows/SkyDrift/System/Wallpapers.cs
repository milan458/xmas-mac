using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using CozyKit;
using Microsoft.Win32;

namespace SkyDrift;

/// The painted scenes (the same ones the screen saver shows) as desktop pictures. Twin of Wallpapers.swift.
///
/// The scenes are built into SkyDrift.exe (Assets/SaverScenes, embedded as "Scenes/<id>.jpg"), the way the
/// Mac ships them inside its screen saver. A chosen one is copied to %APPDATA%\SkyDrift\Wallpapers first,
/// so the desktop keeps it when the app is moved or updated. The user's own desktop picture on each
/// monitor is remembered the first time, and "Your own wallpaper" puts it back. Windows applies a
/// desktop picture per monitor through the shell's IDesktopWallpaper; a slideshow or Windows Spotlight
/// stops while a scene is up.
internal sealed class Wallpapers : ServiceObject
{
    public static readonly Wallpapers shared = new();

    internal readonly record struct Scene(string id, string title)
    {
        public Season season => SeasonExtensions.from(new string(id.TakeWhile(c => c != '_').ToArray())) ?? Season.winter;
    }

    public static readonly IReadOnlyList<Scene> scenes =
    [
        new("winter_village", "Snowy village"),
        new("winter_cabin", "Cabin under the northern lights"),
        new("winter_lake", "Frozen lake by moonlight"),
        new("winter_square", "Christmas tree in the square"),
        new("winter_valley", "Mountain valley at dusk"),
        new("winter_lanterns", "Lantern path in the forest"),
        new("spring_cottage", "Spring cottage and orchard"),
        new("spring_lake", "Blossom lake at dawn"),
        new("summer_meadow", "Summer meadow at dusk"),
        new("summer_beach", "Beach at sunset"),
        new("autumn_lane", "Autumn lane"),
        new("autumn_farm", "Farmhouse under a harvest moon"),
    ];

    /// The scene on the desktop, if this app put it there.
    string? _current;
    public string? current { get => _current; private set => Publish(ref _current, value); }
    string? _lastError;
    public string? lastError { get => _lastError; private set => Publish(ref _lastError, value); }

    sealed class Stored
    {
        public string? wallpaperScene { get; set; }
        /// Monitor device path to the path of that monitor's own desktop picture.
        public Dictionary<string, string> wallpaperOriginals { get; set; } = new();
        /// How the user's own pictures were fitted (IDesktopWallpaper's position), to put back with them.
        public int? wallpaperOriginalPosition { get; set; }
    }

    const string storeFile = "wallpapers.json";
    readonly Stored stored;
    readonly Dictionary<string, BitmapSource> thumbnails = new();

    Wallpapers()
    {
        stored = ServiceStore.Load<Stored>(storeFile) ?? new Stored();
        _current = stored.wallpaperScene;
        // Weather presets can put a scene up (AppSettings.apply).
        AppSettings.ApplyScene = id => apply(id);
    }

    /// Whether the scenes are in this build.
    public bool available => Assembly.GetExecutingAssembly().GetManifestResourceInfo(resourceName(scenes[0].id)) is not null;

    public bool hasOriginals => stored.wallpaperOriginals.Count > 0;

    public string title(string? id) =>
        id is not null && scenes.FirstOrDefault(s => s.id == id) is { id: not null } scene ? scene.title : "Your own";

    /// Puts `id` on the desktop of every monitor, remembering each monitor's own picture first.
    public void apply(string id)
    {
        lastError = null;
        string target;
        try
        {
            if (installedCopy(id) is not { } copy)
            {
                lastError = "That scene is missing from this build.";
                return;
            }
            target = copy;
        }
        catch (Exception e)
        {
            lastError = $"Could not copy the scene: {e.Message}";
            return;
        }
        var saved = new Dictionary<string, string>(stored.wallpaperOriginals);
        withDesktop(desktop =>
        {
            if (saved.Count == 0 && stored.wallpaperOriginalPosition is null)
                stored.wallpaperOriginalPosition = (int)desktop.GetPosition();
            foreach (var monitor in monitors(desktop))
            {
                try
                {
                    if (!saved.ContainsKey(monitor) && keepable(desktop.GetWallpaper(monitor), monitor) is { } mine)
                        saved[monitor] = mine;
                }
                catch (Exception) { }
            }
            // Scaled to fill the monitor, cropping the edges: the Mac's scaleProportionallyUpOrDown with clipping.
            desktop.SetPosition(DesktopWallpaperPosition.fill);
            foreach (var monitor in monitors(desktop))
            {
                try { desktop.SetWallpaper(monitor, target); }
                catch (Exception e) { lastError = $"Windows refused the desktop picture: {e.Message}"; }
            }
        }, fallback: () =>
        {
            if (saved.Count == 0 && keepable(legacyWallpaper(), "all") is { } mine) saved["all"] = mine;
            if (!setLegacyWallpaper(target)) lastError = "Windows refused the desktop picture.";
        });
        stored.wallpaperOriginals = saved;
        stored.wallpaperScene = id;
        ServiceStore.Save(storeFile, stored);
        current = id;
        Announce(nameof(hasOriginals));
    }

    /// Puts back the desktop picture each monitor had before the first scene.
    public void restore()
    {
        lastError = null;
        var saved = stored.wallpaperOriginals;
        withDesktop(desktop =>
        {
            if (stored.wallpaperOriginalPosition is { } position) desktop.SetPosition((DesktopWallpaperPosition)position);
            foreach (var monitor in monitors(desktop))
            {
                if (!saved.TryGetValue(monitor, out var path) || !File.Exists(path)) continue;
                try { desktop.SetWallpaper(monitor, path); }
                catch (Exception e) { lastError = $"Windows refused the desktop picture: {e.Message}"; }
            }
        }, fallback: () =>
        {
            if (saved.TryGetValue("all", out var path) && File.Exists(path)) setLegacyWallpaper(path);
        });
        stored.wallpaperOriginals = new();
        stored.wallpaperOriginalPosition = null;
        stored.wallpaperScene = null;
        ServiceStore.Save(storeFile, stored);
        current = null;
        Announce(nameof(hasOriginals));
    }

    /// A picture of the scene `width` device-independent pixels wide: 48 for the menu, larger for Settings.
    public BitmapSource? thumbnail(string id, double width = 48)
    {
        var key = $"{id}@{(int)width}";
        if (thumbnails.TryGetValue(key, out var cached)) return cached;
        try
        {
            using var stream = TextureLibrary.OpenResource(resourceName(id));
            if (stream is null) return null;
            var image = new BitmapImage();
            image.BeginInit();
            image.StreamSource = stream;
            image.DecodePixelWidth = (int)(width * 2);
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            image.Freeze();
            thumbnails[key] = image;
            return image;
        }
        catch (Exception e)
        {
            Log.Write($"Scene thumbnail {id}: {e.Message}");
            return null;
        }
    }

    /// On launch: a desktop still showing an older copy of a scene gets the one in this version
    /// (sharper pictures arrive with the update). A desktop the user has changed is left alone.
    public void upgradeInstalledCopies()
    {
        if (current is not { } id) return;
        string? target;
        try { target = installedCopy(id); }
        catch (Exception) { return; }
        if (target is null) return;
        withDesktop(desktop =>
        {
            foreach (var monitor in monitors(desktop))
            {
                try
                {
                    var shown = desktop.GetWallpaper(monitor);
                    if (!isOurs(shown) || string.Equals(Path.GetFullPath(shown), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
                        continue;
                    var name = Path.GetFileName(shown);
                    if (name == $"{id}.jpg" || name.StartsWith($"{id}-", StringComparison.Ordinal)) desktop.SetWallpaper(monitor, target);
                }
                catch (Exception) { }
            }
        }, fallback: () => { });
    }

    // MARK: Files

    public static string folder => Path.Combine(ServiceStore.folder, "Wallpapers");

    static string resourceName(string id) => $"Scenes/{id}.jpg";

    static bool isOurs(string? path) =>
        !string.IsNullOrEmpty(path) && Path.GetFullPath(path).StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// The copy in %APPDATA%\SkyDrift\Wallpapers, made if needed. Null when the scene is not in this build.
    static string? installedCopy(string id)
    {
        using var source = TextureLibrary.OpenResource(resourceName(id));
        if (source is null) return null;
        Directory.CreateDirectory(folder);
        // The size is in the name: a scene that changes in an update gets a new file, so Windows (which
        // caches desktop pictures by path) shows the new one.
        var size = source.Length;
        var target = Path.Combine(folder, $"{id}-{size}.jpg");
        if (!File.Exists(target))
        {
            var temporary = target + ".tmp";
            using (var file = File.Create(temporary)) source.CopyTo(file);
            File.Move(temporary, target, overwrite: true);
            // Older copies of this scene are no longer needed.
            foreach (var other in Directory.GetFiles(folder))
            {
                var name = Path.GetFileName(other);
                if (other != target && (name == $"{id}.jpg" || name.StartsWith($"{id}-", StringComparison.Ordinal)))
                {
                    try { File.Delete(other); } catch (Exception) { }
                }
            }
        }
        return target;
    }

    /// The user's own picture as something that can be put back later: null for a scene of ours or no
    /// picture (a plain colour). Windows keeps the picture it shows in a working file
    /// (…\Microsoft\Windows\Themes\TranscodedWallpaper) that the next picture overwrites, so a picture
    /// there is copied aside first.
    static string? keepable(string? path, string monitor)
    {
        if (string.IsNullOrEmpty(path) || isOurs(path) || !File.Exists(path)) return null;
        var themes = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Windows", "Themes");
        if (!Path.GetFullPath(path).StartsWith(themes, StringComparison.OrdinalIgnoreCase)) return path;
        try
        {
            Directory.CreateDirectory(folder);
            var tag = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(monitor)))[..12];
            var copy = Path.Combine(folder, $"original-{tag}.jpg");
            File.Copy(path, copy, overwrite: true);
            return copy;
        }
        catch (Exception) { return null; }
    }

    // MARK: The shell

    static IEnumerable<string> monitors(IDesktopWallpaper desktop)
    {
        var list = new List<string>();
        uint count;
        try { count = desktop.GetMonitorDevicePathCount(); }
        catch (Exception) { return list; }
        for (uint i = 0; i < count; i++)
        {
            try
            {
                var id = desktop.GetMonitorDevicePathAt(i);
                // Monitors Windows remembers but that are not plugged in have no rectangle.
                desktop.GetMonitorRECT(id);
                list.Add(id);
            }
            catch (Exception) { }
        }
        return list;
    }

    /// Runs `body` with the shell's IDesktopWallpaper (UI thread), or `fallback` if it can't be had.
    void withDesktop(Action<IDesktopWallpaper> body, Action fallback)
    {
        IDesktopWallpaper? desktop = null;
        try { desktop = (IDesktopWallpaper)new DesktopWallpaperClass(); }
        catch (Exception e) { Log.Write($"IDesktopWallpaper unavailable: {e.Message}"); }
        if (desktop is null)
        {
            fallback();
            return;
        }
        try { body(desktop); }
        catch (Exception e) { lastError = $"Windows refused the desktop picture: {e.Message}"; }
        finally { Marshal.ReleaseComObject(desktop); }
    }

    static unsafe string? legacyWallpaper()
    {
        var buffer = stackalloc char[520];
        return Native.SystemParametersInfoW(Native.SPI_GETDESKWALLPAPER, 520, buffer, 0) ? new string(buffer) : null;
    }

    /// One picture on every monitor, filled, through SystemParametersInfo (no IDesktopWallpaper).
    static unsafe bool setLegacyWallpaper(string path)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Control Panel\Desktop", writable: true);
            key.SetValue("WallpaperStyle", "10");
            key.SetValue("TileWallpaper", "0");
        }
        catch (Exception) { }
        fixed (char* text = path)
            return Native.SystemParametersInfoW(Native.SPI_SETDESKWALLPAPER, 0, text, Native.SPIF_UPDATEINIFILE | Native.SPIF_SENDCHANGE);
    }
}
