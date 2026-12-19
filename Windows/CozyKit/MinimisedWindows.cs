// Twin of Sources/CozyKit/MinimisedWindows.swift
namespace CozyKit;

/// Counts minimised windows, which each take a tile in the Dock and so widen it, without the
/// Accessibility permission. The window list does not say which windows are minimised: one that is
/// minimised looks the same as one on another desktop, in a hidden app, or closed but kept by its
/// app (owner's diagnostics, 15 Dec 2026). So the count is built by watching: a normal window that
/// leaves the screen while it still exists was minimised, unless
/// - the Space changed (every window on the desktop leaves at once; `spaceChanged` undoes marks
///   made just before the notification arrived),
/// - its app was hidden (`appHidden` likewise),
/// - another window of the same app took its place (switching tabs: each tab is a window), or
/// - many windows left together (Mission Control, a Space change the notification missed), or
/// - it is as wide as its screen (a full-screen app's window going with its Space).
/// Space changes animate, so windows that leave up to `undoWindow` seconds either side of one do
/// not count (owner's log: some left four seconds after).
/// A marked window that is back on screen, or gone for good, stops counting.
public sealed class MinimisedWindows : IEquatable<MinimisedWindows>
{
    public record struct Window(uint id, int pid, Rect frame)
    {
        public uint id { get; set; } = id;
        public int pid { get; set; } = pid;
        public Rect frame { get; set; } = frame;
    }

    public record struct Mark(int pid, double since)
    {
        public int pid { get; set; } = pid;
        public double since { get; set; } = since;
    }

    /// Marks this recent are undone when the Space changes or their app hides.
    public const double undoWindow = 3.0;
    /// More windows than this leaving in one poll is not the user minimising them.
    public const int maxAtOnce = 3;
    /// A window that appears within this many points of where one left is the same window's tab.
    public const double tabTolerance = 4;

    /// A window that exists but is not on screen, as SkyDrift finds it when it starts.
    public record struct OffScreen(uint id, int pid, Rect frame)
    {
        public uint id { get; set; } = id;
        public int pid { get; set; } = pid;
        /// Cocoa coordinates.
        public Rect frame { get; set; } = frame;
    }

    private Dictionary<uint, Mark> _marked = [];
    private List<string> _events = [];
    private Dictionary<uint, Window> previous = [];
    private double lastSpaceChange = double.NegativeInfinity;

    public IReadOnlyDictionary<uint, Mark> marked => _marked;
    /// What happened lately, newest last, for Copy Diagnostics.
    public IReadOnlyList<string> events => _events;

    public MinimisedWindows() { }

    /// Swift's `var copy = windows`.
    public MinimisedWindows copy() => new()
    {
        _marked = new(_marked),
        _events = new(_events),
        previous = new(previous),
        lastSpaceChange = lastSpaceChange,
    };

    public int count => _marked.Count;

    /// One look at the screen. `onScreen`: the normal windows on screen now. `exists`: whether a
    /// window that has just left the screen still exists (asked only for those). `hidden`: whether
    /// an app is hidden. Returns true when the marks changed.
    public bool observe(IEnumerable<Window> onScreen, double now, Func<uint, bool> exists, Func<int, bool> hidden,
                        IEnumerable<Rect>? screens = null)
    {
        var screenList = screens?.ToList() ?? [];
        var before = new Dictionary<uint, Mark>(_marked);
        var current = new Dictionary<uint, Window>();
        foreach (var window in onScreen) current[window.id] = window;
        foreach (var id in current.Keys)
        {
            if (!_marked.ContainsKey(id)) continue;
            _marked.Remove(id);
            note($"#{id} back on screen", now);
        }

        var left = previous.Values.Where(w => !current.ContainsKey(w.id)).ToList();
        if (left.Count > 0 && left.Count <= maxAtOnce && now - lastSpaceChange > undoWindow)
        {
            var appeared = current.Values.Where(w => !previous.ContainsKey(w.id)).ToList();
            foreach (var window in left)
            {
                if (screenList.Any(s => window.frame.width >= s.width - 1 && window.frame.intersects(s)))
                    note($"#{window.id} left: as wide as the screen (a full-screen Space)", now);
                else if (hidden(window.pid))
                    note($"#{window.id} left: app hidden", now);
                else if (appeared.Any(a => a.pid == window.pid && sameFrame(a.frame, window.frame)))
                    note($"#{window.id} left: another tab took its place", now);
                else if (!exists(window.id))
                    note($"#{window.id} left: closed", now);
                else
                {
                    _marked[window.id] = new Mark(window.pid, now);
                    note($"#{window.id} left: minimised", now);
                }
            }
        }
        else if (left.Count > 0)
        {
            note($"{left.Count} left at once or just after a Space change: not counted", now);
        }
        previous = current;
        return !sameMarks(_marked, before);
    }

    /// The desktop changed: windows left because of that, not because they were minimised.
    public void spaceChanged(double now)
    {
        lastSpaceChange = now;
        var before = _marked.Count;
        _marked = _marked.Where(e => now - e.Value.since > undoWindow).ToDictionary();
        note("Space changed" + (_marked.Count < before ? $": undid {before - _marked.Count}" : ""), now);
    }

    /// An app was hidden: its windows left with it.
    public void appHidden(int pid, double now)
    {
        var before = _marked.Count;
        _marked = _marked.Where(e => e.Value.pid != pid || now - e.Value.since > undoWindow).ToDictionary();
        if (_marked.Count < before) note($"app hidden: undid {before - _marked.Count}", now);
    }

    /// A first count when SkyDrift starts with nothing saved: windows minimised before it ran were
    /// never seen leaving. Of the windows that exist but are off screen it counts only those it can
    /// tell are minimised, so it may count too few but not too many (too many would push the Dock's
    /// snow past its ends):
    /// - none at all with more than one desktop (a window there is off screen too);
    /// - not a window as wide as its screen (a full-screen Space), nor any other window of an app that
    ///   has one: such an app's kept, hidden windows look just like minimised ones;
    /// - not a window sitting exactly in a screen's bottom-left corner: apps keep windows there that
    ///   were never shown;
    /// - not a window of a hidden app.
    /// `appHidden` says whether an app is hidden; apps that do not show in the Dock are left out
    /// before this is called.
    public void seed(IReadOnlyList<OffScreen> windows, IReadOnlyList<Rect> screens, bool oneDesktop, double now,
                     Func<int, bool> appHidden)
    {
        if (!oneDesktop)
        {
            note("first count: skipped, more than one desktop", now);
            return;
        }
        bool fullScreen(Rect frame) => screens.Any(s => frame.width >= s.width - 1 && frame.intersects(s));
        bool inCorner(Rect frame) => screens.Any(s => Math.Abs(frame.minX - s.minX) <= 1 && Math.Abs(frame.minY - s.minY) <= 1);
        var fullScreenApps = windows.Where(w => fullScreen(w.frame)).Select(w => w.pid).ToHashSet();
        var added = 0;
        foreach (var window in windows)
        {
            if (_marked.ContainsKey(window.id)) continue;
            if (fullScreenApps.Contains(window.pid) || inCorner(window.frame) || appHidden(window.pid)) continue;
            _marked[window.id] = new Mark(window.pid, now - 3600);
            added += 1;
        }
        note($"first count: {added} of {windows.Count} off-screen windows", now);
    }

    private void note(string text, double now)
    {
        _events.Add($"{(long)now.rounded()} s: {text}");
        if (_events.Count > 12) _events.RemoveRange(0, _events.Count - 12);
    }

    /// Drops marks for windows that are gone (closed, or their app quit). `existing`: every window
    /// that exists now, on screen or not.
    public bool prune(IReadOnlySet<uint> existing)
    {
        var before = _marked.Count;
        _marked = _marked.Where(e => existing.Contains(e.Key)).ToDictionary();
        return _marked.Count != before;
    }

    /// Marks kept from an earlier run (SkyDrift was updated or restarted while windows stayed
    /// minimised). `offScreen`: windows that exist now and are not on screen, with their app's process.
    /// A mark only comes back for the same window of the same app (window numbers start over after
    /// a restart of the Mac).
    public void restore(IReadOnlyDictionary<uint, Mark> saved, IReadOnlyDictionary<uint, int> offScreen)
    {
        foreach (var (id, mark) in saved.ToList())
            if (offScreen.TryGetValue(id, out var pid) && pid == mark.pid) _marked[id] = mark;
    }

    private static bool sameFrame(Rect a, Rect b) =>
        Math.Abs(a.minX - b.minX) <= tabTolerance && Math.Abs(a.minY - b.minY) <= tabTolerance
        && Math.Abs(a.width - b.width) <= tabTolerance && Math.Abs(a.height - b.height) <= tabTolerance;

    private static bool sameMarks<K, V>(IReadOnlyDictionary<K, V> a, IReadOnlyDictionary<K, V> b) =>
        a.Count == b.Count && a.All(e => b.TryGetValue(e.Key, out var v) && EqualityComparer<V>.Default.Equals(v, e.Value));

    // Swift's Equatable compares every stored property.
    public bool Equals(MinimisedWindows? o) =>
        o is not null && sameMarks(_marked, o._marked) && _events.SequenceEqual(o._events)
        && sameMarks(previous, o.previous) && lastSpaceChange.Equals(o.lastSpaceChange);

    public override bool Equals(object? o) => Equals(o as MinimisedWindows);
    public override int GetHashCode() => HashCode.Combine(_marked.Count, _events.Count, previous.Count);
}
