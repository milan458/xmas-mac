// Twin of Sources/CozyApp/Toys/ToySystem.swift
using System.Text.Json;
using System.Text.Json.Nodes;
using CozyKit;

namespace SkyDrift;

internal enum ToyKind
{
    tree, gift, campfire,
}

internal static class ToyKindExtensions
{
    static readonly ToyKind[] cases = [ToyKind.tree, ToyKind.gift, ToyKind.campfire];

    extension(ToyKind)
    {
        public static IReadOnlyList<ToyKind> allCases => cases;
    }
}

/// One toy ready to draw, in global coordinates (points, y up).
internal struct ToyDrawable
{
    public ToyKind kind;
    /// Bottom centre of the picture.
    public Double2 @base;
    /// Width and height in points.
    public Double2 size;
    public double alpha;
    /// Velocity of the window it stands on, for dead reckoning between window polls.
    public Float2 velocity;
    public double timestamp;
    /// How far the tree leans (radians, positive to the right): rocked by its window, or knocked over.
    public double tilt;
    /// Felled by the yeti: the way it fell (1 to the right, -1 to the left), or 0 while it stands.
    public double felled;
    /// Being carried off by the raccoon (no shadow under it).
    public bool carried;
}

/// String lights along one window's top edge, in global coordinates.
internal struct LightsDrawable
{
    /// The window's top-left corner.
    public Double2 origin;
    public Float2 velocity;
    public double timestamp;
    public LightString lights;
    /// Parts hidden by windows in front are not drawn.
    public List<bool> bulbVisible;
    public List<bool> segmentVisible;
}

/// Where the toys keep what the Mac keeps in UserDefaults (the tree's place and the ornaments):
/// %APPDATA%\SkyDrift\toys.json, under the Mac's keys.
internal static class ToyStore
{
    static readonly string path =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SkyDrift", "toys.json");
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
            catch (Exception e) { Log.Write($"toys.json unreadable, starting fresh: {e.Message}"); }
            return values = new JsonObject();
        }
    }

    public static JsonNode? get(string key) => Values[key];

    public static void set(string key, JsonNode? value)
    {
        Values[key] = value;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, Values.ToJsonString());
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception e) { Log.Write($"toys.json not saved: {e.Message}"); }
    }

    public static void remove(string key) => set(key, null);
}

/// Places the finished pictures (docs/assets.md): the tree and gift stand on a window's top edge
/// (or on the ground if no window has room), the campfire on the ground of the main screen, where
/// it melts a hollow in the drift. Runs on the UI thread; renderers call `step(now)` (through
/// `ToyLayer`) and read `drawables`.
///
/// Windows: the Mac's ground is the bottom of each screen; here it is the top of the taskbar
/// (`settled.groundY`), so every place the Mac uses `screen.minY` as the ground asks `groundBaseline`.
/// There is no Dock (`settled.dockTop` is null), so the Dock cases below never apply: the campfire
/// sits on the ground, a tree pinned to the Dock on a Mac stands on the ground, and the plough stays on
/// the ground.
internal sealed class ToySystem
{
    internal struct Bulb
    {
        public Float2 position; // 0...1 across the tree picture, y up
        public float seed;
    }

    // Picture proportions (width / height), from the bundled files.
    public const double treeAspect = 498.0 / 720.0;
    public const double giftAspect = 264.0 / 256.0;
    public const double campfireAspect = 640.0 / 426.0;
    public const double flameAspect = 360.0 / 498.0;

    const double treeHeightOnWindow = 170.0;
    const double treeHeightOnGround = 230.0;
    const double giftHeightOnWindow = 50.0;
    const double giftHeightOnGround = 66.0;
    const double campfireWidth = 190.0;
    const double campfireWidthOnDock = 120.0;
    /// Points per second melted at the middle of the fire.
    const float meltRate = 6;
    /// How fast a snowball by the fire shrinks (points of radius a second, right beside it), and how
    /// far from the fire's edge the warmth reaches. A big snowman takes a couple of minutes.
    public const double ballMeltRate = 0.35;
    public const double ballMeltReach = 150.0;
    const double fadeDuration = 0.25;
    /// Room the menu bar takes at the top of a screen. Windows has no menu bar; kept as a margin.
    const double menuBarAllowance = 28.0;

    bool _showTree;
    public bool showTree { get => _showTree; set { if (value != _showTree) { _showTree = value; layout(); } } }
    double _treeScale = 1.0;
    /// The tree's size against the usual (the toolbar's slider).
    public double treeScale { get => _treeScale; set { if (value != _treeScale) { _treeScale = value; layout(); } } }
    bool _showGift;
    public bool showGift { get => _showGift; set { if (value != _showGift) { _showGift = value; layout(); } } }
    bool _campfireOnDock = true;
    /// The campfire sits at the right end of the Dock when the Dock is at the bottom (2.9). No Dock on Windows.
    public bool campfireOnDock { get => _campfireOnDock; set { if (value != _campfireOnDock) { _campfireOnDock = value; layout(); } } }
    bool _showCampfire;
    public bool showCampfire
    {
        get => _showCampfire;
        set
        {
            if (value == _showCampfire) return;
            _showCampfire = value;
            if (!value) flame?.pause();
            layout();
        }
    }

    bool _showLights;
    public bool showLights { get => _showLights; set { if (value != _showLights) { _showLights = value; layout(); } } }
    /// The lights run their show (chases and pulses on a beat) instead of twinkling.
    public bool lightShow { get; set; }
    bool _behindWindows;
    /// Lights hang in front of windows, so they are skipped while snow is drawn behind windows.
    public bool behindWindows { get => _behindWindows; set { if (value != _behindWindows) { _behindWindows = value; layout(); } } }

    bool _showSanta;
    /// Santa flies across now and then and drops a present.
    public bool showSanta
    {
        get => _showSanta;
        set
        {
            if (value == _showSanta) return;
            _showSanta = value;
            // The first flight comes soon after switching it on, so it is clear what it does.
            nextSleigh = value ? Clock.now + 4 : double.PositiveInfinity;
        }
    }

    /// Christmas Day: Santa comes round every minute or two instead of every few minutes.
    public bool frequentSanta { get; set; }

    /// Sends Santa across in a few seconds (Settings > Holidays preview).
    public void sendSantaSoon()
    {
        if (sleigh is null) nextSleigh = Clock.now + 2;
    }

    /// Where the campfire stands (global: its middle, on the edge under it), for the fox to nap by.
    public Double2? campfireSpot
    {
        get
        {
            if (!showCampfire || !placements.TryGetValue(ToyKind.campfire, out var fire) || !fire.visible) return null;
            if (!fire.onGround && settled.dockTop is DockEdge dock) return new Double2(fire.@base.x, dock.y);
            if (!screens.Any(s => s.minX <= fire.@base.x && fire.@base.x < s.maxX)) return null;
            // Windows: the ground is the taskbar's top, not the screen's bottom.
            return new Double2(fire.@base.x, groundBaseline(fire.@base.x));
        }
    }

    public bool isActive =>
        showTree || showGift || showCampfire || showLights || showSanta || !snowballs.isEmpty || plough is not null
        || heldWear is not null
        || sleigh is not null || presents.Count > 0 || !ornaments.isEmpty;

    /// Santa's sleigh crossing the top of the main screen, left to right.
    internal struct SleighRun
    {
        public double x; // centre, global
        public double y;
        public double dropX;
        public bool dropped;
        public double screenMaxX;
    }
    /// A present dropped by Santa: falls, lands on a window top or the drift, stays a while.
    internal struct Present
    {
        public Double2 position; // bottom centre, global
        public double fallSpeed;
        public uint? host;
        public double offsetX;
        public double? landedAt;
        public Float2 velocity;
        public float tilt;
    }
    public static readonly Double2 sleighSize = new(300, 300 * 403.0 / 960.0);
    public const double sleighSpeed = 240;
    public const double presentHeight = 30;
    public const double presentLife = 150;
    public SleighRun? sleigh { get; private set; }
    public List<Present> presents { get; private set; } = new();
    double nextSleigh = double.PositiveInfinity;
    double lastOptionBall;

    public SnowballSystem snowballs { get; private set; } = new();
    /// The ball a click would pick up now (the pointer is over it), and the one a carried ball
    /// would be put down on if let go now.
    public int? hoveredBall { get; private set; }
    public int? dropTarget { get; private set; }
    /// The overlays should catch clicks: the pointer is over a snowball, or carrying one.
    public bool catchesPointer { get; private set; }
    public Action<bool>? onCatchPointer { get; set; }
    /// A snowman has just been finished: its head's centre and radius.
    public Action<Double2, double>? onSnowmanBuilt { get; set; }
    /// When each standing snowman (bottom, middle and head ids) was finished, for its pop-in.
    Dictionary<(int, int, int), double> snowmenFinished = new();

    static (int, int, int) StackKey(IReadOnlyList<int> ids) => (ids[0], ids[1], ids[2]);

    /// The plough driving along the bottom of the main screen, clearing the drift.
    internal struct PloughRun
    {
        public double x; // centre, global
        public double baseY;
        public double direction; // 1 = to the right
        public double mound; // area of snow pushed, square points
        public double bladeX;
        /// The ground; `baseY` rises from it to the Dock's top while it drives along the Dock (Mac only).
        public double groundY;
        public double screenMaxX;
        public double screenMinX;
        /// Autumn: a gardener with a leaf blower walks along instead, blowing the fallen leaves away.
        public bool leafBlower;
    }
    public static readonly Double2 ploughSize = new(170, 170 * 259.0 / 480.0);
    public const double ploughSpeed = 170;
    /// The leaf blower picture (184 x 300) and where its nozzle is, as a fraction of the picture.
    public static readonly Double2 leafBlowerSize = new(118 * 184.0 / 300.0, 118);
    public static readonly Double2 leafBlowerNozzle = new(0.99, 0.325);
    public const double leafBlowerSpeed = 95;
    public PloughRun? plough { get; private set; }
    /// Set from the season: in autumn, "Plough" sends the leaf blower.
    public bool autumn { get; set; }
    /// The leaf blower's nozzle each frame (global point, direction): ExtrasSystem blows the leaves there
    /// (connect to `extras.blowLeaves(nozzle, direction)`).
    public Action<Double2, double>? onBlowLeaves { get; set; }
    /// Called when a plough run has left the screen.
    public Action? onPloughFinished { get; set; }
    Double2? lastPointer;
    Double2 pointerVelocity = Double2.zero;
    SplitMix64 rng = new(SwiftRandom.random(R.closed(0UL, ulong.MaxValue)));

    public List<LightsDrawable> lights { get; private set; } = new();
    Dictionary<uint, (double width, LightString lights)> lightCache = new();
    const int maxLitWindows = 8;

    public List<ToyDrawable> drawables { get; private set; } = new();
    public readonly List<Bulb> bulbs;

    readonly SettledSnow settled;
    WindowSnapshot snapshot = WindowSnapshot.empty;
    /// When the latest window positions were read (for dead reckoning of things riding on windows).
    public double snapshotTime => snapshot.timestamp;
    List<Rect> screens = new();
    uint? hostWindow;
    Dictionary<ToyKind, Placement> placements = new();
    readonly Dictionary<ToyKind, double> alphas = new();
    double lastStep;
    /// The tree on its window: rocked when the window moves, knocked over when it is shaken.
    TreeWobble treeWobble = new(height: treeHeightOnWindow);
    ShakeDetector treeShake = new();
    /// The host window's velocity at the last snapshot, and the change since the tree last stepped.
    Double2? treeHostVelocity;
    Double2 treeImpulse = Double2.zero;

    /// Where the user put the tree, or where it came down after a fall; null while it goes on the front
    /// window by itself. The Dock and the ground are kept between launches; a window only for now.
    internal abstract record TreePin
    {
        public sealed record Window(uint id, double offsetX) : TreePin;
        public sealed record Dock(double x) : TreePin;
        public sealed record Ground(double x) : TreePin;
    }
    TreePin? treePin = loadTreePin();
    const string treePinKey = "tree.place.v1";
    /// The window a thrown tree left (it falls past that window's face, not back onto it).
    uint? treeFlightExcludes;
    /// The user is holding the tree, by this point of its picture (0...1 across, y up).
    public bool heldTree { get; private set; }
    Double2 treeGrip = new(0.5, 0.5);
    /// The pointer is over the tree (and nothing in front of it), so a press picks it up.
    public bool hoveringTree { get; private set; }
    /// Windows in front of the tree's window: a press there is theirs.
    List<Rect> treeOccluders = new();
    /// The tree's height as drawn, easing to its place's height (it is taller on the ground).
    double? treeShownHeight;

    /// What a visitor is doing to the tree: the raccoon carrying it off, or the yeti having felled it.
    internal abstract record TreeVisit
    {
        public sealed record Carried(Double2 @base, double tilt) : TreeVisit;
        public sealed record Felled(double direction, double since) : TreeVisit;
    }
    public TreeVisit? treeVisit { get; private set; }
    /// Fading out after a visit, to come back standing in its place.
    bool treeRestoring;
    const double felledSeconds = 8.0;

    /// The ornaments put out from the box, on the tree or anywhere; saved between launches.
    public OrnamentBox ornaments { get; private set; } = loadOrnaments();
    const string ornamentsKey = "ornaments.v1";
    /// The ornament under the pointer, the one being carried, and where the pointer took hold of it.
    public int? hoveredOrnament { get; private set; }
    public int? heldOrnament { get; private set; }
    /// The decorations toolbar's frame: an ornament dropped on it is put away.
    public Rect? putAwayRect { get; set; }
    /// What the snowmen wear: Settings' choice for all, or what the user put on each from the toolbar.
    public SnowmanWardrobe wardrobe { get; private set; } = new();
    /// What Settings > Toys gives every snowman.
    public SnowmanWardrobe.Outfit snowmanDefaults
    {
        get => wardrobe.defaults;
        set => wardrobe.defaults = value;
    }
    /// Snowmen whose scarf the fox has run off with: not drawn, not taken.
    public HashSet<int> scarflessSnowmen = new();
    /// The piece the user is carrying (from the toolbar, or taken off a snowman), held this far from
    /// its middle; and the one under the pointer.
    public Wear? heldWear { get; private set; }
    Double2 wearGrip = Double2.zero;
    public bool hoveringWear { get; private set; }
    readonly Dictionary<Wear, double> wearAspects = new();

    /// The yeti took the gift: it is gone until the tree is set up again.
    bool giftStolen;
    Double2 ornamentGrip = Double2.zero;
    double lastTreeSpin = 0.0;
    double lastMelt;
    FlameVideo? flame;
    bool flameTried;

    struct Placement
    {
        public Double2 @base;
        public Double2 size;
        public bool visible;
        public Float2 velocity;
        /// On the ground: the base rides on the drift at this global x.
        public bool onGround;

        public Placement(Double2 @base, Double2 size, bool visible, Float2 velocity, bool onGround)
        {
            this.@base = @base;
            this.size = size;
            this.visible = visible;
            this.velocity = velocity;
            this.onGround = onGround;
        }
    }

    public ToySystem(SettledSnow settled)
    {
        this.settled = settled;
        bulbs = loadBulbs();
    }

    /// Any mouse button down anywhere (`NSEvent.pressedMouseButtons != 0`).
    static bool anyButtonDown =>
        (Native.GetAsyncKeyState(0x01) & 0x8000) != 0 || (Native.GetAsyncKeyState(0x02) & 0x8000) != 0 ||
        (Native.GetAsyncKeyState(0x04) & 0x8000) != 0;

    public void updateScreens()
    {
        screens = Screens.frames.ToList();
        layout();
    }

    public void update(WindowSnapshot snapshot)
    {
        this.snapshot = snapshot;
        if (!isActive) return;
        layout();
        watchTreeHost();
    }

    /// Reads the tree's window as of the new snapshot: its change of speed rocks the tree, a shake
    /// throws it off.
    void watchTreeHost()
    {
        TrackedWindow? found = null;
        if (showTree && placements.TryGetValue(ToyKind.tree, out var tree) && !tree.onGround && hostWindow is uint id)
            foreach (var w in snapshot.windows) if (w.id == id) { found = w; break; }
        if (found is not TrackedWindow window)
        {
            treeHostVelocity = null;
            treeImpulse = Double2.zero;
            treeShake = new ShakeDetector();
            return;
        }
        var velocity = window.velocity;
        if (treeHostVelocity is Double2 last) treeImpulse += velocity - last;
        treeHostVelocity = velocity;
        var dragging = Pointer.primaryDown;
        if (treeShake.observe(velocity, dragging, snapshot.timestamp) && treeVisit is null && treeWobble.canPickUp)
        {
            treeWobble.shaken(velocity, placements[ToyKind.tree].@base, Clock.now);
            // It falls past the front of its window to whatever is below.
            treeFlightExcludes = window.id;
        }
    }

    /// Rocks the tree, carries it in the user's hand, drops it onto whatever is below, and stands it
    /// where it came down.
    void stepTree(double dt, double now)
    {
        if (!showTree || !placements.TryGetValue(ToyKind.tree, out var tree))
        {
            treeVisit = null;
            treeRestoring = false;
            giftStolen = false;
            heldTree = false;
            hoveringTree = false;
            if (!treeWobble.isStanding) treeWobble.reset();
            return;
        }
        if (treeVisit is TreeVisit visit)
        {
            treeImpulse = Double2.zero;
            hoveringTree = false;
            if (visit is TreeVisit.Felled felled && now - felled.since > felledSeconds) treeRestoring = true;
            if (treeRestoring && alphas.GetValueOrDefault(ToyKind.tree) <= 0)
            {
                treeVisit = null;
                treeRestoring = false;
                treeWobble.reset();
                // A new present turns up with the tree.
                giftStolen = false;
            }
            return;
        }
        var pointer = Pointer.location;
        if (heldTree)
        {
            if (!Pointer.primaryDown)
            {
                releaseTree();
            }
            else
            {
                treeWobble.carry(heldTreeBase(pointer, treePose?.size ?? tree.size), pointerVelocity, dt);
            }
        }
        var acceleration = tree.onGround || hostWindow is null ? Double2.zero : treeImpulse / dt;
        treeImpulse = Double2.zero;
        var floorY = 0.0;
        TreePin? landing = null;
        if (treeWobble.state is TreeWobble.State.Flying flying)
        {
            var found = treeLanding(flying.position.x, flying.position.y, treeFlightExcludes);
            floorY = found.y;
            landing = found.pin;
        }
        if (treeWobble.step(dt: dt, acceleration: acceleration, floorY: floorY, now: now, bounds: treeBounds) is TreeWobble.Event.Landed
            && landing is not null)
        {
            pinTree(landing);
        }
        hoveringTree = !heldTree && !anyButtonDown && hoveredBall is null && hoveredOrnament is null
            && snowballs.heldID is null && heldOrnament is null && treeContains(pointer);
        setCatchesPointer(snowballs.heldID is not null || hoveredBall is not null);
    }

    /// The span of the screens, kept in by a tree in the air (null: no limit).
    ClosedRange<double>? treeBounds
    {
        get
        {
            if (screens.Count == 0) return null;
            double low = screens.Min(s => s.minX), high = screens.Max(s => s.maxX);
            if (!(high - low > 120)) return null;
            return R.closed(low + 40, high - 40);
        }
    }

    /// Stands the tree where it came down, from now on.
    void pinTree(TreePin pin)
    {
        Double2? before = placements.TryGetValue(ToyKind.tree, out var b) ? b.@base : null;
        treePin = pin;
        treeFlightExcludes = null;
        saveTreePin();
        layout();
        // The gift turns up beside it in its new place.
        if (before is Double2 old && placements.TryGetValue(ToyKind.tree, out var a) &&
            Math.Abs(old.x - a.@base.x) + Math.Abs(old.y - a.@base.y) > 30)
        {
            alphas[ToyKind.gift] = 0;
        }
    }

    static TreePin? loadTreePin()
    {
        try
        {
            if (ToyStore.get(treePinKey) is not JsonObject saved || saved["x"] is not JsonNode xNode) return null;
            var x = xNode.GetValue<double>();
            return (string?)saved["on"] switch
            {
                "dock" => new TreePin.Dock(x),
                "ground" => new TreePin.Ground(x),
                _ => null,
            };
        }
        catch (Exception) { return null; }
    }

    void saveTreePin()
    {
        switch (treePin)
        {
            case TreePin.Dock d: ToyStore.set(treePinKey, new JsonObject { ["on"] = "dock", ["x"] = d.x }); break;
            case TreePin.Ground g: ToyStore.set(treePinKey, new JsonObject { ["on"] = "ground", ["x"] = g.x }); break;
            default: ToyStore.remove(treePinKey); break;
        }
    }

    /// Where the base goes so that the point the user took hold of stays under the pointer.
    Double2 heldTreeBase(Double2 pointer, Double2 size)
    {
        var p = ToySprites.treePoint(treeGrip.toFloat(), pointer.toFloat(), size.toFloat(), (float)treeWobble.angle);
        return pointer + (pointer - p.toDouble());
    }

    /// True if `point` is on the tree as drawn (its branches or trunk) and no window in front has it.
    bool treeContains(Double2 point)
    {
        if (treeVisit is not null || !treeWobble.canPickUp || !(alphas.GetValueOrDefault(ToyKind.tree) > 0.9) ||
            treePose is not { } pose) return false;
        if (treeOccluders.Any(r => r.contains(point))) return false;
        var f = treePictureFraction(point, pose);
        if (!(f.y > 0.01 && f.y < 0.96)) return false;
        // Broad at the bottom, narrowing to the star.
        return Math.Abs(f.x - 0.5) < 0.07 + 0.4 * (1 - f.y);
    }

    /// Picks the tree up if `point` is on it.
    bool grabTree(Double2 at)
    {
        var point = at;
        if (!showTree || heldTree || !treeContains(point) || treePose is not { } pose ||
            !treeWobble.pickUp(pose.@base)) return false;
        treeGrip = treePictureFraction(point, pose);
        heldTree = true;
        hoveringTree = false;
        treeFlightExcludes = null;
        setCatchesPointer(true);
        return true;
    }

    /// Let go: it drops onto whatever is under it (or flies, if it was flung).
    void releaseTree()
    {
        if (!heldTree) return;
        heldTree = false;
        treeWobble.letGo(pointerVelocity);
        setCatchesPointer(snowballs.heldID is not null || hoveredBall is not null);
    }

    /// The current frame of the flame clip, if it is bundled and playing.
    public Texture? flameTexture(double hostTime, TextureLibrary textures)
    {
        if (!showCampfire) return null;
        if (flame is null && !flameTried)
        {
            flameTried = true;
            flame = FlameVideo.make(textures);
        }
        flame?.play();
        return flame?.texture(hostTime);
    }

    /// Eases fades, keeps ground toys on top of the drift and melts snow under the fire. Every
    /// screen's renderer calls this each frame; only the first call per frame does anything.
    public void step(double now)
    {
        var dt = now - lastStep;
        if (!(dt > 0.004)) return;
        lastStep = now;
        if (snowballs.isEmpty) setCatchesPointer(false);
        if (!isActive && drawables.Count == 0) return;

        if (showCampfire && placements.TryGetValue(ToyKind.campfire, out var fire) && fire.onGround && now - lastMelt > 0.2)
        {
            var meltDt = Math.Min(now - lastMelt, 0.5);
            lastMelt = now;
            settled.meltGround(atGlobalX: fire.@base.x, halfWidth: fire.size.x * 0.75, amount: meltRate * (float)meltDt);
        }

        // A snowman (or any snowball) near the fire slowly melts away, head first.
        if (showCampfire && placements.TryGetValue(ToyKind.campfire, out var warm) && warm.visible && !snowballs.isEmpty)
        {
            var middle = warm.@base + new Double2(0, warm.size.y * 0.35);
            snowballs.melt(near: middle, halfWidth: warm.size.x * 0.3, reach: ballMeltReach, rate: ballMeltRate, dt: Math.Min(dt, 0.1));
        }
        stepSnowballs(dt);
        stepPlough(Math.Min(dt, 0.1));
        stepSleigh(Math.Min(dt, 0.1), now);
        stepPresents(Math.Min(dt, 1.0 / 30), now);
        stepTree(Math.Min(dt, 0.1), now);
        stepWear(now);
        stepOrnaments(Math.Min(dt, 0.1));

        var output = new List<ToyDrawable>();
        foreach (var kind in ToyKind.allCases)
        {
            double target = placements.TryGetValue(kind, out var placed) && placed.visible ? 1 : 0;
            // In the air or in the user's hand, the tree is not hidden by the windows in front of its window.
            if (kind == ToyKind.tree)
            {
                if (treeWobble.isLoose) target = 1;
                if (treeRestoring) target = 0;
                if (treeVisit is TreeVisit.Carried) target = treeRestoring ? 0 : 1;
            }
            if (kind == ToyKind.gift && giftStolen) target = 0;
            var alpha = alphas.GetValueOrDefault(kind);
            var step = Math.Min(dt, 0.1) / fadeDuration;
            alpha = target > alpha ? Math.Min(target, alpha + step) : Math.Max(target, alpha - step);
            alphas[kind] = alpha;
            if (!(alpha > 0) || !placements.TryGetValue(kind, out var placement))
            {
                if (kind == ToyKind.tree) treeShownHeight = null;
                continue;
            }
            if (placement.onGround)
            {
                var height = settled.groundHeight(atGlobalX: placement.@base.x) ?? 0;
                // Stand in the drift, not on its crust.
                placement.@base.y = groundBaseline(placement.@base.x) + height * (kind == ToyKind.campfire ? 0.35 : 0.7);
            }
            double tilt = 0.0, felled = 0.0;
            var carried = false;
            if (kind == ToyKind.tree)
            {
                tilt = treeWobble.angle;
                // It grows or shrinks to the height of where it now stands.
                var height = treeShownHeight ?? placement.size.y;
                height += (placement.size.y - height) * Math.Min(1, Math.Min(dt, 0.1) * 5);
                treeShownHeight = height;
                placement.size = new Double2(height * treeAspect, height);
                if (treeWobble.loosePosition is Double2 position)
                {
                    placement.@base = position;
                    placement.velocity = Float2.zero;
                    carried = true;
                }
                switch (treeVisit)
                {
                    case TreeVisit.Carried c:
                        placement.@base = c.@base;
                        placement.velocity = Float2.zero;
                        tilt = c.tilt;
                        carried = true;
                        break;
                    case TreeVisit.Felled f:
                        felled = f.direction;
                        tilt = 0;
                        break;
                    case null:
                        break;
                }
            }
            output.Add(new ToyDrawable
            {
                kind = kind, @base = placement.@base, size = placement.size, alpha = alpha,
                velocity = placement.velocity, timestamp = snapshot.timestamp, tilt = tilt,
                felled = felled, carried = carried,
            });
        }
        drawables = output;
    }

    // MARK: Snowballs

    /// Drops a small snowball onto the front window (or the ground) for the pointer to roll.
    public void addSnowball()
    {
        double x, y;
        if (chooseHost(snapshot.windows, neededHeight: 40) is { } host)
        {
            var frame = host.window.frame;
            x = frame.minX + frame.width * SwiftRandom.random(R.closed(0.25, 0.45), ref rng);
            y = frame.maxY + 50;
        }
        else if (screens.Count > 0)
        {
            var screen = screens[0];
            x = screen.minX + screen.width * SwiftRandom.random(R.closed(0.3, 0.5), ref rng);
            y = groundBaseline(x) + 140;
        }
        else return;
        snowballs.add(at: new Double2(x, y), radius: 9, seed: SwiftRandom.random(R.halfOpen(0f, 1f), ref rng));
    }

    /// Three balls dropped in a stack on the ground: a snowman, `fraction` of the way across the main screen.
    /// With no fraction it goes where there is most room, away from the snowmen and balls already there.
    public void buildSnowman(double? atFraction = null)
    {
        if (screens.Count == 0) return;
        var screen = screens[0];
        double width = screen.width, minX = screen.minX;
        var taken = new List<double>();
        foreach (var ball in snowballs.balls)
        {
            var f = (ball.position.x - minX) / width;
            if (f >= 0 && f <= 1 && ball.support != Snowball.Support.held) taken.Add(f);
        }
        var x = minX + width * (atFraction ?? SnowmanSpot.fraction(taken, ref rng));
        var ground = groundBaseline(x) + (settled.groundHeight(atGlobalX: x) ?? 0);
        foreach (var (radius, lift) in new[] { (34.0, 60.0), (25.0, 170.0), (17.0, 270.0) })
        {
            snowballs.add(at: new Double2(x + SwiftRandom.random(R.closed(-2.0, 2.0), ref rng), ground + lift), radius: radius,
                          seed: SwiftRandom.random(R.halfOpen(0f, 1f), ref rng));
        }
    }

    // MARK: The fox's snowballs

    /// The balls the fox can play with: lying about or in the air, not carried and not part of a snowman.
    public List<Companion.Ball> looseSnowballs
    {
        get
        {
            var output = new List<Companion.Ball>();
            foreach (var ball in snowballs.balls)
            {
                if (!snowballs.isLoose(ball.id)) continue;
                int? surface = ball.support is Snowball.Support.Surface s ? s.id : null;
                output.Add(new Companion.Ball(ball.id, ball.position, ball.radius, surface, ball.velocity));
            }
            return output;
        }
    }

    /// A ball the fox has started with his nose (or one thrown to him from the Fox page).
    public int addSnowball(Double2 at, double radius) =>
        snowballs.add(at: at, radius: radius, seed: SwiftRandom.random(R.halfOpen(0f, 1f), ref rng));

    /// His paw hits a ball.
    public void batSnowball(int id, Double2 velocity) => snowballs.bat(id, velocity);

    /// On his back he holds a ball in his paws.
    public void cradleSnowball(int id, Double2 at) => snowballs.cradle(id, at);

    /// His nose pushes a ball along an edge.
    public void shoveSnowball(int id, double toX, double speed) => snowballs.shove(id, toX, speed);

    public void clearSnowballs()
    {
        snowballs.removeAll();
        snowmenFinished.Clear();
        hoveredBall = null;
        dropTarget = null;
        setCatchesPointer(false);
    }

    // MARK: Picking up snowballs

    /// A press on a snowball (the overlay only takes presses while the pointer is over one).
    /// Returns true if it picked one up.
    public bool grabSnowball(Double2 at)
    {
        var point = at;
        if (ornament(point) is int id && ornamentHook(id) is Double2 hook)
        {
            heldOrnament = id;
            hoveredOrnament = null;
            ornamentGrip = hook - point;
            setCatchesPointer(true);
            return true;
        }
        if (wornPiece(point) is { } piece)
        {
            wardrobe.take(piece.frame.wear.slot, from: piece.snowman);
            heldWear = piece.frame.wear;
            wearGrip = piece.frame.centre - point;
            hoveringWear = false;
            setCatchesPointer(true);
            return true;
        }
        if (snowballs.grab(point))
        {
            hoveredBall = null;
            setCatchesPointer(true);
            return true;
        }
        return grabTree(point);
    }

    /// The button came up: put the ball down, on the one under it if there is one, or throw it.
    public void releaseSnowball()
    {
        if (heldWear is not null)
        {
            releaseWear();
            return;
        }
        if (heldTree)
        {
            releaseTree();
            return;
        }
        if (heldOrnament is int id)
        {
            heldOrnament = null;
            var mouse = Pointer.location;
            if (putAwayRect is Rect rect && rect.contains(mouse))
            {
                ornaments.remove(id);
                saveOrnaments();
            }
            else if (ornaments.ornament(id) is Ornament o)
            {
                ornaments.drop(id, global: o.hook, treePoint: treeFraction(o.hook));
                saveOrnaments();
            }
            setCatchesPointer(false);
            return;
        }
        if (snowballs.heldID is null) return;
        snowballs.release();
        dropTarget = null;
    }

    /// How far a snowman's face, arms and clothes have popped in (0 to a little over 1, then 1).
    public float snowmanAppear(IReadOnlyList<int> ids, double now)
    {
        if (!snowmenFinished.TryGetValue(StackKey(ids), out var finished)) return 1;
        return SnowmanAppear.scale(age: now - finished);
    }

    void setCatchesPointer(bool catches)
    {
        catches = catches || hoveredOrnament is not null || heldOrnament is not null || hoveringTree || heldTree
            || hoveringWear || heldWear is not null;
        if (catches == catchesPointer) return;
        catchesPointer = catches;
        onCatchPointer?.Invoke(catches);
    }

    void stepSnowballs(double dt)
    {
        var pointer = Pointer.location;
        if (lastPointer is Double2 last && dt > 0)
        {
            var instant = (pointer - last) / Math.Min(dt, 0.1);
            pointerVelocity = pointerVelocity * 0.4 + instant * 0.6;
        }
        lastPointer = pointer;
        // Let go if the button came up where the overlay did not see it.
        if (snowballs.heldID is not null && !Pointer.primaryDown) releaseSnowball();
        rollWithOption(pointer);
        if (snowballs.isEmpty)
        {
            hoveredBall = null;
            dropTarget = null;
            setCatchesPointer(false);
            return;
        }
        var floorY = (screens.Count > 0 ? screens.Min(s => s.minY) : 0) - 40;
        var settled = this.settled;
        foreach (var shake in settled.takeShakes())
        {
            snowballs.knockOff(surface: shake.surface, windowVelocity: shake.velocity);
        }
        snowballs.step(Math.Min(dt, 1.0 / 30), settled.landingSurfaces,
                       surfaceTop: (s, c) => settled.snowHeight(s, c),
                       pointer: pointer, pointerVelocity: pointerVelocity, floorY: floorY,
                       collect: (s, from, to) => settled.collectSnow(s, from, to));
        // A ball that came off a window breaks where it lands, its snow settling there.
        foreach (var ball in snowballs.takeBroken())
        {
            settled.shatter(centre: ball.position, radius: ball.radius, push: new Double2(ball.velocity.x * 0.3, 20),
                            snow: Math.PI * ball.radius * ball.radius * 0.6);
        }
        settled.flushToyChanges();

        if (snowballs.heldID is int held)
        {
            hoveredBall = null;
            dropTarget = snowballs.dropTarget(held);
        }
        else
        {
            // With a button already down (dragging a window, selecting), the press began elsewhere.
            hoveredBall = !anyButtonDown ? snowballs.ball(pointer) : null;
            dropTarget = null;
        }
        setCatchesPointer(snowballs.heldID is not null || hoveredBall is not null);
        noteSnowmen();
    }

    /// Notices snowmen that have just been finished (by hand or by the Snowman button).
    void noteSnowmen()
    {
        var now = Clock.now;
        var standing = snowballs.snowmen;
        var finished = new Dictionary<(int, int, int), double>();
        foreach (var ids in standing)
        {
            var key = StackKey(ids);
            if (snowmenFinished.TryGetValue(key, out var when))
            {
                finished[key] = when;
                continue;
            }
            finished[key] = now;
            foreach (var head in snowballs.balls)
            {
                if (head.id != ids[2]) continue;
                onSnowmanBuilt?.Invoke(head.position, head.radius);
                break;
            }
        }
        snowmenFinished = finished;
    }

    // MARK: Plough

    /// Sends the plough along the bottom of the main screen from left to right.
    public void startPlough()
    {
        if (plough is not null || screens.Count == 0) return;
        var screen = screens[0];
        var half = (autumn ? leafBlowerSize.x : ploughSize.x) / 2;
        var x = screen.minX - half - 20;
        // Windows: along the top of the taskbar, the ground.
        var ground = settled.groundY(0);
        plough = new PloughRun
        {
            x = x, baseY = ground, direction = 1, bladeX = x + half, groundY = ground,
            screenMaxX = screen.maxX, screenMinX = screen.minX, leafBlower = autumn,
        };
    }

    /// Along the Dock the plough (or the gardener) goes up on top of it, rather than through the icons
    /// at the bottom of the screen (owner's recording, 19 Dec 2026). True while on the Dock. Windows has no
    /// Dock surface, so it always follows the ground.
    bool followFloor(ref PloughRun run, double half, double dt)
    {
        LandingSurface? dock = null;
        foreach (var s in settled.landingSurfaces) if (s.id == SettledSnow.dockSurfaceID) { dock = s; break; }
        var onDock = dock is LandingSurface d &&
                     run.x >= d.minX - half * 0.4 && run.x <= d.minX + d.cellCount * d.cellWidth + half * 0.4;
        var floor = onDock ? dock!.Value.y : run.groundY;
        var climb = 520 * dt;
        run.baseY = run.baseY < floor ? Math.Min(floor, run.baseY + climb) : Math.Max(floor, run.baseY - climb);
        return onDock;
    }

    void stepPlough(double dt)
    {
        if (plough is not PloughRun run) return;
        if (run.leafBlower)
        {
            var size = leafBlowerSize;
            followFloor(ref run, size.x / 2, dt);
            run.x += leafBlowerSpeed * run.direction * dt;
            var nozzle = new Double2(run.x + (leafBlowerNozzle.x - 0.5) * size.x * run.direction,
                                     run.baseY + leafBlowerNozzle.y * size.y);
            onBlowLeaves?.Invoke(nozzle, run.direction);
            if (run.x - size.x / 2 > run.screenMaxX + 40)
            {
                plough = null;
                onPloughFinished?.Invoke();
                return;
            }
            plough = run;
            return;
        }
        var half = ploughSize.x / 2;
        run.x += ploughSpeed * run.direction * dt;
        var blade = run.x + half * run.direction;
        // The mound sits ahead of the blade and clears the snow it is pushed over.
        var reach = blade + moundWidth(run.mound) * 0.6 * run.direction;
        if (followFloor(ref run, half, dt))
        {
            run.mound += settled.clearSurface(SettledSnow.dockSurfaceID, fromGlobalX: run.bladeX, toGlobalX: reach);
        }
        run.mound += settled.clearGround(fromGlobalX: run.bladeX, toGlobalX: reach);
        run.mound += ploughToys(run.bladeX, reach, run.direction);
        run.bladeX = reach;
        if (run.x - half > run.screenMaxX + moundWidth(run.mound) + 40)
        {
            plough = null;
            onPloughFinished?.Invoke();
            return;
        }
        plough = run;
    }

    /// Knocks a snowman down (hit three times in a snowball fight): its balls burst into snow, which
    /// settles on whatever it stood on.
    public void breakSnowman(int bottomID)
    {
        foreach (var ball in snowballs.breakStack(from: bottomID))
        {
            settled.shatter(centre: ball.position, radius: ball.radius, push: new Double2(0, 30),
                            snow: Math.PI * ball.radius * ball.radius * 0.6);
        }
        if (snowballs.isEmpty) setCatchesPointer(false);
    }

    /// Snowballs and snowmen on the ground break up in front of the blade and go into its mound;
    /// presents lying in the drift are swept away. Returns the snow added to the mound.
    double ploughToys(double fromX, double toX, double direction)
    {
        var added = 0.0;
        var taken = snowballs.plough(fromX: fromX, toX: toX, direction: direction, isGround: SettledSnow.isGround);
        foreach (var ball in taken)
        {
            settled.shatter(centre: ball.position, radius: ball.radius,
                            push: new Double2(direction * ploughSpeed * 0.8, 40));
            added += Math.PI * ball.radius * ball.radius * 0.5;
        }
        if (taken.Count > 0 && snowballs.isEmpty) setCatchesPointer(false);
        double low = Math.Min(fromX, toX), high = Math.Max(fromX, toX);
        presents.RemoveAll(present =>
        {
            if (!(present.host is null && present.landedAt is not null &&
                  present.position.x >= low - 20 && present.position.x <= high)) return false;
            settled.shatter(centre: new Double2(present.position.x, present.position.y + 8), radius: 10,
                            push: new Double2(direction * ploughSpeed * 0.8, 40));
            return true;
        });
        return added;
    }

    /// Holding Option (Alt on Windows) and sweeping the pointer through the drift starts a snowball there.
    void rollWithOption(Double2 pointer)
    {
        if (!Pointer.option) return;
        var now = Clock.now;
        if (!(now - lastOptionBall > 0.8)) return;
        if (!screens.Any(s => s.minX <= pointer.x && pointer.x < s.maxX)) return;
        if (settled.groundHeight(atGlobalX: pointer.x) is not double depth || !(depth > 8)) return;
        var ground = groundBaseline(pointer.x);
        if (!(pointer.y < ground + depth + 6)) return;
        if (snowballs.balls.Any(b => { var d = b.position - pointer; return (d.x * d.x + d.y * d.y) < 3600; })) return;
        lastOptionBall = now;
        snowballs.add(at: new Double2(pointer.x, ground + depth + 10), radius: 8,
                      seed: SwiftRandom.random(R.halfOpen(0f, 1f), ref rng));
    }

    // MARK: Santa

    void stepSleigh(double dt, double now)
    {
        if (sleigh is null && showSanta && now >= nextSleigh && screens.Count > 0)
        {
            var screen = screens[0];
            var size = sleighSize;
            double dropX;
            if (chooseHost(snapshot.windows, neededHeight: 40) is { } host)
            {
                var frame = host.window.frame;
                dropX = frame.minX + frame.width * SwiftRandom.random(R.closed(0.35, 0.75), ref rng);
            }
            else
            {
                dropX = screen.minX + screen.width * SwiftRandom.random(R.closed(0.3, 0.6), ref rng);
            }
            var y = screen.maxY - menuBarAllowance - size.y * 0.5 - screen.height * 0.08;
            sleigh = new SleighRun { x = screen.minX - size.x / 2 - 20, y = y, dropX = dropX, screenMaxX = screen.maxX };
        }
        if (sleigh is not SleighRun run) return;
        run.x += sleighSpeed * dt;
        // The presents are in the sack at the back of the sleigh.
        var sack = run.x - sleighSize.x * 0.36;
        if (!run.dropped && sack >= run.dropX)
        {
            run.dropped = true;
            if (presents.Count >= 3) presents.RemoveAt(0);
            presents.Add(new Present { position = new Double2(sack, run.y), tilt = SwiftRandom.random(R.closed(-0.25f, 0.25f), ref rng) });
        }
        if (run.x - sleighSize.x / 2 > run.screenMaxX + 20)
        {
            sleigh = null;
            nextSleigh = now + (frequentSanta ? SwiftRandom.random(R.closed(60.0, 120.0), ref rng)
                                              : SwiftRandom.random(R.closed(180.0, 360.0), ref rng));
            return;
        }
        sleigh = run;
    }

    /// A present let go at `position` (bottom centre, global): it falls and lands like Santa's from the sleigh.
    public void dropPresent(Double2 at)
    {
        if (presents.Count >= 3) presents.RemoveAt(0);
        presents.Add(new Present { position = at, tilt = SwiftRandom.random(R.closed(-0.15f, 0.15f), ref rng) });
    }

    void stepPresents(double dt, double now)
    {
        if (presents.Count == 0) return;
        var windows = snapshot.windows;
        TrackedWindow? find(uint id)
        {
            foreach (var w in windows) if (w.id == id) return w;
            return null;
        }
        var output = new List<Present>();
        foreach (var present in presents)
        {
            var p = present;
            if (p.landedAt is double landed && now - landed > presentLife + 2) continue;
            if (p.landedAt is not null)
            {
                // Ride on the window it landed on; fall again if that window goes or moves away.
                if (p.host is uint id)
                {
                    if (find(id) is TrackedWindow window && window.layer == 0 &&
                        window.frame.minX <= p.position.x && p.position.x <= window.frame.maxX)
                    {
                        p.position = new Double2(window.frame.minX + p.offsetX, window.frame.maxY - 1);
                        p.velocity = window.velocity.toFloat();
                        output.Add(p);
                        continue;
                    }
                    p.host = null;
                    p.landedAt = null;
                    p.velocity = Float2.zero;
                }
                else
                {
                    var depth = settled.groundHeight(atGlobalX: p.position.x) ?? 0;
                    p.position.y = groundBaseline(p.position.x) + depth * 0.6;
                    output.Add(p);
                    continue;
                }
            }
            p.fallSpeed = Math.Min(p.fallSpeed + 1100 * dt, 900);
            var next = p.position.y - p.fallSpeed * dt;
            var landing = landingSurface(p.position.x, p.position.y);
            if (next <= landing.y)
            {
                p.position.y = landing.y;
                p.fallSpeed = 0;
                p.landedAt = now;
                p.host = landing.host;
                if (landing.host is uint host && find(host) is TrackedWindow window)
                {
                    p.offsetX = p.position.x - window.frame.minX;
                }
            }
            else
            {
                p.position.y = next;
            }
            output.Add(p);
        }
        presents = output;
    }

    /// The highest edge below `y` at `x` that a present can land on: a window top that no window in
    /// front covers there, or the drift at the bottom of the screen (the top of the taskbar on Windows).
    (double y, uint? host) landingSurface(double x, double from, uint? excluding = null)
    {
        var y = from;
        var windows = snapshot.windows;
        var depth = settled.groundHeight(atGlobalX: x) ?? 0;
        (double y, uint? host) best = (groundBaseline(x) + depth * 0.6, null);
        for (int index = 0; index < windows.Count; index++)
        {
            var window = windows[index];
            if (window.layer != 0 || window.id == excluding) continue;
            var frame = window.frame;
            var top = frame.maxY - 1;
            if (!(frame.minX + 8 <= x && x <= frame.maxX - 8 && top <= y + 1 && top > best.y)) continue;
            var point = new Double2(x, top + 4);
            if (windows.Take(index).Any(w => w.frame.contains(point))) continue;
            best = (top, window.id);
        }
        return best;
    }

    /// How opaque a present is: fades in over its first moment and out at the end of its life.
    public float presentAlpha(Present present, double now)
    {
        if (present.landedAt is not double landedAt) return 1;
        var left = presentLife + 2 - (now - landedAt);
        return (float)Math.Min(1, Math.Max(0, left / 2));
    }

    public double moundWidth(double area) => Math.Min(170, 26 + Math.Sqrt(area) * 1.3);
    public double moundHeight(double area) => Math.Min(90, 6 + Math.Sqrt(area) * 0.75);

    // MARK: The tree's visitors

    /// The standing tree, for a visitor: its base (global), height and the window it is on.
    public (Double2 @base, double height, uint? host)? treeSpot
    {
        get
        {
            if (!showTree || !placements.TryGetValue(ToyKind.tree, out var tree) || !(tree.visible || tree.onGround) ||
                !treeWobble.isStanding || treeVisit is not null || treeRestoring || !(alphas.GetValueOrDefault(ToyKind.tree) > 0.9))
                return null;
            var @base = tree.@base;
            if (tree.onGround)
            {
                @base.y = groundBaseline(@base.x) + (settled.groundHeight(atGlobalX: @base.x) ?? 0) * 0.7;
            }
            return (@base, tree.size.y, tree.onGround ? null : hostWindow);
        }
    }

    /// The raccoon has the tree: it goes where he takes it, leaning `tilt`.
    public void carryTree(Double2 @base, double tilt)
    {
        if (!showTree) return;
        if (treeVisit is null) takeTreeFromUser();
        treeVisit = new TreeVisit.Carried(@base, tilt);
    }

    /// He dropped it: it fades and comes back standing in its place.
    public void returnTree()
    {
        if (treeVisit is null) return;
        treeRestoring = true;
    }

    /// The yeti's third swing: the tree comes down, falling `direction` (1 right, -1 left), and is set up
    /// again a few seconds later.
    public void fellTree(double direction)
    {
        if (!showTree) return;
        takeTreeFromUser();
        treeVisit = new TreeVisit.Felled(direction < 0 ? -1 : 1, Clock.now);
        // What hung on it falls off where it was and stays on the ground for hanging again.
        dropTreeOrnaments();
    }

    /// A visitor has the tree now: out of the user's hand, and standing in its place.
    void takeTreeFromUser()
    {
        if (heldTree)
        {
            heldTree = false;
            setCatchesPointer(snowballs.heldID is not null || hoveredBall is not null);
        }
        hoveringTree = false;
        if (!treeWobble.isStanding) treeWobble.reset();
    }

    /// An axe or a tug rocks the standing tree.
    public void knockTree(double spin) => treeWobble.nudge(spin);

    /// The top of whatever is under `x` at or below `y` (a window top or the drift), for a visitor's feet.
    public double floorTop(double x, double below) => landingSurface(x, below).y;

    /// A snowman dropped onto whatever is below (x, y): bottom, middle and head. Returns the bottom's id.
    public int buildSnowman(double atX, double above, double size = 0.8)
    {
        double x = atX, y = above;
        var bottom = 0;
        var parts = new[] { (34.0, 60.0), (25.0, 170.0), (17.0, 270.0) };
        for (int i = 0; i < parts.Length; i++)
        {
            var (radius, lift) = parts[i];
            var id = snowballs.add(at: new Double2(x + SwiftRandom.random(R.closed(-2.0, 2.0), ref rng), y + lift * size),
                                   radius: radius * size, seed: SwiftRandom.random(R.halfOpen(0f, 1f), ref rng));
            if (i == 0) bottom = id;
        }
        return bottom;
    }

    // MARK: Ornaments

    /// Hangs one of each on the tree, and turns the tree on if it is off.
    public void decorateTree()
    {
        ornaments.decorateTree(ref rng);
        saveOrnaments();
    }

    /// A new ornament from the toolbar, under the pointer: it follows the pointer until the button comes
    /// up, then hangs on the tree or stays where it was dropped.
    public void takeOrnament(Ornament.Kind kind, Double2 at)
    {
        var point = at;
        if (heldOrnament is not null) releaseSnowball();
        var pic = RaidArt.picture(kind.file);
        var size = pic.size * RaidArt.ornamentScale;
        // The pointer on its middle; the hook is the top of the loop (the star's foot).
        var grip = (pic.anchor - new Double2(0.5, 0.5)) * size;
        var id = ornaments.add(kind, at: point + grip);
        heldOrnament = id;
        hoveredOrnament = null;
        ornamentGrip = grip;
        setCatchesPointer(true);
        saveOrnaments();
    }

    // MARK: What snowmen wear

    /// A piece from the toolbar's Snowmen page, under the pointer: it follows the pointer until the
    /// button comes up, and goes on the snowman it is dropped on.
    public void takeWear(Wear wear, Double2 at)
    {
        if (heldWear is not null || heldOrnament is not null) releaseSnowball();
        heldWear = wear;
        wearGrip = Double2.zero;
        hoveringWear = false;
        setCatchesPointer(true);
    }

    /// Takes everything off every snowman (Settings' choice no longer applies to them).
    public void undressSnowmen() => wardrobe.undress(snowballs.snowmen.Select(s => s[0]).ToList());

    /// Every snowman back in what Settings > Toys picks.
    public void dressSnowmenAsSettings() => wardrobe.reset();

    /// Every piece the snowmen wear, as drawn now (scarves first, things in the hand last), and the
    /// piece being carried. Global points.
    public List<(int snowman, WearFrame frame)> wornPieces(double now)
    {
        var pieces = new List<(int snowman, WearFrame frame)>();
        var balls = snowballs.balls;
        if (balls.Count < 3) return pieces;
        var byID = new Dictionary<int, Snowball>();
        foreach (var ball in balls) byID[ball.id] = ball;
        WearSlot[] order = [WearSlot.neck, WearSlot.chest, WearSlot.face, WearSlot.head, WearSlot.hand];
        foreach (var ids in snowballs.snowmen)
        {
            if (!byID.TryGetValue(ids[1], out var middle) || !byID.TryGetValue(ids[2], out var head)) continue;
            var outfit = wardrobe.outfit(of: ids[0]);
            if (outfit.Count == 0) continue;
            var appear = (double)snowmanAppear(ids, now);
            if (!(appear > 0.02)) continue;
            foreach (var slot in order)
            {
                if (outfit[slot] is not Wear wear) continue;
                if (wear.isScarf && scarflessSnowmen.Contains(ids[0])) continue;
                pieces.Add((ids[0], wear.frame((head.position, head.radius), (middle.position, middle.radius),
                                               aspect(wear), appear)));
            }
        }
        return pieces;
    }

    /// The carried piece as drawn at the pointer, the size it has on a middling snowman.
    public WearFrame? heldWearFrame
    {
        get
        {
            if (heldWear is not Wear wear) return null;
            var pointer = Pointer.location;
            var frame = wear.frame((pointer, 19), (pointer, 27), aspect(wear));
            return frame with { centre = pointer + wearGrip };
        }
    }

    double aspect(Wear wear)
    {
        if (wearAspects.TryGetValue(wear, out var known)) return known;
        var size = pictureSize(wear.file) ?? (1, 1);
        var aspect = size.width / Math.Max(1, size.height);
        wearAspects[wear] = aspect;
        return aspect;
    }

    /// A bundled picture's size in pixels, read from its PNG header (`ToyPicture.image(_:)?.size` on the Mac).
    static (double width, double height)? pictureSize(string name)
    {
        try
        {
            using var stream = TextureLibrary.OpenResource($"Toys/{name}.png");
            if (stream is null) return null;
            Span<byte> header = stackalloc byte[24];
            stream.ReadExactly(header);
            // PNG signature (8), IHDR length and type (8), then width and height, big-endian.
            int width = header[16] << 24 | header[17] << 16 | header[18] << 8 | header[19];
            int height = header[20] << 24 | header[21] << 16 | header[22] << 8 | header[23];
            return width > 0 && height > 0 ? (width, height) : null;
        }
        catch (Exception) { return null; }
    }

    /// The worn piece under a point, front-most (drawn last) first.
    (int snowman, WearFrame frame)? wornPiece(Double2 at)
    {
        var pieces = wornPieces(Clock.now);
        for (int i = pieces.Count - 1; i >= 0; i--)
            if (pieces[i].frame.contains(at)) return pieces[i];
        return null;
    }

    /// The standing snowman a piece dropped at `point` goes on: the nearest whose balls (or the space
    /// just above his head, for a hat) are under it.
    int? snowman(Double2 near)
    {
        var point = near;
        var byID = new Dictionary<int, Snowball>();
        foreach (var ball in snowballs.balls) byID[ball.id] = ball;
        (int id, double score)? best = null;
        foreach (var ids in snowballs.snowmen)
        {
            if (!byID.TryGetValue(ids[0], out var bottom) || !byID.TryGetValue(ids[1], out var middle) ||
                !byID.TryGetValue(ids[2], out var head)) continue;
            var hand = middle.position + Wear.hand * middle.radius;
            (Double2 centre, double radius)[] reach =
            [
                (head.position + new Double2(0, head.radius * 0.6), head.radius * 1.9),
                (middle.position, middle.radius * 1.15),
                (bottom.position, bottom.radius * 1.1),
                (hand, middle.radius * 1.2),
            ];
            foreach (var (centre, radius) in reach)
            {
                var d = point - centre;
                var score = Math.Sqrt(d.x * d.x + d.y * d.y) / radius;
                if (score <= 1 && score < (best?.score ?? double.PositiveInfinity)) best = (ids[0], score);
            }
        }
        return best?.id;
    }

    void releaseWear()
    {
        if (heldWear is not Wear wear || heldWearFrame is not WearFrame frame) return;
        heldWear = null;
        // Judged by where the piece is, not the pointer: a hat carried by its brim goes on the head under it.
        if ((snowman(frame.centre) ?? snowman(frame.centre - wearGrip)) is int id)
        {
            wardrobe.put(wear, on: id);
        }
        setCatchesPointer(snowballs.heldID is not null || hoveredBall is not null);
    }

    void stepWear(double now)
    {
        if (heldWear is not null && !Pointer.primaryDown) releaseWear();
        // Outfits go with the snowman's bottom ball; one kept apart for a moment keeps his.
        if (wardrobe.outfits.Count > 0) wardrobe.keep(snowballs.balls.Select(b => b.id).ToHashSet());
        if (heldWear is null && snowballs.heldID is null && heldOrnament is null && !heldTree && !anyButtonDown &&
            !snowballs.isEmpty)
        {
            hoveringWear = wornPiece(Pointer.location) is not null;
        }
        else
        {
            hoveringWear = false;
        }
        setCatchesPointer(snowballs.heldID is not null || hoveredBall is not null);
    }

    // MARK: The yeti's loot

    /// Something the yeti can carry off: an ornament (its id), the gift by the tree, or one of Santa's presents.
    internal abstract record Loot
    {
        public sealed record OrnamentLoot(int ornamentID) : Loot;
        public sealed record Gift : Loot;
        public sealed record PresentLoot(int index) : Loot;

        public static readonly Loot gift = new Gift();

        /// As one Int for `YetiRaid`: ornaments keep their ids (from 1), the gift is 0, presents below 0.
        public int id => this switch
        {
            OrnamentLoot o => o.ornamentID,
            Gift => 0,
            PresentLoot p => -1 - p.index,
            _ => 0,
        };

        public static Loot from(int id) =>
            id > 0 ? new OrnamentLoot(id) : id == 0 ? gift : new PresentLoot(-1 - id);
    }

    /// What is lying on the floor at `floorY` within `reach` of `x`, for the yeti to take.
    public List<(int id, double x)> loot(double near, double floorY, double reach)
    {
        var x = near;
        var found = new List<(int id, double x)>();
        foreach (var o in ornaments.ornaments)
        {
            if (o.onTree || o.id == heldOrnament) continue;
            var lift = o.hook.y - floorY;
            if (Math.Abs(o.hook.x - x) < reach && lift > -12 && lift < 70) found.Add((new Loot.OrnamentLoot(o.id).id, o.hook.x));
        }
        if (showGift && !giftStolen && placements.TryGetValue(ToyKind.gift, out var gift) && alphas.GetValueOrDefault(ToyKind.gift) > 0.5 &&
            Math.Abs(gift.@base.x - x) < reach && Math.Abs(gift.@base.y - floorY) < 40)
        {
            found.Add((Loot.gift.id, gift.@base.x));
        }
        for (int i = 0; i < presents.Count; i++)
        {
            var present = presents[i];
            if (present.landedAt is null) continue;
            if (Math.Abs(present.position.x - x) < reach && Math.Abs(present.position.y - floorY) < 40)
            {
                found.Add((new Loot.PresentLoot(i).id, present.position.x));
            }
        }
        return found;
    }

    /// The yeti picked it up: it leaves the desktop. Returns the picture to draw in his arms and its
    /// height in points.
    public (string picture, double height)? takeLoot(int id)
    {
        switch (Loot.from(id))
        {
            case Loot.OrnamentLoot loot:
            {
                if (ornaments.ornament(loot.ornamentID) is not Ornament o) return null;
                ornaments.remove(loot.ornamentID);
                if (hoveredOrnament == loot.ornamentID) hoveredOrnament = null;
                saveOrnaments();
                return (o.kind.file, RaidArt.picture(o.kind.file).size.y * RaidArt.ornamentScale);
            }
            case Loot.Gift:
            {
                if (!placements.TryGetValue(ToyKind.gift, out var gift)) return null;
                giftStolen = true;
                return ("gift", gift.size.y);
            }
            case Loot.PresentLoot p:
            {
                if (p.index < 0 || p.index >= presents.Count) return null;
                presents.RemoveAt(p.index);
                return ("gift", presentHeight);
            }
        }
        return null;
    }

    public void clearOrnaments()
    {
        ornaments.removeAll();
        heldOrnament = null;
        hoveredOrnament = null;
        saveOrnaments();
        setCatchesPointer(snowballs.heldID is not null || hoveredBall is not null);
    }

    static OrnamentBox loadOrnaments()
    {
        try
        {
            if (ToyStore.get(ornamentsKey) is JsonNode node && node.GetValue<string>() is string text &&
                OrnamentBox.decode(Convert.FromBase64String(text)) is OrnamentBox box)
                return box;
        }
        catch (Exception) { }
        return new OrnamentBox();
    }

    /// UserDefaults keeps the encoded box as Data; here it is the same bytes in Base64.
    void saveOrnaments() => ToyStore.set(ornamentsKey, JsonValue.Create(Convert.ToBase64String(ornaments.encoded)));

    /// Points per picture pixel for an ornament: bigger on a bigger tree.
    public double ornamentScale(Ornament ornament)
    {
        double? height = treePose?.size.y ?? (placements.TryGetValue(ToyKind.tree, out var tree) ? tree.size.y : null);
        if (!ornament.onTree || height is not double h) return RaidArt.ornamentScale;
        return RaidArt.ornamentScale * h / treeHeightOnWindow;
    }

    /// The tree as drawn now, without its sway: base, size and lean, or null if it is not out standing
    /// or lying (felled, it shows no ornaments).
    public (Double2 @base, Double2 size, double tilt)? treePose
    {
        get
        {
            foreach (var tree in drawables)
            {
                if (tree.kind != ToyKind.tree) continue;
                if (tree.felled != 0) return null;
                return (tree.@base, tree.size, tree.tilt);
            }
            return null;
        }
    }

    /// Where an ornament's hook is now (global).
    public Double2? ornamentHook(int id)
    {
        if (ornaments.ornament(id) is not Ornament o) return null;
        if (!o.onTree) return o.hook;
        if (treePose is not { } pose) return null;
        var p = ToySprites.treePoint(o.hook.toFloat(), pose.@base.toFloat(), pose.size.toFloat(), (float)pose.tilt);
        return p.toDouble();
    }

    /// A global point as a point of the standing tree's picture, if the tree is out and upright.
    Double2? treeFraction(Double2 of)
    {
        if (treePose is not { } pose || !(Math.Abs(pose.tilt) < 0.4) || treeVisit is not null || treeWobble.isLoose) return null;
        return treePictureFraction(of, pose);
    }

    /// A global point as a point of the tree's picture as drawn in `pose` (0...1 across, y up from the base).
    Double2 treePictureFraction(Double2 of, (Double2 @base, Double2 size, double tilt) pose)
    {
        var point = of;
        // Undo the lean about the base's edge (the same transform as ToySprites.treePoint).
        var tilt = pose.tilt;
        var pivot = new Double2(pose.@base.x + Math.Max(-1, Math.Min(1, tilt / 0.3)) * pose.size.x * 0.45, pose.@base.y);
        var d = point - pivot;
        double c = Math.Cos(tilt), s = Math.Sin(tilt);
        var p = pivot + new Double2(d.x * c - d.y * s, d.x * s + d.y * c);
        return new Double2((p.x - pose.@base.x) / pose.size.x + 0.5, (p.y - pose.@base.y) / pose.size.y);
    }

    /// The ornament under a point, front-most first.
    int? ornament(Double2 at)
    {
        var point = at;
        var list = ornaments.ornaments;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var o = list[i];
            if (ornamentHook(o.id) is not Double2 hook) continue;
            var pic = RaidArt.picture(o.kind.file);
            var scale = ornamentScale(o);
            var size = pic.size * scale;
            var origin = hook - pic.anchor * size;
            // The body, not the thread above it.
            var rect = new Rect(origin.x - 4, origin.y - 4, size.x + 8, size.y * (o.isTopper ? 1 : 0.72) + 8);
            if (rect.contains(point)) return o.id;
        }
        return null;
    }

    /// Ornaments on a felled tree fall to the ground under where they hung.
    void dropTreeOrnaments()
    {
        foreach (var o in ornaments.ornaments.ToList())
        {
            if (!o.onTree) continue;
            if (ornamentHook(o.id) is not Double2 hook) continue;
            var y = landingSurface(hook.x, hook.y).y;
            var pic = RaidArt.picture(o.kind.file);
            ornaments.drop(o.id, global: new Double2(hook.x, y + pic.size.y * pic.anchor.y * RaidArt.ornamentScale - 2), treePoint: null);
        }
        saveOrnaments();
    }

    void stepOrnaments(double dt)
    {
        if (ornaments.isEmpty)
        {
            hoveredOrnament = null;
            return;
        }
        var pointer = Pointer.location;
        if (heldOrnament is int id)
        {
            if (!Pointer.primaryDown)
            {
                releaseSnowball();
            }
            else
            {
                ornaments.carry(id, to: pointer + ornamentGrip, velocity: pointerVelocity);
            }
        }
        else if (snowballs.heldID is null)
        {
            hoveredOrnament = !anyButtonDown ? ornament(pointer) : null;
        }
        var spin = treeWobble.spin;
        ornaments.step(dt, treePush: -(spin - lastTreeSpin) * 0.9);
        lastTreeSpin = spin;
        setCatchesPointer(snowballs.heldID is not null || hoveredBall is not null);
    }

    // MARK: Layout

    void layout()
    {
        var placements = new Dictionary<ToyKind, Placement>();
        var windows = snapshot.windows;

        treeOccluders = new List<Rect>();
        // The window the tree stood on by itself has gone (closed, minimised): it falls from there too.
        if (showTree && treePin is null && hostWindow is uint old && !windows.Any(w => w.id == old))
        {
            treePin = new TreePin.Window(old, 0);
        }
        if (showTree || showGift)
        {
            var stand = treeStand(windows);
            (TrackedWindow window, int index)? host;
            switch (stand)
            {
                case TreeStand.Window w: host = (windows[w.index], w.index); break;
                case null:
                    var neededHeight = showTree ? treeHeightOnWindow * treeScale : giftHeightOnWindow;
                    host = chooseHost(windows, neededHeight);
                    break;
                default: host = null; break;
            }
            if (host?.window.id != hostWindow)
            {
                // On another window now: standing, it stands up straight there.
                if (treeWobble.isStanding) treeWobble.reset();
                treeHostVelocity = null;
                treeImpulse = Double2.zero;
            }
            hostWindow = host?.window.id;
            var giftOnWindow = new Double2(giftHeightOnWindow * giftAspect, giftHeightOnWindow);
            if (host is { } h)
            {
                var frame = h.window.frame;
                var velocity = h.window.velocity.toFloat();
                var occluders = windows.Take(h.index).Select(w => w.frame).ToList();
                var baseY = frame.maxY - 1;
                var treeHeight = treeHeightOnWindow * treeScale;
                var treeSize = new Double2(treeHeight * treeAspect, treeHeight);
                var treeX = frame.minX + Math.Max(treeSize.x * 0.6 + 20, frame.width * 0.16);
                if (stand is TreeStand.Window sw) treeX = sw.x;
                if (showTree)
                {
                    var @base = new Double2(treeX, baseY);
                    placements[ToyKind.tree] = new Placement(@base, treeSize, !isCovered(@base, treeSize, occluders),
                                                             velocity, onGround: false);
                    treeOccluders = occluders;
                }
                if (showGift)
                {
                    var giftX = showTree ? treeX + treeSize.x * 0.42 + giftOnWindow.x * 0.35 : treeX;
                    var @base = new Double2(giftX, baseY);
                    placements[ToyKind.gift] = new Placement(@base, giftOnWindow, !isCovered(@base, giftOnWindow, occluders),
                                                             velocity, onGround: false);
                }
            }
            else if (stand is TreeStand.Dock dock)
            {
                var treeHeight = treeHeightOnWindow * treeScale;
                var treeSize = new Double2(treeHeight * treeAspect, treeHeight);
                placements[ToyKind.tree] = new Placement(new Double2(dock.x, dock.y), treeSize, true, Float2.zero, onGround: false);
                if (showGift)
                {
                    placements[ToyKind.gift] = new Placement(new Double2(dock.x + treeSize.x * 0.42 + giftOnWindow.x * 0.35, dock.y),
                                                             giftOnWindow, true, Float2.zero, onGround: false);
                }
            }
            else if (groundScreen(stand) is Rect screen)
            {
                var treeHeight = treeHeightOnGround * treeScale;
                var treeSize = new Double2(treeHeight * treeAspect, treeHeight);
                var giftSize = new Double2(giftHeightOnGround * giftAspect, giftHeightOnGround);
                var treeX = screen.minX + Math.Max(treeSize.x * 0.6 + 24, screen.width * 0.1);
                if (stand is TreeStand.Ground g) treeX = g.x;
                if (showTree)
                {
                    placements[ToyKind.tree] = new Placement(new Double2(treeX, groundBaseline(treeX)), treeSize,
                                                             true, Float2.zero, onGround: true);
                }
                if (showGift)
                {
                    var giftX = showTree ? treeX + treeSize.x * 0.42 + giftSize.x * 0.35 : treeX;
                    placements[ToyKind.gift] = new Placement(new Double2(giftX, groundBaseline(giftX)), giftSize,
                                                             true, Float2.zero, onGround: true);
                }
            }
        }
        else
        {
            hostWindow = null;
        }

        if (showCampfire && campfireOnDock && settled.dockTop is DockEdge dockTop && dockTop.width > 100)
        {
            var width = campfireWidthOnDock;
            var size = new Double2(width, width / campfireAspect);
            // Inside the Dock's right end, on its top edge, clear of the rounded corner.
            var x = dockTop.minX + dockTop.width - width * 0.5 - 18;
            placements[ToyKind.campfire] = new Placement(new Double2(x, dockTop.y - size.y * 0.12), size,
                                                         true, Float2.zero, onGround: false);
        }
        else if (showCampfire && screens.Count > 0)
        {
            var screen = screens[0];
            var size = new Double2(campfireWidth, campfireWidth / campfireAspect);
            var x = screen.minX + screen.width * 0.8;
            placements[ToyKind.campfire] = new Placement(new Double2(x, groundBaseline(x)), size,
                                                         true, Float2.zero, onGround: true);
        }
        this.placements = placements;
        layoutLights(windows);
    }

    void layoutLights(List<TrackedWindow> windows)
    {
        if (!(showLights && !behindWindows))
        {
            lights = new List<LightsDrawable>();
            lightCache.Clear();
            return;
        }
        var output = new List<LightsDrawable>();
        var cache = new Dictionary<uint, (double width, LightString lights)>();
        for (int index = 0; index < windows.Count; index++)
        {
            var window = windows[index];
            if (window.layer != 0) continue;
            if (!(output.Count < maxLitWindows)) break;
            var frame = window.frame;
            if (!(frame.width >= 200 && frame.height >= 80)) continue;
            var onScreen = screens.FindIndex(s => s.minX <= frame.midX && frame.midX < s.maxX);
            if (onScreen < 0) continue;
            var screen = screens[onScreen];
            if (!(frame.maxY < screen.maxY - 2 && frame.maxY > screen.minY + 40)) continue;
            LightString @string;
            if (lightCache.TryGetValue(window.id, out var cached) && cached.width == frame.width)
            {
                @string = cached.lights;
            }
            else
            {
                @string = LightString.make(width: (float)frame.width, seed: unchecked((ulong)window.id * 0x51_7CC1UL));
            }
            cache[window.id] = (frame.width, @string);
            var origin = new Double2(frame.minX, frame.maxY);
            var front = windows.Take(index).Select(w => w.frame).ToList();
            bool visible(Float2 p)
            {
                var point = new Double2(origin.x + p.x, origin.y + p.y);
                return !front.Any(r => r.contains(point));
            }
            var bulbVisible = @string.bulbs.Select(b => visible(b.position)).ToList();
            var wire = @string.wire;
            var segmentVisible = new List<bool>();
            for (int i = 1; i < wire.Count; i++) segmentVisible.Add(visible((wire[i - 1] + wire[i]) / 2));
            output.Add(new LightsDrawable
            {
                origin = origin, velocity = window.velocity.toFloat(), timestamp = snapshot.timestamp, lights = @string,
                bulbVisible = bulbVisible, segmentVisible = segmentVisible,
            });
        }
        lightCache = cache;
        lights = output;
    }

    /// Where the tree stands when the user put it somewhere (or it fell there).
    abstract record TreeStand
    {
        public sealed record Window(int index, double x) : TreeStand;
        public sealed record Dock(double x, double y) : TreeStand;
        public sealed record Ground(Rect screen, double x) : TreeStand;
    }

    /// The tree's place from its pin, or null to put it on the front window by itself. A window that went
    /// away (or has no room above it now) drops the tree from where it stood.
    TreeStand? treeStand(List<TrackedWindow> windows)
    {
        if (!showTree || treePin is not TreePin pin) return null;
        switch (pin)
        {
            case TreePin.Window w:
            {
                var index = windows.FindIndex(x => x.id == w.id);
                if (index >= 0 && canHoldTree(windows[index]))
                {
                    var frame = windows[index].frame;
                    return new TreeStand.Window(index, frame.minX + Math.Min(Math.Max(w.offsetX, 14), Math.Max(14, frame.width - 14)));
                }
                if (placements.TryGetValue(ToyKind.tree, out var old) && treeVisit is null && !treeRestoring && !heldTree &&
                    alphas.GetValueOrDefault(ToyKind.tree) > 0.5)
                {
                    treeWobble.drop(from: old.@base);
                    treeFlightExcludes = w.id;
                }
                treePin = null;
                return null;
            }
            case TreePin.Dock d:
                if (settled.dockTop is DockEdge dock && dock.minX + 12 <= d.x && d.x <= dock.minX + dock.width - 12)
                {
                    return new TreeStand.Dock(d.x, dock.y);
                }
                return groundStand(d.x);
            case TreePin.Ground g:
                return groundStand(g.x);
        }
        return null;
    }

    TreeStand? groundStand(double x)
    {
        var index = screens.FindIndex(s => s.minX <= x && x < s.maxX);
        if (index < 0) return null;
        var screen = screens[index];
        return new TreeStand.Ground(screen, Math.Min(Math.Max(x, screen.minX + 40), screen.maxX - 40));
    }

    Rect? groundScreen(TreeStand? stand)
    {
        if (stand is TreeStand.Ground g) return g.screen;
        return screens.Count > 0 ? screens[0] : null;
    }

    /// A window the tree can stand on: an ordinary window, on a screen, with some room above it.
    bool canHoldTree(TrackedWindow window)
    {
        if (!(window.layer == 0 && window.frame.width >= 120 && window.frame.height >= 60)) return false;
        var index = screens.FindIndex(s => s.minX <= window.frame.midX && window.frame.midX < s.maxX);
        if (index < 0) return false;
        var screen = screens[index];
        return window.frame.maxY + 40 <= screen.maxY && window.frame.maxY > screen.minY + 40;
    }

    /// What a falling tree at `x` comes down on, below `y`: a window top it can stand on that no window in
    /// front covers there, the Dock, or the drift.
    (double y, TreePin pin) treeLanding(double x, double from, uint? excluding)
    {
        var y = from;
        var windows = snapshot.windows;
        var depth = settled.groundHeight(atGlobalX: x) ?? 0;
        (double y, TreePin pin) best = (groundBaseline(x) + depth * 0.7, new TreePin.Ground(x));
        if (settled.dockTop is DockEdge dock && dock.minX + 12 <= x && x <= dock.minX + dock.width - 12 &&
            dock.y <= y + 1 && dock.y > best.y)
        {
            best = (dock.y, new TreePin.Dock(x));
        }
        for (int index = 0; index < windows.Count; index++)
        {
            var window = windows[index];
            if (window.id == excluding || !canHoldTree(window)) continue;
            var frame = window.frame;
            var top = frame.maxY - 1;
            if (!(frame.minX + 8 <= x && x <= frame.maxX - 8 && top <= y + 1 && top > best.y)) continue;
            var point = new Double2(x, top + 4);
            if (windows.Take(index).Any(w => w.frame.contains(point))) continue;
            best = (top, new TreePin.Window(window.id, x - frame.minX));
        }
        return best;
    }

    /// The window the tree and gift stand on: the one they are on already if it is still usable,
    /// otherwise the frontmost window with room above it.
    (TrackedWindow window, int index)? chooseHost(List<TrackedWindow> windows, double neededHeight)
    {
        bool usable(TrackedWindow window)
        {
            if (!(window.layer == 0 && window.frame.width >= 360 && window.frame.height >= 160)) return false;
            var index = screens.FindIndex(s => s.minX <= window.frame.midX && window.frame.midX < s.maxX);
            if (index < 0) return false;
            var screen = screens[index];
            return window.frame.maxY + neededHeight + menuBarAllowance <= screen.maxY
                && window.frame.maxY > screen.minY + 60;
        }
        if (hostWindow is uint id)
        {
            var current = windows.FindIndex(w => w.id == id);
            if (current >= 0 && usable(windows[current])) return (windows[current], current);
        }
        var first = windows.FindIndex(usable);
        if (first < 0) return null;
        return (windows[first], first);
    }

    /// True if a window in front hides most of the toy (it would otherwise float over that window).
    static bool isCovered(Double2 @base, Double2 size, List<Rect> by)
    {
        var rect = new Rect(@base.x - size.x / 2, @base.y, size.x, size.y).insetBy(size.x * 0.2, size.y * 0.15);
        return by.Any(r => r.intersects(rect));
    }

    /// The ground under `x`: the bottom of its screen on the Mac; on Windows the top of that screen's
    /// taskbar (`SettledSnow.groundY`), where the drift lies. Off every screen, the main screen's.
    double groundBaseline(double atX)
    {
        var x = atX;
        var index = screens.FindIndex(s => s.minX <= x && x < s.maxX);
        if (index < 0) index = 0;
        if (screens.Count == 0) return 0;
        return settled.groundY(index);
    }

    static List<Bulb> loadBulbs()
    {
        var output = new List<Bulb>();
        try
        {
            using var stream = TextureLibrary.OpenResource("Toys/tree_bulbs.json");
            if (stream is null) return output;
            var entries = JsonSerializer.Deserialize<List<Dictionary<string, double>>>(stream);
            if (entries is null) return output;
            var rng = new SplitMix64(0xB01B);
            foreach (var entry in entries)
            {
                if (!entry.TryGetValue("x", out var x) || !entry.TryGetValue("y", out var y)) continue;
                output.Add(new Bulb { position = new Float2((float)x, (float)y), seed = SwiftRandom.random(R.halfOpen(0f, 1f), ref rng) });
            }
        }
        catch (Exception) { }
        return output;
    }
}
