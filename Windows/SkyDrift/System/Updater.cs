using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Threading;

namespace SkyDrift;

/// One release in the Windows update feed, `https://skydriftmac.app/windows/latest.json`:
///
/// ```json
/// {
///   "version": "0.3.0",
///   "url": "https://skydriftmac.app/windows/SkyDrift-0.3.0.exe",
///   "size": 81234567,
///   "sha256": "9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08",
///   "signature": "MEUCIQ…",
///   "kind": "installer",
///   "arguments": "",
///   "notes": "Snow settles on the taskbar.\nThe fox naps by the campfire.",
///   "notesURL": "https://skydriftmac.app/whatsnew",
///   "minimumWindows": "10.0.19041",
///   "published": "2026-12-20T10:00:00Z"
/// }
/// ```
///
/// `signature` is an ECDSA P-256 / SHA-256 signature of the downloaded file's bytes, base64, either raw
/// (r‖s, 64 bytes) or DER as `openssl dgst -sha256 -sign` writes it. `kind` is "installer" (run it, then
/// quit so it can replace the app) or "portable" (a new SkyDrift.exe that takes the running one's
/// place). Only version, url, size, sha256 and signature are required.
internal sealed record UpdateFeed(
    [property: JsonRequired] string version,
    [property: JsonRequired] string url,
    [property: JsonRequired] long size,
    [property: JsonRequired] string sha256,
    [property: JsonRequired] string signature,
    string? kind = null,
    string? arguments = null,
    string? notes = null,
    string? notesURL = null,
    string? minimumWindows = null,
    DateTime? published = null)
{
    public bool isPortable => kind == "portable";
}

/// Updates from SkyDrift's own feed (docs/RELEASE_PLAN.md, section 3), the Windows stand-in for Sparkle.
/// As on the Mac, every update must be signed with the private half of a key whose public half is built
/// into the app (here an ECDSA P-256 key, assembly metadata "SDUpdatePublicKey"), so a hacked website
/// cannot ship a fake update. Builds without that key (debug runs, CI test builds) have no updater.
/// Twin of Updater.swift.
internal sealed class Updater : ServiceObject
{
    public static readonly Updater shared = new();

    public const string defaultFeed = "https://skydriftmac.app/windows/latest.json";
    /// Sparkle's SUScheduledCheckInterval.
    public const double checkInterval = 24 * 3600;

    bool _canCheck;
    public bool canCheck { get => _canCheck; private set => Publish(ref _canCheck, value); }
    /// The newer release the last check found, if any.
    UpdateFeed? _found;
    public UpdateFeed? found { get => _found; private set => Publish(ref _found, value); }
    /// "Downloading SkyDrift 0.3.0… 40%", or an error, for the Settings line under the button.
    string? _status;
    public string? status { get => _status; private set => Publish(ref _status, value); }

    /// Asks the user whether to install `feed` now; true installs. Set by the UI for a window of its own;
    /// left unset, a plain message box asks.
    public Func<UpdateFeed, bool>? askToInstall { get; set; }

    bool started;
    bool working;
    DispatcherTimer? timer;
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromMinutes(10) };

    sealed class Stored
    {
        public bool automaticallyChecks { get; set; } = true;
        public bool automaticallyDownloads { get; set; }
        public DateTime? lastChecked { get; set; }
        public string? skippedVersion { get; set; }
    }

    const string storeFile = "updater.json";
    readonly Stored stored = ServiceStore.Load<Stored>(storeFile) ?? new Stored();

    Updater() { }

    static string? metadata(string key) =>
        typeof(Updater).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value;

    static string feedURL => metadata("SDUpdateFeed") is { Length: > 0 } feed ? feed : defaultFeed;
    static string publicKey => metadata("SDUpdatePublicKey") ?? "";

    /// True when this build can update itself: the packaged SkyDrift.exe with a feed and a public key.
    public static bool isConfigured
    {
        get
        {
            var exe = Environment.ProcessPath ?? "";
            var packaged = Path.GetFileName(exe).Equals("SkyDrift.exe", StringComparison.OrdinalIgnoreCase)
                && !File.Exists(Path.Combine(AppContext.BaseDirectory, "SkyDrift.dll"));
            return packaged && feedURL.StartsWith("https://", StringComparison.Ordinal) && publicKey.Length >= 40;
        }
    }

    public bool isAvailable => started;

    /// Starts the updater; it checks in the background once a day.
    public void start()
    {
        if (started || !isConfigured) return;
        started = true;
        canCheck = true;
        removeLeftovers();
        // A minute after launch, then hourly looks at whether a day has passed since the last check.
        timer = new DispatcherTimer(TimeSpan.FromMinutes(1), DispatcherPriority.Background, (_, _) =>
        {
            timer!.Interval = TimeSpan.FromHours(1);
            if (!automaticallyChecks || working) return;
            if (lastChecked is { } last && (DateTime.UtcNow - last).TotalSeconds < checkInterval) return;
            check(interactive: false);
        }, Dispatcher.CurrentDispatcher);
        timer.Start();
        Announce(nameof(isAvailable));
    }

    /// "Check for Updates…": says what it found, even when up to date.
    public void checkForUpdates()
    {
        if (!started || working) return;
        check(interactive: true);
    }

    public bool automaticallyChecks
    {
        get => stored.automaticallyChecks;
        set
        {
            stored.automaticallyChecks = value;
            ServiceStore.Save(storeFile, stored);
            Announce();
        }
    }

    public bool automaticallyDownloads
    {
        get => stored.automaticallyDownloads;
        set
        {
            stored.automaticallyDownloads = value;
            ServiceStore.Save(storeFile, stored);
            Announce();
        }
    }

    public DateTime? lastChecked => stored.lastChecked;

    public string currentVersion => App.version;

    // MARK: Checking

    async void check(bool interactive)
    {
        working = true;
        canCheck = false;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, feedURL);
            request.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
            request.Headers.UserAgent.ParseAdd($"SkyDrift-Windows/{App.version}");
            using var response = await http.SendAsync(request);
            response.EnsureSuccessStatusCode();
            var feed = JsonSerializer.Deserialize<UpdateFeed>(await response.Content.ReadAsByteArrayAsync())
                       ?? throw new InvalidDataException("empty feed");
            stored.lastChecked = DateTime.UtcNow;
            ServiceStore.Save(storeFile, stored);
            Announce(nameof(lastChecked));
            if (!isNewer(feed))
            {
                found = null;
                if (interactive) say($"You're up to date: SkyDrift {App.version} is the newest version.");
                return;
            }
            if (!interactive && stored.skippedVersion == feed.version) return;
            found = feed;
            if (stored.automaticallyDownloads && !interactive)
            {
                var file = await download(feed);
                if (file is not null && ask(feed, downloaded: true)) install(feed, file);
            }
            else if (ask(feed, downloaded: false))
            {
                var file = await download(feed);
                if (file is not null) install(feed, file);
            }
            else if (!interactive)
            {
                // A scheduled reminder that was turned down: not again for this version until asked.
                stored.skippedVersion = feed.version;
                ServiceStore.Save(storeFile, stored);
            }
        }
        catch (Exception e)
        {
            Log.Write($"Update check failed: {e.Message}");
            if (interactive) say("SkyDrift couldn't check for updates. Check your internet connection and try again.");
        }
        finally
        {
            working = false;
            canCheck = started;
        }
    }

    static bool isNewer(UpdateFeed feed)
    {
        if (!Version.TryParse(feed.version, out var offered) || !Version.TryParse(App.version, out var mine)) return false;
        if (feed.minimumWindows is { } minimum && Version.TryParse(minimum, out var needed) && Environment.OSVersion.Version < needed)
            return false;
        return offered > mine;
    }

    bool ask(UpdateFeed feed, bool downloaded)
    {
        if (askToInstall is { } custom) return custom(feed);
        var notes = string.IsNullOrWhiteSpace(feed.notes) ? "" : $"\n\n{feed.notes.Trim()}";
        var question = downloaded ? "Install it now? SkyDrift will close and reopen." : "Download and install it now?";
        var answer = MessageBox.Show($"SkyDrift {feed.version} is available. You have {App.version}.{notes}\n\n{question}",
                                     "SkyDrift update", MessageBoxButton.YesNo, MessageBoxImage.Information);
        return answer == MessageBoxResult.Yes;
    }

    static void say(string text) =>
        MessageBox.Show(text, "SkyDrift", MessageBoxButton.OK, MessageBoxImage.Information);

    // MARK: Downloading and installing

    static string downloads => Path.Combine(Path.GetTempPath(), "SkyDrift-update");

    /// Fetches the release and checks its size, hash and signature. Returns its path, or null.
    async Task<string?> download(UpdateFeed feed)
    {
        try
        {
            if (!Uri.TryCreate(feed.url, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps)
                throw new InvalidDataException("the download is not https");
            Directory.CreateDirectory(downloads);
            var name = Path.GetFileName(url.LocalPath);
            if (string.IsNullOrEmpty(name) || !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = $"SkyDrift-{feed.version}.exe";
            var path = Path.Combine(downloads, name);
            using (var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                await using var source = await response.Content.ReadAsStreamAsync();
                await using var target = File.Create(path);
                var buffer = new byte[1 << 16];
                long total = 0;
                var lastShown = -1;
                int read;
                while ((read = await source.ReadAsync(buffer)) > 0)
                {
                    total += read;
                    if (total > feed.size) throw new InvalidDataException("the download is larger than the feed says");
                    await target.WriteAsync(buffer.AsMemory(0, read));
                    var percent = (int)(total * 100 / Math.Max(1, feed.size));
                    if (percent != lastShown)
                    {
                        lastShown = percent;
                        status = $"Downloading SkyDrift {feed.version}… {percent}%";
                    }
                }
            }
            // Checked off the UI thread: hashing a whole release takes a moment.
            var problem = await Task.Run(() =>
            {
                var bytes = File.ReadAllBytes(path);
                if (bytes.LongLength != feed.size) return "the download is the wrong size";
                if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(feed.sha256, StringComparison.OrdinalIgnoreCase))
                    return "the download's checksum doesn't match";
                return verify(bytes, feed.signature) ? null : "the download isn't signed by SkyDrift";
            });
            if (problem is not null) throw new InvalidDataException(problem);
            status = null;
            return path;
        }
        catch (Exception e)
        {
            Log.Write($"Update download failed: {e.Message}");
            status = "The update couldn't be downloaded. Try again later.";
            return null;
        }
    }

    /// True if `signature` is the update key's signature of `data`.
    static bool verify(byte[] data, string signature)
    {
        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);
            var signed = Convert.FromBase64String(signature);
            return key.VerifyData(data, signed, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation)
                || key.VerifyData(data, signed, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        }
        catch (Exception e)
        {
            Log.Write($"Update signature unreadable: {e.Message}");
            return false;
        }
    }

    void install(UpdateFeed feed, string file)
    {
        try
        {
            if (feed.isPortable)
            {
                // A running exe can be renamed but not overwritten: move it aside, put the new one in its
                // place, start it, and quit. The old one is removed at the next launch.
                var exe = Environment.ProcessPath ?? throw new InvalidOperationException("no path");
                var old = exe + ".old";
                if (File.Exists(old)) File.Delete(old);
                File.Move(exe, old);
                try { File.Copy(file, exe); }
                catch
                {
                    File.Move(old, exe);
                    throw;
                }
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, Arguments = $"--updated {Environment.ProcessId}" });
            }
            else
            {
                Process.Start(new ProcessStartInfo(file) { UseShellExecute = true, Arguments = feed.arguments ?? "" });
            }
            Log.Write($"Installing SkyDrift {feed.version}");
            App.Quit();
        }
        catch (Exception e)
        {
            Log.Write($"Update install failed: {e.Message}");
            status = "The update couldn't be installed. Download it from skydriftmac.app instead.";
        }
    }

    /// For App.Main, before the single-instance check: a portable update starts the new exe with
    /// `--updated <pid>` while the old one is still quitting; wait for it (at most ten seconds).
    public static void waitForPreviousInstance(string[] args)
    {
        var at = Array.IndexOf(args, "--updated");
        if (at < 0 || at + 1 >= args.Length || !int.TryParse(args[at + 1], out var pid)) return;
        try
        {
            using var previous = Process.GetProcessById(pid);
            previous.WaitForExit(10_000);
        }
        catch (Exception) { }
    }

    /// The previous exe of a portable update, and old downloads.
    static void removeLeftovers()
    {
        try
        {
            if (Environment.ProcessPath is { } exe && File.Exists(exe + ".old")) File.Delete(exe + ".old");
            if (Directory.Exists(downloads)) Directory.Delete(downloads, recursive: true);
        }
        catch (Exception) { }
    }
}
