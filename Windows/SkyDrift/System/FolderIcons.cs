using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CozyKit;

namespace SkyDrift;

/// Christmas icons for folders the user picks, and a way to put the standard icon back. Twin of
/// FolderIcons.swift.
///
/// Windows keeps a folder's own icon the way Explorer's Properties > Customize > Change Icon does: a
/// hidden desktop.ini in the folder names an icon, and the folder is marked read-only so Explorer reads
/// it. The icon (SkyDriftIcon.ico, hidden) goes in the folder too, named relative to it, so it stays
/// with the folder when it is renamed, moved or copied, as the Mac's does. Only folders the user chose,
/// or the folders directly inside Desktop, Documents and Downloads when asked, are touched. Code
/// projects (a `.git` inside), links and hidden folders are always left alone, and a desktop.ini that was
/// already there keeps everything else it says.
internal enum FolderStyle { snowy, gift, ginger, ice, sweater, cabin }

internal static class FolderStyleExtensions
{
    extension(FolderStyle)
    {
        public static IReadOnlyList<FolderStyle> allCases => Enum.GetValues<FolderStyle>();
    }

    extension(FolderStyle style)
    {
        public string rawValue => style.ToString();
        public string id => style.rawValue;

        public string title => style switch
        {
            FolderStyle.snowy => "Snowy",
            FolderStyle.gift => "Gift-wrapped",
            FolderStyle.ginger => "Gingerbread",
            FolderStyle.ice => "Frosted ice",
            FolderStyle.sweater => "Christmas jumper",
            _ => "Snowy cabin",
        };

        /// The icon's picture, for the Settings list.
        public BitmapSource? image
        {
            get
            {
                try
                {
                    using var stream = TextureLibrary.OpenResource($"Toys/folder_{style.rawValue}.png");
                    if (stream is null) return null;
                    var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                    frame.Freeze();
                    return frame;
                }
                catch (Exception) { return null; }
            }
        }
    }

    public static FolderStyle? from(string rawValue) => Enum.TryParse<FolderStyle>(rawValue, out var s) ? s : null;
}

internal sealed class FolderIcons : ServiceObject
{
    public static readonly FolderIcons shared = new();

    /// What SkyDrift changed in a folder, so it can be undone exactly.
    internal sealed class Dressing
    {
        public FolderStyle style { get; set; }
        /// desktop.ini was SkyDrift's; otherwise only its IconResource line was.
        public bool createdIni { get; set; }
        /// The IconResource line it replaced, if any.
        public string? previousIcon { get; set; }
        /// The folder was not read-only before.
        public bool setReadOnly { get; set; }
    }

    sealed class Stored
    {
        public Dictionary<string, Dressing> dressedFolders { get; set; } = new();
        public bool folderAutoDressDesktop { get; set; }
        public string folderAutoStyle { get; set; } = "snowy";
        public bool folderRestoreAfterHolidays { get; set; } = true;
        public DateTime? folderRestoreDate { get; set; }
    }

    const string storeFile = "folders.json";
    const string iconName = "SkyDriftIcon.ico";
    readonly Stored stored;
    readonly SeasonCalendar seasons = new();
    FileSystemWatcher? watcher;
    DispatcherTimer? settle;
    DispatcherTimer? dailyTimer;
    /// Folders on the Desktop when watching started or last looked.
    HashSet<string> knownDesktop = new(StringComparer.OrdinalIgnoreCase);
    /// Renames seen since the last look, new path to old path.
    readonly Dictionary<string, string> renames = new(StringComparer.OrdinalIgnoreCase);

    /// Folder path to the style it was given, so it can be listed and restored.
    public Dictionary<string, FolderStyle> dressed => stored.dressedFolders.ToDictionary(e => e.Key, e => e.Value.style);

    /// Give new folders on the Desktop the `autoStyle` icon as they appear.
    public bool autoDressDesktop
    {
        get => stored.folderAutoDressDesktop;
        set
        {
            stored.folderAutoDressDesktop = value;
            save();
            Announce();
            updateWatcher();
        }
    }

    public FolderStyle autoStyle
    {
        get => FolderStyleExtensions.from(stored.folderAutoStyle) ?? FolderStyle.snowy;
        set
        {
            stored.folderAutoStyle = value.rawValue;
            save();
            Announce();
        }
    }

    /// Put every dressed folder back to normal on `restoreDate`.
    public bool restoreAfterHolidays
    {
        get => stored.folderRestoreAfterHolidays;
        set
        {
            stored.folderRestoreAfterHolidays = value;
            save();
            Announce();
            checkRestoreDate();
        }
    }

    public DateTime restoreDate
    {
        get => stored.folderRestoreDate ?? seasons.next(month: 1, day: 6, onOrAfter: DateTime.UtcNow);
        set
        {
            stored.folderRestoreDate = value;
            save();
            Announce();
            checkRestoreDate();
        }
    }

    FolderIcons()
    {
        stored = ServiceStore.Load<Stored>(storeFile) ?? new Stored();
        stored.dressedFolders = new Dictionary<string, Dressing>(stored.dressedFolders, StringComparer.OrdinalIgnoreCase);
    }

    /// Called once at launch: puts icons back if the date has passed, and starts the Desktop watcher if
    /// it is on. Nothing here touches the Desktop unless the user turned that on.
    public void start()
    {
        checkRestoreDate();
        updateWatcher();
        dailyTimer?.Stop();
        dailyTimer = new DispatcherTimer(TimeSpan.FromHours(1), DispatcherPriority.Background, (_, _) => checkRestoreDate(),
                                         Dispatcher.CurrentDispatcher);
        dailyTimer.Start();
    }

    // MARK: Dressing

    /// Gives each folder the style's icon. Returns the folders that could not be changed.
    public List<string> dress(IEnumerable<string> folders, FolderStyle style)
    {
        var failed = new List<string>();
        var icon = iconData(style);
        if (icon is null) return folders.ToList();
        foreach (var folder in folders)
        {
            try
            {
                var path = Path.GetFullPath(folder);
                stored.dressedFolders.TryGetValue(path, out var earlier);
                stored.dressedFolders[path] = apply(path, icon, style, earlier);
            }
            catch (Exception e)
            {
                Log.Write($"Folder icon not set: {e.Message}");
                failed.Add(folder);
            }
        }
        save();
        Announce(nameof(dressed));
        return failed;
    }

    /// The folders directly inside the user's Desktop, Documents and Downloads.
    public static List<string> homeLocations
    {
        get
        {
            var list = new List<string>
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            };
            if (downloadsFolder() is { } downloads) list.Add(downloads);
            return list.Where(p => p.Length > 0 && Directory.Exists(p)).ToList();
        }
    }

    /// Dresses every suitable folder directly inside Desktop, Documents and Downloads.
    /// Returns how many were dressed and how many could not be.
    public (int done, int failed) dressHomeFolders(FolderStyle style)
    {
        var folders = homeLocations.SelectMany(l => candidateFolders(l)).ToList();
        var failed = dress(folders, style);
        return (folders.Count - failed.Count, failed.Count);
    }

    /// Plain folders directly inside `directory`: no hidden or system folders, links (junctions such as
    /// "My Music"), or code projects (a `.git` inside, where an extra icon file would show up as a change).
    public static List<string> candidateFolders(string directory, int limit = 300)
    {
        try
        {
            return new DirectoryInfo(directory).EnumerateDirectories()
                .Where(d => (d.Attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) == 0
                            && !d.Name.StartsWith('.')
                            && !Directory.Exists(Path.Combine(d.FullName, ".git")) && !File.Exists(Path.Combine(d.FullName, ".git")))
                .Select(d => d.FullName)
                .Order(StringComparer.Ordinal)
                .Take(limit)
                .ToList();
        }
        catch (Exception) { return new(); }
    }

    // MARK: Restoring

    public void restore(string path)
    {
        if (stored.dressedFolders.TryGetValue(path, out var dressing) && Directory.Exists(path))
        {
            try { undo(path, dressing); }
            catch (Exception e) { Log.Write($"Folder icon not restored: {e.Message}"); }
        }
        stored.dressedFolders.Remove(path);
        save();
        Announce(nameof(dressed));
    }

    public void restoreAll()
    {
        foreach (var path in stored.dressedFolders.Keys.ToList()) restore(path);
    }

    /// After the holidays, put everything back and move the date on a year, so next season starts
    /// clean without the user having to remember.
    void checkRestoreDate() => checkRestoreDate(DateTime.UtcNow);

    void checkRestoreDate(DateTime now)
    {
        if (!restoreAfterHolidays || now < restoreDate) return;
        if (stored.dressedFolders.Count > 0) restoreAll();
        var current = restoreDate;
        var nextYear = current.AddDays(1);
        var local = seasons.calendar.local(current);
        stored.folderRestoreDate = seasons.next(month: local.Month, day: local.Day, onOrAfter: nextYear > now ? nextYear : now);
        save();
        Announce(nameof(restoreDate));
    }

    // MARK: Watching the Desktop

    static string desktopPath => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    void updateWatcher()
    {
        watcher?.Dispose();
        watcher = null;
        if (!autoDressDesktop || desktopPath.Length == 0 || !Directory.Exists(desktopPath)) return;
        knownDesktop = new HashSet<string>(candidateFolders(desktopPath, 1000), StringComparer.OrdinalIgnoreCase);
        renames.Clear();
        var dispatcher = Dispatcher.CurrentDispatcher;
        var watch = new FileSystemWatcher(desktopPath) { NotifyFilter = NotifyFilters.DirectoryName, IncludeSubdirectories = false };
        watch.Created += (_, _) => dispatcher.BeginInvoke(desktopTouched);
        watch.Renamed += (_, e) => dispatcher.BeginInvoke(() =>
        {
            renames[e.FullPath] = renames.TryGetValue(e.OldFullPath, out var first) ? first : e.OldFullPath;
            renames.Remove(e.OldFullPath);
            desktopTouched();
        });
        watch.EnableRaisingEvents = true;
        watcher = watch;
    }

    /// Explorer creates "New folder" and renames it a moment later; let that settle.
    void desktopTouched()
    {
        settle ??= new DispatcherTimer(TimeSpan.FromSeconds(0.6), DispatcherPriority.Background, (_, _) =>
        {
            settle!.Stop();
            desktopChanged();
        }, Dispatcher.CurrentDispatcher);
        settle.Stop();
        settle.Start();
    }

    void desktopChanged()
    {
        if (!autoDressDesktop || !Directory.Exists(desktopPath)) return;
        var now = new HashSet<string>(candidateFolders(desktopPath, 1000), StringComparer.OrdinalIgnoreCase);
        var fresh = new List<string>();
        foreach (var path in now)
        {
            if (knownDesktop.Contains(path)) continue;
            if (renames.TryGetValue(path, out var old) && knownDesktop.Contains(old) && !now.Contains(old))
            {
                // Renamed: the icon travels with the folder; keep the record in step.
                if (stored.dressedFolders.Remove(old, out var dressing))
                {
                    stored.dressedFolders[path] = dressing;
                    save();
                    Announce(nameof(dressed));
                }
            }
            else
            {
                fresh.Add(path);
            }
        }
        knownDesktop = now;
        renames.Clear();
        if (fresh.Count > 0) dress(fresh, autoStyle);
    }

    void save() => ServiceStore.Save(storeFile, stored);

    // MARK: desktop.ini

    const string section = ".ShellClassInfo";
    const string iconKey = "IconResource";

    static Dressing apply(string folder, byte[] icon, FolderStyle style, Dressing? earlier)
    {
        var ini = Path.Combine(folder, "desktop.ini");
        var iconPath = Path.Combine(folder, iconName);
        var dressing = earlier ?? new Dressing
        {
            createdIni = !File.Exists(ini),
            previousIcon = File.Exists(ini) ? readIni(ini, section, iconKey) : null,
            setReadOnly = (File.GetAttributes(folder) & (FileAttributes.ReadOnly | FileAttributes.System)) == 0,
        };
        dressing.style = style;
        if (File.Exists(iconPath)) File.SetAttributes(iconPath, FileAttributes.Normal);
        File.WriteAllBytes(iconPath, icon);
        File.SetAttributes(iconPath, FileAttributes.Hidden | FileAttributes.System);
        if (File.Exists(ini)) File.SetAttributes(ini, FileAttributes.Normal);
        if (!Native.WritePrivateProfileStringW(section, iconKey, $"{iconName},0", ini))
            throw new IOException($"desktop.ini not written ({Marshal.GetLastWin32Error()})");
        File.SetAttributes(ini, FileAttributes.Hidden | FileAttributes.System);
        if (dressing.setReadOnly) File.SetAttributes(folder, File.GetAttributes(folder) | FileAttributes.ReadOnly);
        Native.SHChangeNotify(Native.SHCNE_UPDATEITEM, Native.SHCNF_PATHW, folder, 0);
        return dressing;
    }

    static void undo(string folder, Dressing dressing)
    {
        var ini = Path.Combine(folder, "desktop.ini");
        var iconPath = Path.Combine(folder, iconName);
        if (File.Exists(ini))
        {
            File.SetAttributes(ini, FileAttributes.Normal);
            Native.WritePrivateProfileStringW(section, iconKey, dressing.previousIcon, ini);
            var left = File.ReadAllLines(ini).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith(';')).ToList();
            if (dressing.createdIni && left.All(l => l.StartsWith('[')))
                File.Delete(ini);
            else
                File.SetAttributes(ini, FileAttributes.Hidden | FileAttributes.System);
        }
        if (File.Exists(iconPath))
        {
            File.SetAttributes(iconPath, FileAttributes.Normal);
            File.Delete(iconPath);
        }
        if (dressing.setReadOnly) File.SetAttributes(folder, File.GetAttributes(folder) & ~FileAttributes.ReadOnly);
        Native.SHChangeNotify(Native.SHCNE_UPDATEITEM, Native.SHCNF_PATHW, folder, 0);
    }

    static unsafe string? readIni(string file, string section, string key)
    {
        var buffer = stackalloc char[1024];
        var length = Native.GetPrivateProfileStringW(section, key, "", buffer, 1024, file);
        return length > 0 ? new string(buffer, 0, (int)length) : null;
    }

    // MARK: The icon file

    readonly Dictionary<FolderStyle, byte[]> icons = new();

    /// The style's picture as a Windows icon: 256, 48, 32 and 16 pixel images, each PNG-compressed
    /// (supported since Windows Vista).
    byte[]? iconData(FolderStyle style)
    {
        if (icons.TryGetValue(style, out var cached)) return cached;
        try
        {
            using var stream = TextureLibrary.OpenResource($"Toys/folder_{style.rawValue}.png");
            if (stream is null) return null;
            var source = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            int[] sizes = [256, 48, 32, 16];
            var images = sizes.Select(size =>
            {
                var scaled = new TransformedBitmap(source, new ScaleTransform((double)size / source.PixelWidth,
                                                                              (double)size / source.PixelHeight));
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(scaled));
                using var png = new MemoryStream();
                encoder.Save(png);
                return png.ToArray();
            }).ToList();
            using var ico = new MemoryStream();
            using (var writer = new BinaryWriter(ico, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                writer.Write((ushort)0);
                writer.Write((ushort)1);
                writer.Write((ushort)sizes.Length);
                var offset = 6 + 16 * sizes.Length;
                for (var i = 0; i < sizes.Length; i++)
                {
                    writer.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    writer.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    writer.Write((byte)0);
                    writer.Write((byte)0);
                    writer.Write((ushort)1);
                    writer.Write((ushort)32);
                    writer.Write((uint)images[i].Length);
                    writer.Write((uint)offset);
                    offset += images[i].Length;
                }
                foreach (var image in images) writer.Write(image);
            }
            return icons[style] = ico.ToArray();
        }
        catch (Exception e)
        {
            Log.Write($"Folder icon {style.rawValue}: {e.Message}");
            return null;
        }
    }

    /// The Downloads folder, which has no Environment.SpecialFolder.
    static string? downloadsFolder()
    {
        try
        {
            var known = new Guid("374DE290-123F-4565-9164-39C4925E467B");
            if (Native.SHGetKnownFolderPath(ref known, 0, 0, out var path) == 0) return path;
        }
        catch (Exception) { }
        var guess = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        return Directory.Exists(guess) ? guess : null;
    }
}
