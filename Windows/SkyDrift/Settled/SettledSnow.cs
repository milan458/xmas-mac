using System.Windows.Threading;
using CozyKit;

namespace SkyDrift;

/// One pile ready to draw, in global coordinates.
internal sealed class PileDrawable
{
    public double originX;
    public double baselineY;
    public double cellWidth;
    public List<float> heights = new();
    public List<HalfOpenRange<int>> segments = new();
    /// The edge's velocity (points per second) when `timestamp` was measured. The renderer moves the pile
    /// along it between snapshots, so snow keeps up with a dragged window.
    public Float2 velocity;
    public double timestamp;

    public double maxX => originX + heights.Count * cellWidth;
}

/// All settled snow: one pile per window top edge and one along the ground of each screen (the top of
/// the taskbar, or the bottom of the screen), plus clumps falling between them. Runs on the UI thread.
/// Renderers read `drawables` (redrawn when `version` changes) and `chunks` (every frame), and drive the
/// clumps with `step`. Twin of SettledSnow.swift; the Mac's Dock pile has no Windows counterpart, as the
/// taskbar is the ground.
internal sealed class SettledSnow
{
    enum KeyKind { window, ground, dock }

    readonly record struct Key(KeyKind kind, long id)
    {
        public static Key window(uint id) => new(KeyKind.window, id);
        public static Key ground(int index) => new(KeyKind.ground, index);
        public static readonly Key dock = new(KeyKind.dock, 0);

        /// Stable id for landing surfaces.
        public int surfaceID => kind switch
        {
            KeyKind.window => (int)id,
            KeyKind.ground => -1 - (int)id,
            _ => dockSurfaceID,
        };
    }

    /// The Dock's landing surface id on the Mac. Window tops use their window id; the ground of the
    /// screens uses -1 - screen index.
    public const int dockSurfaceID = -1000;

    /// Whether a landing surface is the ground of a screen.
    public static bool isGround(int surface) => surface < 0 && surface > dockSurfaceID;

    sealed class Host
    {
        public Key key;
        public double minX;
        public double edgeY;
        public double width;
        public List<Rect> occluders = new();
        public Float2 velocity;
    }

    readonly record struct Kind(float maxHeight, float cornerRadius, float rateScale);

    sealed class WindowEntry
    {
        public SnowPile pile = null!;
        public Rect frame;
        public double lastSeen;
        /// The cells in view when the window was last on screen (its snow falls from these if it closes).
        public List<HalfOpenRange<int>> shown = new();
        /// For shake detection: last direction of fast movement on each axis, and recent reversals.
        public int lastSignX, lastSignY;
        public List<double> reversals = new();
    }

    static readonly Kind windowKind = new(5, 12, 1);
    /// The ground keeps filling into a real drift for the plough to clear.
    static readonly Kind groundKind = new(80, 0, 1.3f);

    /// Mean height gained per second on an empty pile at full intensity, in points.
    public const float baseRate = 0.45f;
    /// Snow lands faster for the first seconds after launch, so windows are white almost at once.
    public const float launchBoost = 3;
    public const double launchBoostDuration = 15;
    /// Piles of windows that vanish (minimised, other desktop) are kept this long in case they return.
    public const double forgetAfter = 600;
    public const double tickInterval = 0.1;

    // Shaking and dragging (points per second).
    /// Faster than this, all of a window's snow comes off at once.
    public const double knockOffSpeed = 1400;
    /// Faster than this, a few crumbs come off; slower drags carry the snow.
    public const double crumbleSpeed = 450;
    /// A direction change only counts towards a shake above this speed.
    public const double shakeSpeed = 250;
    /// This many direction changes within `shakeWindow` seconds is a shake.
    public const int shakeReversals = 2;
    public const double shakeWindow = 0.9;

    // Inputs
    public double intensity = 0.6;
    /// "Keep the front window clear": no snow settles on the front window.
    public bool keepFrontWindowClear;
    /// Windows shaken hard enough to knock their snow off since the toys last looked, with the window's
    /// velocity: snowballs resting on them come off too (ToySystem).
    readonly List<(int surface, Double2 velocity)> pendingShakes = new();
    /// Extra settling while nobody is at the PC (PlaySystem's away mode).
    public float rateBoost = 1;

    float ceiling = 1;
    /// "Drift until Christmas": how deep the ground drift may get today, as a share of its full depth.
    public float groundCeiling
    {
        get => ceiling;
        set
        {
            if (value == ceiling) return;
            ceiling = value;
            foreach (var pile in groundPiles.Values) pile.setCeiling(ceiling);
        }
    }
    /// The drift's full depth, points (the marker sits at `groundCeiling` of it).
    public static float groundFullDepth => groundKind.maxHeight;

    bool isSnowing = true;
    public bool snowing
    {
        get => isSnowing;
        set { isSnowing = value; UpdateTimer(); }
    }

    bool pileOn = true;
    public bool pileOnWindows
    {
        get => pileOn;
        set
        {
            if (value == pileOn) return;
            pileOn = value;
            if (!pileOn) windowPiles.Clear();
            rebuild();
        }
    }

    /// Rain melts the piles instead of adding to them; no precipitation leaves them alone.
    public Precipitation precipitation = Precipitation.snow;

    bool behind;
    public bool behindWindows
    {
        get => behind;
        set { if (value != behind) { behind = value; rebuild(); } }
    }

    // Output
    public List<PileDrawable> drawables { get; private set; } = new();
    public int version { get; private set; }
    public List<SnowChunk> chunks => chunkSystem.chunks;

    WindowSnapshot snapshot = WindowSnapshot.empty;
    List<Rect> screens = new();
    /// The ground line of each screen (the top of its taskbar, or its bottom edge).
    List<double> groundYs = new();
    /// The Mac's Dock top, where the campfire can sit. Windows has none: the taskbar is the ground.
    public DockEdge? dockTop => null;
    readonly Dictionary<uint, WindowEntry> windowPiles = new();
    readonly Dictionary<int, SnowPile> groundPiles = new();
    List<Host> hosts = new();
    Dictionary<Key, List<HalfOpenRange<int>>> visible = new();
    List<LandingSurface> surfaces = new();
    Dictionary<int, Key> surfaceKeys = new();
    Dictionary<int, Float2> surfaceVelocities = new();
    readonly ChunkSystem chunkSystem = new();
    double lastChunkStep;
    SplitMix64 rng = new(SwiftRandom.random(R.closed(0UL, ulong.MaxValue)));
    DispatcherTimer? timer;
    bool needsPublish;
    readonly double startTime = Clock.now;

    public void start()
    {
        updateScreens();
        UpdateTimer();
    }

    public void stop()
    {
        timer?.Stop();
        timer = null;
    }

    public void updateScreens()
    {
        var frames = Screens.frames.ToList();
        if (!frames.SequenceEqual(screens))
        {
            screens = frames;
            groundPiles.Clear();
        }
        rebuild();
    }

    public void update(WindowSnapshot snapshot)
    {
        this.snapshot = snapshot;
        if (snapshot.closed.Count > 0) DropClosed(snapshot.closed);
        rebuild();
    }

    /// Advances falling clumps to `now`. Every screen's renderer calls this each frame; only the first
    /// call per frame does anything.
    public void step(double now)
    {
        var dt = now - lastChunkStep;
        if (!(dt > 0.004)) return;
        lastChunkStep = now;
        if (chunkSystem.isEmpty) return;

        var floorY = (screens.Count > 0 ? screens.Min(s => s.minY) : 0) - 40;
        var landings = chunkSystem.step(Math.Min(dt, 1.0 / 30), surfaces, (id, cell) =>
        {
            if (!surfaceKeys.TryGetValue(id, out var key) || Pile(key) is not SnowPile pile || !pile.hasRoom(cell)) return null;
            return pile.heights[cell];
        }, floorY);
        if (landings.Count == 0) return;
        foreach (var landing in landings)
        {
            if (!(landing.volume > 0) || !surfaceKeys.TryGetValue(landing.surface, out var key)) continue;
            Pile(key)?.deposit(landing.cell, landing.volume);
        }
        Publish();
    }

    void UpdateTimer()
    {
        if (isSnowing && timer is null)
        {
            timer = new DispatcherTimer(TimeSpan.FromSeconds(tickInterval), DispatcherPriority.Normal, (_, _) => Tick(),
                                        Dispatcher.CurrentDispatcher);
            timer.Start();
        }
        else if (!isSnowing)
        {
            timer?.Stop();
            timer = null;
        }
    }

    void Tick()
    {
        var now = Clock.now;
        var boost = now - startTime < launchBoostDuration ? launchBoost : 1;
        var rate = baseRate * (float)intensity * boost * rateBoost;
        var dt = (float)tickInterval;
        switch (precipitation)
        {
            case Precipitation.snow: break;
            case Precipitation.rain:
                // About a point every two seconds in steady rain: a full ground drift melts in a few minutes.
                meltAll(0.5f * (float)Math.Max(intensity, 0.3) * dt);
                Publish();
                return;
            default:
                return;
        }

        foreach (var host in hosts)
        {
            if (!visible.TryGetValue(host.key, out var segments) || Pile(host.key) is not SnowPile pile) continue;
            // The drift fills its whole width, hidden or not.
            if (host.key.kind == KeyKind.ground) segments = new() { R.halfOpen(0, pile.heights.Count) };
            if (segments.Count == 0) continue;
            var scale = host.key.kind == KeyKind.ground ? groundKind.rateScale : windowKind.rateScale;
            pile.accumulate(dt, rate * scale, segments);
        }
        foreach (var (id, entry) in windowPiles.ToList())
            if (now - entry.lastSeen >= forgetAfter) windowPiles.Remove(id);
        Publish();
    }

    /// Recompute hosts, attach or resize piles, shake windows, and work out what is visible.
    void rebuild()
    {
        var now = Clock.now;
        var hosts = new List<Host>();
        var shaken = new List<(uint id, float fraction)>();
        var windows = snapshot.windows;
        // Only a window the user is dragging can be shaken: windows also move when they snap or animate,
        // and none of that holds the mouse button.
        var dragging = Pointer.primaryDown;

        // Window tops. Behind-windows mode draws under every window, so their tops cannot hold snow.
        if (pileOn && !behind)
        {
            uint? front = keepFrontWindowClear ? windows.FirstOrDefault(w => w.layer == 0).id : null;
            for (int index = 0; index < windows.Count; index++)
            {
                var window = windows[index];
                if (window.layer != 0 || window.id == front) continue;
                var frame = window.frame;
                // A maximised or full-screen window's top is the screen's top edge: no room above it for snow.
                if (TouchesScreenTop(frame)) continue;
                if (windowPiles.TryGetValue(window.id, out var entry))
                {
                    if (entry.frame.width != frame.width)
                    {
                        var anchor = entry.frame.minX == frame.minX ? SnowPile.ResizeAnchor.leading
                            : entry.frame.maxX == frame.maxX ? SnowPile.ResizeAnchor.trailing : SnowPile.ResizeAnchor.stretch;
                        entry.pile.resize(frame.width, anchor);
                    }
                    if (ShakeFraction(entry, window.velocity, dragging, now) is float fraction) shaken.Add((window.id, fraction));
                    entry.frame = frame;
                    entry.lastSeen = now;
                }
                else
                {
                    var pile = new SnowPile(frame.width, windowKind.maxHeight, windowKind.cornerRadius,
                                            unchecked((ulong)window.id * 0x9E37_79B9));
                    windowPiles[window.id] = new WindowEntry { pile = pile, frame = frame, lastSeen = now };
                }
                hosts.Add(new Host
                {
                    key = Key.window(window.id), minX = frame.minX, edgeY = frame.maxY, width = frame.width,
                    occluders = windows.Take(index).Select(w => w.frame).ToList(),
                    velocity = new Float2((float)window.velocity.x, (float)window.velocity.y),
                });
            }
        }

        // The ground of each screen: the top of its taskbar, or its bottom edge. It sits in front of
        // windows, so full-screen and maximised apps get settled snow too.
        var screenInfos = Screens.all;
        var grounds = new List<double>();
        for (int index = 0; index < screens.Count; index++)
        {
            var screen = screens[index];
            var groundY = index < screenInfos.Count ? Taskbar.GroundY(screenInfos[index], windows) : screen.minY;
            grounds.Add(groundY);
            if (!groundPiles.ContainsKey(index))
            {
                var pile = new SnowPile(screen.width, groundKind.maxHeight, groundKind.cornerRadius, (ulong)index + 0x6A0);
                pile.setCeiling(ceiling);
                groundPiles[index] = pile;
            }
            hosts.Add(new Host { key = Key.ground(index), minX = screen.minX, edgeY = groundY, width = screen.width });
        }
        groundYs = grounds;

        var newVisible = new Dictionary<Key, List<HalfOpenRange<int>>>();
        var newSurfaces = new List<LandingSurface>();
        var newKeys = new Dictionary<int, Key>();
        var newVelocities = new Dictionary<int, Float2>();
        foreach (var host in hosts)
        {
            if (Pile(host.key) is not SnowPile pile) continue;
            var runs = EdgeVisibility.visibleCells(host.minX, host.edgeY, pile.heights.Count, pile.cellWidth,
                                                   pile.maxHeight, host.occluders);
            newVisible[host.key] = runs;
            var id = host.key.surfaceID;
            newSurfaces.Add(new LandingSurface(id, host.minX, host.edgeY, pile.cellWidth, pile.heights.Count, runs));
            newKeys[id] = host.key;
            if (host.key.kind == KeyKind.window && windowPiles.TryGetValue((uint)host.key.id, out var e)) e.shown = runs;
            if (host.velocity != Float2.zero) newVelocities[id] = host.velocity;
        }
        this.hosts = hosts;
        visible = newVisible;
        surfaces = newSurfaces;
        surfaceKeys = newKeys;
        surfaceVelocities = newVelocities;

        foreach (var (id, fraction) in shaken)
        {
            KnockOff(id, fraction);
            if (fraction >= 0.5f && hosts.FirstOrDefault(h => h.key == Key.window(id)) is Host host)
                pendingShakes.Add((Key.window(id).surfaceID, new Double2(host.velocity.x, host.velocity.y)));
        }
        Publish();
    }

    /// How much snow a window's latest movement knocks off: 1 for a shake or a very fast move, a small
    /// fraction for a brisk drag, null for a slow drag (the snow rides along).
    static float? ShakeFraction(WindowEntry entry, Double2 v, bool dragging, double now)
    {
        if (!dragging)
        {
            entry.reversals.Clear();
            entry.lastSignX = entry.lastSignY = 0;
            return null;
        }
        if (Math.Abs(v.x) > shakeSpeed)
        {
            var sign = v.x > 0 ? 1 : -1;
            if (entry.lastSignX != 0 && entry.lastSignX != sign) entry.reversals.Add(now);
            entry.lastSignX = sign;
        }
        if (Math.Abs(v.y) > shakeSpeed)
        {
            var sign = v.y > 0 ? 1 : -1;
            if (entry.lastSignY != 0 && entry.lastSignY != sign) entry.reversals.Add(now);
            entry.lastSignY = sign;
        }
        entry.reversals.RemoveAll(t => now - t > shakeWindow);

        var speed = Math.Sqrt(v.x * v.x + v.y * v.y);
        if (entry.reversals.Count >= shakeReversals || speed > knockOffSpeed)
        {
            entry.reversals.Clear();
            return 1;
        }
        if (speed > crumbleSpeed) return 0.012f;
        return null;
    }

    /// Windows that were closed (or whose program quit): the snow that was in view on them falls, instead
    /// of vanishing with the window. A window last seen a while ago just loses its pile.
    void DropClosed(List<uint> ids)
    {
        var now = Clock.now;
        foreach (var id in ids)
        {
            if (!windowPiles.Remove(id, out var entry)) continue;
            if (!(now - entry.lastSeen < 2) || entry.shown.Count == 0) continue;
            var clumps = entry.pile.takeClumps(entry.shown, 1);
            if (clumps.Count == 0) continue;
            var frame = entry.frame;
            var host = new Host { key = Key.window(id), minX = frame.minX, edgeY = frame.maxY, width = frame.width };
            Drop(clumps, host, entry.pile.cellWidth, Double2.zero, R.closed(0.0, 25.0), Key.window(id).surfaceID);
        }
    }

    /// Turns some or all of a window's visible snow into falling clumps.
    void KnockOff(uint id, float fraction)
    {
        if (!windowPiles.TryGetValue(id, out var entry) || hosts.FirstOrDefault(h => h.key == Key.window(id)) is not Host host ||
            !visible.TryGetValue(Key.window(id), out var segments) || segments.Count == 0) return;
        var clumps = entry.pile.takeClumps(segments, fraction);
        if (clumps.Count == 0) return;
        // Snow breaks off and drops: a little of the window's sideways motion, a short hop, then gravity
        // takes it straight down onto whatever is below.
        Drop(clumps, host, entry.pile.cellWidth, new Double2(Math.Clamp(host.velocity.x * 0.12, -90, 90), 0),
             R.closed(0.0, 50.0), Key.window(id).surfaceID);
    }

    /// Turns clumps taken off a host's pile into falling snow. `push` is added to every clump's velocity,
    /// with a random upward `hop`. A clump never lands back on `source`. `under` is how much snow is left
    /// under a clump (it came off the top of the drift); none for a clump taken down to the edge.
    void Drop(List<SnowPile.Clump> clumps, Host host, double cellWidth, Double2 push, ClosedRange<double> hop, int? source,
              Func<SnowPile.Clump, double>? under = null)
    {
        foreach (var clump in clumps)
        {
            var x = host.minX + clump.centre * cellWidth;
            var y = host.edgeY + (under?.Invoke(clump) ?? 0) + clump.meanHeight / 2.0;
            var radius = (float)Math.Min(6, Math.Max(0.9, Math.Sqrt(clump.volume / Math.PI)));
            var velocity = push + new Double2(SwiftRandom.random(R.closed(-35.0, 35.0), ref rng), SwiftRandom.random(hop, ref rng));
            chunkSystem.add(new SnowChunk(new Double2(x, y), velocity, radius,
                                          SwiftRandom.random(R.halfOpen(0f, 1f), ref rng), clump.volume, source));
            // A few loose crumbs with each clump read as powder breaking up.
            if (SwiftRandom.random(R.halfOpen(0f, 1f), ref rng) < 0.5f)
            {
                var crumbVelocity = velocity + new Double2(SwiftRandom.random(R.closed(-25.0, 25.0), ref rng),
                                                           SwiftRandom.random(R.closed(-10.0, 30.0), ref rng));
                chunkSystem.add(new SnowChunk(new Double2(x + SwiftRandom.random(R.closed(-3.0, 3.0), ref rng), y), crumbVelocity,
                                              SwiftRandom.random(R.closed(0.6f, 1.2f), ref rng),
                                              SwiftRandom.random(R.halfOpen(0f, 1f), ref rng), 0, source));
            }
        }
        lastChunkStep = Clock.now;
    }

    /// A snowball breaking apart: clumps and crumbs burst out of it, most of them forward and up. `snow` is
    /// how much snow the clumps carry between them (square points), settling where they land; with none
    /// given each big clump carries a little.
    public void shatter(Double2 centre, double radius, Double2 push, double? snow = null)
    {
        var count = Math.Min(46, 8 + (int)radius);
        var each = snow is double s ? (float)(s / (count * 0.6)) : 6f;
        for (int i = 0; i < count; i++)
        {
            var angle = SwiftRandom.random(R.halfOpen(0.0, 2 * Math.PI), ref rng);
            var offset = new Double2(Math.Cos(angle), Math.Sin(angle)) * radius * SwiftRandom.random(R.closed(0.2, 0.95), ref rng);
            var speed = SwiftRandom.random(R.closed(50.0, 200.0), ref rng);
            var velocity = push + new Double2(Math.Cos(angle) * speed, Math.Abs(Math.Sin(angle)) * speed + 60);
            var big = SwiftRandom.random(R.halfOpen(0f, 1f), ref rng) < 0.6f;
            chunkSystem.add(new SnowChunk(centre + offset, velocity,
                big ? SwiftRandom.random(R.closed(2.5f, 5.5f), ref rng) : SwiftRandom.random(R.closed(0.8f, 1.6f), ref rng),
                SwiftRandom.random(R.halfOpen(0f, 1f), ref rng), big ? each : 0, null));
        }
        lastChunkStep = Clock.now;
    }

    // MARK: The pointer

    /// The pointer moving from `from` to `to` (global points) plays with the settled snow: where it passes
    /// through the snow on a window top, that snow falls off onto whatever is below; a quick sweep through
    /// the drift on the ground kicks some of it up ahead of it.
    public void brush(Double2 from, Double2 to, Double2 velocity, bool kick)
    {
        if (from == to) return;
        var changed = false;
        foreach (var host in hosts)
        {
            if (!visible.TryGetValue(host.key, out var segments) || segments.Count == 0) continue;
            switch (host.key.kind)
            {
                case KeyKind.window:
                {
                    if (!windowPiles.TryGetValue((uint)host.key.id, out var entry)) continue;
                    var cells = PointerBrush.cells(from, to, host.minX, host.edgeY, entry.pile.cellWidth, entry.pile.heights.Count,
                                                   entry.pile.maxHeight, segments);
                    if (cells.Count == 0) continue;
                    var clumps = entry.pile.takeClumps(cells, 1);
                    changed = true;
                    Drop(clumps, host, entry.pile.cellWidth, Nudge(velocity), R.closed(0.0, 40.0), host.key.surfaceID);
                    break;
                }
                case KeyKind.ground:
                {
                    if (!kick || !groundPiles.TryGetValue((int)host.key.id, out var pile)) continue;
                    var cells = PointerBrush.kickCells(to, host.minX, host.edgeY, pile.cellWidth, pile.heights, segments);
                    if (cells.Count == 0) continue;
                    var clumps = new List<SnowPile.Clump>();
                    foreach (var run in cells) clumps.AddRange(pile.skim(run, PointerBrush.kickDepth));
                    changed = true;
                    // Thrown up and along the way the pointer went; it may land back on the drift further on.
                    var along = Math.Clamp(velocity.x * 0.45, -480, 480);
                    var left = pile.heights.ToArray();
                    Drop(clumps, host, pile.cellWidth, new Double2(along, 110), R.closed(0.0, 190.0), null,
                         clump => left[Math.Min(left.Length - 1, Math.Max(0, (int)clump.centre))]);
                    break;
                }
            }
        }
        if (changed) Publish();
    }

    /// A little of the pointer's sideways motion for snow it knocks off.
    static Double2 Nudge(Double2 velocity) => new(Math.Clamp(velocity.x * 0.15, -110, 110), 0);

    // MARK: Toys

    int ScreenIndex(double x) => screens.FindIndex(s => s.minX <= x && x < s.maxX);

    /// Height of the ground drift at a global x, or null if no screen's ground is there.
    public double? groundHeight(double atGlobalX)
    {
        var index = ScreenIndex(atGlobalX);
        if (index < 0 || !groundPiles.TryGetValue(index, out var pile)) return null;
        var cell = (int)((atGlobalX - screens[index].minX) / pile.cellWidth);
        if (cell < 0 || cell >= pile.heights.Count) return null;
        return pile.heights[cell];
    }

    /// The ground line (global y) at a global x: the top of the taskbar there, or the screen's bottom.
    /// The Mac's ground is always the screen's `minY`; on Windows toys standing on the ground ask here.
    public double? groundY(double atGlobalX)
    {
        var index = ScreenIndex(atGlobalX);
        return index >= 0 && index < groundYs.Count ? groundYs[index] : null;
    }

    /// The ground line of screen `index` (in `Screens.all` order).
    public double groundY(int screenIndex) =>
        screenIndex >= 0 && screenIndex < groundYs.Count ? groundYs[screenIndex]
        : screenIndex >= 0 && screenIndex < screens.Count ? screens[screenIndex].minY : 0;

    /// Melts the ground drift around a global x (a campfire). Returns true if anything changed.
    public bool meltGround(double atGlobalX, double halfWidth, float amount)
    {
        var index = ScreenIndex(atGlobalX);
        if (index < 0 || !groundPiles.TryGetValue(index, out var pile)) return false;
        var cell = (int)((atGlobalX - screens[index].minX) / pile.cellWidth);
        var radius = Math.Max(1, (int)(halfWidth / pile.cellWidth));
        int lower = Math.Max(0, cell - radius), upper = Math.Min(pile.heights.Count, cell + radius);
        if (lower >= upper) return false;
        var any = false;
        for (int i = lower; i < upper; i++) if (pile.heights[i] > 0) { any = true; break; }
        if (!any) return false;
        pile.melt(cell, radius, amount);
        Publish();
        return true;
    }

    /// Edges a snowball can stand on, and the snow on them.
    public IReadOnlyList<LandingSurface> landingSurfaces => surfaces;

    /// The shakes since the last call, once each.
    public List<(int surface, Double2 velocity)> takeShakes()
    {
        var taken = pendingShakes.ToList();
        pendingShakes.Clear();
        return taken;
    }

    /// How fast a landing surface's window is moving (points per second), as of the latest snapshot.
    public Double2 velocity(int surface) =>
        surfaceVelocities.TryGetValue(surface, out var v) ? new Double2(v.x, v.y) : Double2.zero;

    public float? snowHeight(int surface, int cell)
    {
        if (!surfaceKeys.TryGetValue(surface, out var key) || Pile(key) is not SnowPile pile || cell < 0 || cell >= pile.heights.Count)
            return null;
        return pile.heights[cell];
    }

    /// A rolling snowball takes some of the snow in `from..<to` of a surface. Returns the area taken.
    public float collectSnow(int surface, int from, int to)
    {
        if (!surfaceKeys.TryGetValue(surface, out var key) || Pile(key) is not SnowPile pile) return 0;
        var taken = pile.take(R.halfOpen(from, to), SnowballSystem.pickUp);
        if (taken > 0) needsPublish = true;
        return taken * pile.cellWidth;
    }

    /// Publishes pile changes made by toys since the last call (at most once a frame).
    public void flushToyChanges()
    {
        if (!needsPublish) return;
        needsPublish = false;
        Publish();
    }

    /// Clears the ground of every screen (the plough) between two global x positions; returns the area
    /// removed so the plough can push a mound.
    public float clearGround(double fromGlobalX, double toGlobalX)
    {
        float removed = 0;
        for (int index = 0; index < screens.Count; index++)
        {
            if (!groundPiles.TryGetValue(index, out var pile)) continue;
            var screen = screens[index];
            var lower = Math.Max(0, (int)((Math.Min(fromGlobalX, toGlobalX) - screen.minX) / pile.cellWidth));
            var upper = Math.Min(pile.heights.Count, (int)((Math.Max(fromGlobalX, toGlobalX) - screen.minX) / pile.cellWidth) + 1);
            if (lower >= upper) continue;
            removed += pile.take(R.halfOpen(lower, upper), 1) * pile.cellWidth;
        }
        if (removed > 0) Publish();
        return removed;
    }

    /// The surface a toy driving at the pointer stands on: the highest one at `x` whose top is at or below
    /// `y + slack` (a window top or the ground of a screen).
    public LandingSurface? surface(Double2 under, double slack)
    {
        LandingSurface? best = null;
        foreach (var s in surfaces)
            if (s.cell(under.x) is not null && s.y <= under.y + slack && (best is null || s.y > best.Value.y)) best = s;
        return best;
    }

    /// Removes `fraction` of the snow on one surface between two global x positions (the driven plough,
    /// the snowblower). Returns the area removed, square points.
    public float clearSurface(int id, double fromGlobalX, double toGlobalX, float fraction = 1)
    {
        if (!surfaceKeys.TryGetValue(id, out var key) || Pile(key) is not SnowPile pile) return 0;
        var found = surfaces.FindIndex(s => s.id == id);
        if (found < 0) return 0;
        var surface = surfaces[found];
        var lower = Math.Max(0, (int)((Math.Min(fromGlobalX, toGlobalX) - surface.minX) / surface.cellWidth));
        var upper = Math.Min(pile.heights.Count, (int)((Math.Max(fromGlobalX, toGlobalX) - surface.minX) / surface.cellWidth) + 1);
        if (lower >= upper) return 0;
        var taken = pile.take(R.halfOpen(lower, upper), fraction);
        if (taken > 0) needsPublish = true;
        return taken * (float)surface.cellWidth;
    }

    /// Removes every pile's snow (after the bury effect, or Clear).
    public void clearAll()
    {
        foreach (var entry in windowPiles.Values) entry.pile.clear();
        foreach (var pile in groundPiles.Values) pile.clear();
        Publish();
    }

    /// Melts every pile by `amount` points (rain).
    public void meltAll(float amount)
    {
        foreach (var entry in windowPiles.Values) entry.pile.remove(amount);
        foreach (var pile in groundPiles.Values) pile.remove(amount);
        needsPublish = true;
    }

    bool TouchesScreenTop(Rect frame) =>
        screens.Any(s => frame.midX >= s.minX && frame.midX <= s.maxX && frame.maxY >= s.maxY - 1);

    SnowPile? Pile(Key key) => key.kind switch
    {
        KeyKind.window => windowPiles.TryGetValue((uint)key.id, out var e) ? e.pile : null,
        KeyKind.ground => groundPiles.TryGetValue((int)key.id, out var p) ? p : null,
        _ => null,
    };

    void Publish()
    {
        var list = new List<PileDrawable>();
        foreach (var host in hosts)
        {
            if (Pile(host.key) is not SnowPile pile || !visible.TryGetValue(host.key, out var segments) || segments.Count == 0)
                continue;
            list.Add(new PileDrawable
            {
                originX = host.minX, baselineY = host.edgeY, cellWidth = pile.cellWidth,
                heights = pile.heights.ToList(), segments = segments,
                velocity = host.velocity, timestamp = snapshot.timestamp,
            });
        }
        drawables = list;
        version = unchecked(version + 1);
    }

    /// The render test: one screen with these windows, `seconds` of snowfall, then half the front window's
    /// snow knocked off and a moment of falling, so piles and clumps are all on screen.
    internal void TestScene(Rect screen, List<TrackedWindow> windows, double seconds)
    {
        screens = new() { screen };
        groundPiles.Clear();
        windowPiles.Clear();
        snapshot = new WindowSnapshot { windows = windows, timestamp = Clock.now };
        rebuild();
        for (double t = 0; t < seconds; t += tickInterval) Tick();
        if (windows.Count > 0) KnockOff(windows[0].id, 0.5f);
        var start = lastChunkStep;
        for (int frame = 1; frame <= 14; frame++) step(start + frame / 60.0);
    }

    /// For Copy Diagnostics.
    public string Describe() =>
        $"piles: {windowPiles.Count} windows, {groundPiles.Count} grounds at y {string.Join(", ", groundYs.Select(y => y.ToString("0")))}; " +
        $"clumps falling: {chunkSystem.chunks.Count}; deepest drift {groundPiles.Values.Select(p => p.heights.Count > 0 ? p.heights.Max() : 0).DefaultIfEmpty(0).Max():0.0} pt";
}
