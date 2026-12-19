// Twin of Sources/CozySaver/CozySaverView.swift
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CozyKit;
using Vortice.Direct3D;

namespace SkyDrift;

/// The screen saver: painted scenes, slowly panning and crossfading to the next every few minutes,
/// with the scene's season falling over it (snow and a growing drift in winter, petals in spring,
/// fireflies in summer, leaves in autumn). One of these draws each monitor (or the little preview).
///
/// Options (Screen Saver Settings > Settings…): which scenes (this season's, all of them, or one) and
/// how often they change. Kept in the saver's own file (%APPDATA%\SkyDrift\saver.json), as the Mac
/// keeps them in the saver's own ScreenSaverDefaults rather than the app's settings.
///
/// The Mac builds it from Core Animation layers; here every layer is a sprite drawn with the app's
/// sprite pipeline, and the snow is the app's own procedural snow (SnowRenderer) at the "Steady"
/// amount, where the Mac uses a CAEmitterLayer. Petals, leaves and fireflies are emitters as on the Mac
/// (SaverEmitter.cs). It draws into whatever render target the host (ScreenSaver.cs) has bound.
internal sealed class CozySaverView : IDisposable
{
    const double fadeSeconds = 5;
    /// The app's "Steady" amount (Tray.amounts, MenuPanel.swift).
    const double steadyIntensity = 0.45;

    /// Scene files (without .jpg) and their names in Options, in menu order.
    public static readonly (string file, string title)[] sceneTitles =
    [
        ("winter_village", "Snowy village"),
        ("winter_cabin", "Cabin under the northern lights"),
        ("winter_lake", "Frozen lake by moonlight"),
        ("winter_square", "Christmas tree in the square"),
        ("winter_valley", "Mountain valley at dusk"),
        ("winter_lanterns", "Lantern path in the forest"),
        ("spring_cottage", "Spring cottage and orchard"),
        ("spring_lake", "Blossom lake at dawn"),
        ("summer_meadow", "Summer meadow at dusk"),
        ("summer_beach", "Beach at sunset"),
        ("autumn_lane", "Autumn lane"),
        ("autumn_farm", "Farmhouse under a harvest moon"),
    ];

    public static readonly (int minutes, string title)[] minuteChoices =
    [
        (1, "Every minute"), (4, "Every 4 minutes"), (10, "Every 10 minutes"), (30, "Every 30 minutes"), (0, "Never"),
    ];

    /// The saver's options: `scene` is "season" (default), "all", or one scene's file name.
    internal sealed class Options
    {
        public string? scene { get; set; }
        public int? minutes { get; set; }

        const string file = "saver.json";
        public static Options load() => ServiceStore.Load<Options>(file) ?? new Options();
        public void save() => ServiceStore.Save(file, this);
    }

    /// One of the two scene layers that crossfade.
    sealed class SceneLayer
    {
        public Texture? image;
        public Ramp opacity = Ramp.constant(0);
        public double panStart, panDuration;
        public double direction = 1;
    }

    /// A Core Animation basic animation of one number: `from` to `to` over `duration` from `start`,
    /// then the model value `to` (or held there, with fillMode forwards).
    readonly record struct Ramp(double from, double to, double start, double duration)
    {
        public static Ramp constant(double value) => new(value, value, 0, 0);
        public double value(double now) =>
            duration <= 0 || now >= start + duration ? to : from + (to - from) * Math.Clamp((now - start) / duration, 0, 1);
        public bool finished(double now) => duration <= 0 || now >= start + duration;
    }

    sealed record Decoded(int width, int height, byte[] pixels);

    /// A scene being decoded off the UI thread, to fade in when it is ready.
    sealed class PendingScene
    {
        public required string id;
        public required int index;
        public required double fade;
        public volatile Decoded? result;
        public volatile bool done;
    }

    readonly Gpu gpu;
    public readonly bool isPreview;
    /// The view's size in points (y up, origin bottom left), and its pixels per point.
    readonly Double2 bounds;
    readonly double pixelsPerPoint;
    readonly SnowRenderer snow;
    readonly SpriteBatch under = new(), over = new();
    readonly DynamicBuffer<SpriteInstance> underBuffer, overBuffer;
    readonly SceneLayer[] sceneLayers = [new(), new()];
    int front;
    readonly List<SaverEmitterLayer> emitters = new();
    Texture? drift;
    double driftTotalHeight;
    bool driftHidden = true;
    double driftGrowStart;
    double? nextSceneAt;
    PendingScene? pending;

    /// The season falling now: the season of the scene on screen.
    Season season;
    List<string> sceneURLs = new();
    int sceneIndex;
    /// 0 means the scene never changes.
    int minutes = 4;

    public CozySaverView(Gpu gpu, Double2 size, double pixelsPerPoint, bool isPreview, ulong seed)
    {
        this.gpu = gpu;
        this.isPreview = isPreview;
        bounds = size;
        this.pixelsPerPoint = pixelsPerPoint;
        season = calendarSeason;
        snow = new SnowRenderer(gpu, size, seed) { screenFrame = new Rect(0, 0, size.x, size.y) };
        underBuffer = new DynamicBuffer<SpriteInstance>(gpu);
        overBuffer = new DynamicBuffer<SpriteInstance>(gpu);
        setUp(Clock.now);
    }

    static Season calendarSeason
    {
        get
        {
            var month = DateTime.Now.Month;
            var zone = TimeZoneInfo.TryConvertWindowsIdToIanaId(TimeZoneInfo.Local.Id, out var iana) ? iana : TimeZoneInfo.Local.Id;
            return Season.of(month, Season.guessSouthernHemisphere(zone));
        }
    }

    /// The scenes built into SkyDrift.exe (Assets/SaverScenes, embedded as Scenes/<file>.jpg).
    public static List<string> allScenes =>
        Assembly.GetExecutingAssembly().GetManifestResourceNames()
            .Select(n => n.Replace('\\', '/'))
            .Where(n => n.StartsWith("Scenes/", StringComparison.Ordinal) && n.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
            .Select(n => n["Scenes/".Length..^".jpg".Length])
            .ToList();

    static Season? seasonOf(string scene) => SeasonExtensions.from(new string(scene.TakeWhile(c => c != '_').ToArray()));

    static List<string> shuffled(IEnumerable<string> scenes)
    {
        var array = scenes.ToArray();
        Random.Shared.Shuffle(array);
        return array.ToList();
    }

    /// Reads the options and picks the scenes: "season" (default), "all", or one scene's file name.
    void loadOptions()
    {
        var options = Options.load();
        var choice = options.scene ?? "season";
        minutes = options.minutes ?? 4;
        var all = allScenes;
        var calendar = calendarSeason;
        switch (choice)
        {
            case "all":
                sceneURLs = shuffled(all);
                break;
            case "season":
                sceneURLs = shuffled(all.Where(s => seasonOf(s) == calendar));
                break;
            default:
                sceneURLs = all.Where(s => s == choice).ToList();
                if (sceneURLs.Count == 0) sceneURLs = shuffled(all.Where(s => seasonOf(s) == calendar));
                break;
        }
        sceneIndex = 0;
        season = (sceneURLs.Count > 0 ? seasonOf(sceneURLs[0]) : null) ?? calendar;
    }

    void setUp(double now)
    {
        loadOptions();
        Log.Write($"SkyDrift saver: starting (preview: {isPreview}, size: {bounds.x:0}x{bounds.y:0}, "
                  + $"season: {season.rawValue}, scenes: {sceneURLs.Count}, minutes: {minutes})");
        // Far to near.
        for (int depth = 0; depth < 3; depth++) emitters.Add(new SaverEmitterLayer());
        buildDrift();
        configureParticles(now);
        showScene(fade: 0, now);
        startSceneTimer(now);
    }

    // MARK: Drawing

    /// Advances to `now` and draws into the bound render target, whose viewport covers the view.
    public void Draw(double now)
    {
        step(now);
        var context = gpu.context;
        context.IASetPrimitiveTopology(PrimitiveTopology.TriangleStrip);
        context.IASetInputLayout(null);
        context.OMSetBlendState(gpu.premultipliedOver);
        context.RSSetState(gpu.noCull);

        // The night sky (seen only if no scene could be loaded), the two scenes, the shade and the drift.
        under.reset();
        var centre = new Float2((float)(bounds.x / 2), (float)(bounds.y / 2));
        var whole = new Float2((float)bounds.x, (float)bounds.y);
        // A scene fully in covers the sky and the scene behind it: skip them.
        var covered = sceneLayers[front].image is not null && sceneLayers[front].opacity.value(now) >= 1;
        if (!covered)
        {
            under.add(new SpriteInstance(centre, whole, SpriteInstance.Mode.texture), skyImage(gpu));
            appendScene(sceneLayers[1 - front], now);
        }
        // The scene fading in is drawn over the one fading out.
        appendScene(sceneLayers[front], now);
        under.add(new SpriteInstance(centre, whole, SpriteInstance.Mode.texture), shadeImage(gpu));
        if (!driftHidden && drift is { } driftImage)
        {
            // A drift with a soft, uneven top that grows over ten minutes.
            var grow = 0.15 + 0.85 * Math.Clamp((now - driftGrowStart) / 600, 0, 1);
            var height = (float)(driftTotalHeight * grow);
            under.add(new SpriteInstance(new Float2(centre.x, height / 2), new Float2(whole.x, height), SpriteInstance.Mode.texture),
                      driftImage);
        }
        drawBatch(under, underBuffer, now);

        snow.Draw(now);

        over.reset();
        foreach (var emitter in emitters) emitter.appendSprites(over, now);
        drawBatch(over, overBuffer, now);
    }

    void appendScene(SceneLayer layer, double now)
    {
        if (layer.image is not { } image) return;
        var alpha = layer.opacity.value(now);
        if (alpha <= 0) return;
        // contentsGravity .resizeAspectFill, then the pan: a slow push in, drifting to one side or the other.
        var p = layer.panDuration > 0 ? Math.Clamp((now - layer.panStart) / layer.panDuration, 0, 1) : 0;
        var scale = 1 + 0.08 * p;
        var dx = p * 1.08 * layer.direction * bounds.x * 0.025;
        var dy = p * 1.08 * bounds.y * 0.01;
        var fill = Math.Max(bounds.x / image.width, bounds.y / image.height) * scale;
        under.add(new SpriteInstance(new Float2((float)(bounds.x / 2 + dx), (float)(bounds.y / 2 + dy)),
                                     new Float2((float)(image.width * fill), (float)(image.height * fill)),
                                     SpriteInstance.Mode.texture, color: new Float4(1, 1, 1, (float)alpha)), image);
    }

    /// Draws everything in a batch, one call per run of sprites sharing a texture (as SnowRenderer does).
    void drawBatch(SpriteBatch batch, DynamicBuffer<SpriteInstance> buffer, double time)
    {
        if (batch.isEmpty) return;
        var view = buffer.Upload(batch.instances);
        var context = gpu.context;
        var uniforms = new SpriteUniforms(bounds.toFloat(), (float)(time % 3600), 1);
        context.UpdateSubresource(in uniforms, gpu.spriteUniforms);
        context.VSSetShader(gpu.spriteVertex);
        context.PSSetShader(gpu.spritePixel);
        context.VSSetConstantBuffers(0, new[] { gpu.spriteUniforms, gpu.spriteRun });
        context.PSSetConstantBuffers(0, new[] { gpu.spriteUniforms, gpu.spriteRun });
        context.VSSetShaderResource(0, view);
        context.PSSetSampler(0, gpu.linearSampler);
        var white = gpu.textures.white;
        foreach (var run in batch.runs)
        {
            var constants = new SpriteRunConstants((uint)run.start);
            context.UpdateSubresource(in constants, gpu.spriteRun);
            context.PSSetShaderResource(1, (run.texture ?? white).view);
            context.DrawInstanced(4, (uint)run.count, 0, 0);
        }
    }

    void step(double now)
    {
        // The scene timer.
        if (nextSceneAt is double due && now >= due)
        {
            nextSceneAt = due + minutes * 60;
            if (nextSceneAt <= now) nextSceneAt = now + minutes * 60;
            sceneIndex = (sceneIndex + 1) % sceneURLs.Count;
            showScene(fade: fadeSeconds, now);
        }
        if (pending is { done: true } ready)
        {
            pending = null;
            if (ready.result is { } image) present(image, ready.id, ready.index, ready.fade, now);
        }
        foreach (var emitter in emitters) emitter.step(now);
        // The scene that faded out is not needed until the next one is decoded into its layer.
        var behind = sceneLayers[1 - front];
        if (behind.image is not null && behind.opacity.finished(now) && behind.opacity.value(now) <= 0)
        {
            behind.image.Dispose();
            behind.image = null;
        }
    }

    // MARK: Scenes

    void startSceneTimer(double now)
    {
        nextSceneAt = null;
        if (sceneURLs.Count <= 1 || minutes <= 0) return;
        nextSceneAt = now + minutes * 60;
    }

    /// Fades the current scene in over the old one and starts its slow pan. If the scene belongs to
    /// another season (All seasons), what falls changes with it. The first scene is decoded at once, so
    /// it is there from the first frame; later ones are decoded on another thread and fade in when ready.
    void showScene(double fade, double now)
    {
        if (sceneURLs.Count == 0) return;
        var id = sceneURLs[sceneIndex];
        var index = sceneIndex;
        var longest = Math.Max(bounds.x, bounds.y) * pixelsPerPoint * 1.1;
        if (fade <= 0)
        {
            pending = null;
            if (loadScene(id, longest) is { } image) present(image, id, index, fade, now);
            return;
        }
        var job = new PendingScene { id = id, index = index, fade = fade };
        pending = job;
        var thread = new Thread(() =>
        {
            try { job.result = loadScene(id, longest); }
            finally
            {
                job.done = true;
                // The imaging objects made this thread a dispatcher; let it go with the thread.
                System.Windows.Threading.Dispatcher.FromThread(Thread.CurrentThread)?.InvokeShutdown();
            }
        }) { IsBackground = true, Name = "SkyDrift saver scene" };
        // WPF's imaging wants a single-threaded apartment.
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    void present(Decoded decoded, string id, int index, double fade, double now)
    {
        if (seasonOf(id) is { } sceneSeason && sceneSeason != season)
        {
            season = sceneSeason;
            configureParticles(now);
        }
        var incoming = sceneLayers[1 - front];
        var outgoing = sceneLayers[front];
        front = 1 - front;

        incoming.image?.Dispose();
        incoming.image = gpu.textures.Create(decoded.width, decoded.height, decoded.pixels, mipmaps: false, keep: false);
        incoming.opacity = fade > 0 ? new Ramp(0, 1, now, fade) : Ramp.constant(1);
        outgoing.opacity = fade > 0 ? new Ramp(1, 0, now, fade) : Ramp.constant(0);

        // A slow push in, drifting to one side or the other.
        incoming.direction = index % 2 == 0 ? 1 : -1;
        incoming.panStart = now;
        incoming.panDuration = minutes > 0 ? minutes * 60 + fadeSeconds * 2 : 900;
    }

    /// Decodes a scene no larger than the screen needs (small in the preview). Any thread.
    static Decoded? loadScene(string id, double longest)
    {
        try
        {
            if (longest <= 0) return null;
            using var stream = TextureLibrary.OpenResource($"Scenes/{id}.jpg");
            if (stream is null)
            {
                Log.Write($"SkyDrift saver: could not load {id}.jpg");
                return null;
            }
            int width, height;
            using (var headerStream = TextureLibrary.OpenResource($"Scenes/{id}.jpg")!)
            {
                var header = BitmapDecoder.Create(headerStream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
                (width, height) = (header.PixelWidth, header.PixelHeight);
            }
            var image = new BitmapImage();
            image.BeginInit();
            image.StreamSource = stream;
            image.CacheOption = BitmapCacheOption.OnLoad;
            // Direct3D 11 textures stop at 16384 pixels (8192 on older cards).
            var limit = (int)Math.Min(longest, 8192);
            if (width >= height && width > limit) image.DecodePixelWidth = limit;
            else if (height > width && height > limit) image.DecodePixelHeight = limit;
            image.EndInit();
            BitmapSource frame = image;
            if (frame.Format != PixelFormats.Pbgra32) frame = new FormatConvertedBitmap(frame, PixelFormats.Pbgra32, null, 0);
            int w = frame.PixelWidth, h = frame.PixelHeight;
            var pixels = new byte[w * h * 4];
            frame.CopyPixels(pixels, w * 4, 0);
            return new Decoded(w, h, pixels);
        }
        catch (Exception e)
        {
            Log.Write($"SkyDrift saver: could not load {id}.jpg ({e.Message})");
            return null;
        }
    }

    // MARK: Particles

    /// Sets up what falls for the current season, and the drift (winter only).
    void configureParticles(double now)
    {
        var scale = isPreview ? 0.35 : 1;
        // About the app's "Steady" amount: more on bigger screens.
        var area = bounds.x * bounds.y;
        var rate = area / (1440 * 900) * scale;
        var height = bounds.y;
        for (int depth = 0; depth < emitters.Count; depth++)
        {
            var emitter = emitters[depth];
            emitter.emitterCells = cells(depth, height, rate);
            if (season == Season.summer)
            {
                // Fireflies rise out of the lower half of the picture.
                emitter.emitterShape = SaverEmitterLayer.Shape.rectangle;
                emitter.emitterPosition = new Double2(bounds.x / 2, bounds.y * 0.28);
                emitter.emitterSize = new Double2(bounds.x, bounds.y * 0.5);
                emitter.restart(now - 8);
            }
            else
            {
                emitter.emitterShape = SaverEmitterLayer.Shape.line;
                emitter.emitterPosition = new Double2(bounds.x / 2, bounds.y + 40);
                emitter.emitterSize = new Double2(bounds.x * 1.3, 1);
                // Start part-way through so the screen is already full.
                emitter.restart(now - 30);
            }
        }
        // Winter's snow is the app's own snow. The field holds at least a quarter of the reference
        // screen's flakes, so a small view (the preview) asks for a smaller share of them.
        var areaScale = area / SnowPreset.referenceArea;
        snow.tuning.precipitation = season == Season.winter ? Precipitation.snow : Precipitation.none;
        snow.tuning.intensity = Math.Min(SnowPreset.maxIntensity, steadyIntensity * scale * areaScale / Math.Max(0.25, areaScale));
        driftHidden = season != Season.winter;
        // The drift grows again from low.
        driftGrowStart = now;
    }

    List<SaverEmitterCell> cells(int depth, double height, double rate)
    {
        switch (season)
        {
            case Season.winter:
                // Falls as the app's snow (SnowRenderer) rather than an emitter.
                return new();
            case Season.summer:
                return depth == 1 ? [fireflyCell(rate)] : new();
            case Season.spring:
            {
                if (depth == 1) return new();
                string[] names = ["petal_1", "petal_2", "petal_3", "petal_4", "blossom_1", "blossom_2", "blossom_3"];
                return names.Select(n => fallingCell(n, near: depth == 2, height, rate * 2.4 / names.Length,
                                                     size: n.StartsWith("petal", StringComparison.Ordinal) ? 16 : 22))
                            .OfType<SaverEmitterCell>().ToList();
            }
            default:
            {
                if (depth == 1) return new();
                var names = Enumerable.Range(1, 8).Select(i => $"leaf_{i}").ToArray();
                return names.Select(n => fallingCell(n, near: depth == 2, height, rate * 1.8 / names.Length, size: 30))
                            .OfType<SaverEmitterCell>().ToList();
            }
        }
    }

    /// A petal or leaf that tumbles down and drifts sideways. `size` is its near size in points.
    SaverEmitterCell? fallingCell(string name, bool near, double height, double rate, double size)
    {
        if (gpu.textures.texture(name) is not { } image) return null;
        var speed = near ? 55.0 : 32.0;
        var scale = size * (near ? 1 : 0.6) / Math.Max(Math.Max(image.width, image.height), 1);
        return new SaverEmitterCell
        {
            contents = image,
            birthRate = rate * (near ? 0.4 : 0.6),
            velocity = speed,
            velocityRange = speed * 0.35,
            emissionLongitude = -Math.PI / 2,
            emissionRange = 0.5,
            xAcceleration = near ? 9 : 5,
            yAcceleration = -3,
            lifetime = height / speed * 1.5 + 10,
            scale = scale,
            scaleRange = scale * 0.3,
            spin = 0.4,
            spinRange = 2.4,
            color = new Float4(1, 1, 1, near ? 1 : 0.75f),
        };
    }

    /// Fireflies: soft warm lights that wander up slowly and fade.
    SaverEmitterCell fireflyCell(double rate) => new()
    {
        contents = flakeImage(gpu),
        birthRate = 2.5 * rate,
        velocity = 9,
        velocityRange = 9,
        emissionRange = Math.PI * 2,
        yAcceleration = 1.5,
        lifetime = 7,
        lifetimeRange = 3,
        scale = 0.22,
        scaleRange = 0.08,
        color = new Float4(1, 0.93f, 0.45f, 0.95f),
        alphaRange = 0.4,
        alphaSpeed = -0.13,
    };

    // MARK: Pictures made in code

    static readonly Dictionary<string, Texture> made = new();
    static Gpu? madeFor;

    /// A picture computed pixel by pixel, once per GPU. `pixel(u, v)` gets the pixel's centre with the
    /// origin at the bottom left (0...1 each way) and returns straight (not premultiplied) colour.
    static Texture picture(Gpu gpu, string name, int width, int height, Func<double, double, (double r, double g, double b, double a)> pixel)
    {
        if (!ReferenceEquals(madeFor, gpu))
        {
            made.Clear();
            madeFor = gpu;
        }
        if (made.TryGetValue(name, out var cached)) return cached;
        var texture = gpu.textures.Create(width, height, pixels(width, height, pixel), mipmaps: true, keep: true);
        made[name] = texture;
        return texture;
    }

    /// Premultiplied BGRA, rows top to bottom.
    static byte[] pixels(int width, int height, Func<double, double, (double r, double g, double b, double a)> pixel)
    {
        var bytes = new byte[width * height * 4];
        for (int row = 0; row < height; row++)
        {
            var v = (height - 1 - row + 0.5) / height;
            for (int x = 0; x < width; x++)
            {
                var (r, g, b, a) = pixel((x + 0.5) / width, v);
                a = Math.Clamp(a, 0, 1);
                var i = (row * width + x) * 4;
                bytes[i] = (byte)Math.Round(Math.Clamp(b, 0, 1) * a * 255);
                bytes[i + 1] = (byte)Math.Round(Math.Clamp(g, 0, 1) * a * 255);
                bytes[i + 2] = (byte)Math.Round(Math.Clamp(r, 0, 1) * a * 255);
                bytes[i + 3] = (byte)Math.Round(a * 255);
            }
        }
        return bytes;
    }

    /// Shown only if no scene picture could be loaded: a deep blue night, darker at the top.
    static Texture skyImage(Gpu gpu) => picture(gpu, "saver.sky", 4, 256, (_, v) =>
        (0.10 + (0.02 - 0.10) * v, 0.15 + (0.04 - 0.15) * v, 0.27 + (0.10 - 0.27) * v, 1));

    /// A little darker at the top so pale flakes stand out against a bright sky.
    static Texture shadeImage(Gpu gpu) => picture(gpu, "saver.shade", 4, 256, (_, v) =>
        (0, 0, 0, v <= 0.45 ? 0 : 0.28 * (v - 0.45) / 0.55));

    /// A soft round flake, white fading to clear.
    static Texture flakeImage(Gpu gpu) => picture(gpu, "saver.flake", 32, 32, (u, v) =>
    {
        var d = Math.Sqrt((u - 0.5) * (u - 0.5) + (v - 0.5) * (v - 0.5)) * 2;
        var a = d >= 1 ? 0 : d <= 0.45 ? 1 - 0.4 * d / 0.45 : 0.6 * (1 - (d - 0.45) / 0.55);
        return (1, 1, 1, a);
    });

    /// The drift, filled, with its soft blue glow above the top (the Mac's layer shadow: radius 6,
    /// opacity 0.6), drawn once for this view's width in pixels.
    void buildDrift()
    {
        var width = bounds.x;
        var maxHeight = bounds.y * 0.08;
        const double margin = 18; // room for the glow above the highest bump
        driftTotalHeight = maxHeight + margin;
        var pixelWidth = Math.Max(1, (int)Math.Round(width * pixelsPerPoint));
        var pixelHeight = Math.Max(1, (int)Math.Ceiling(driftTotalHeight * pixelsPerPoint));
        var tops = driftTops(width, maxHeight, pixelWidth);
        const double sigma = 3; // points: a Gaussian blur for shadowRadius 6
        var fill = (r: 0.93, g: 0.95, b: 0.99);
        var glow = (r: 0.6, g: 0.7, b: 0.9);
        var bytes = new byte[pixelWidth * pixelHeight * 4];
        for (int row = 0; row < pixelHeight; row++)
        {
            var y = (pixelHeight - 1 - row + 0.5) / pixelHeight * driftTotalHeight;
            for (int x = 0; x < pixelWidth; x++)
            {
                var above = y - tops[x];
                var cover = Math.Clamp(0.5 - above * pixelsPerPoint, 0, 1);
                var shadow = above > 0 ? 0.6 * 0.5 * erfc(above / (sigma * Math.Sqrt(2))) : 0.6;
                var a = cover + shadow * (1 - cover);
                var r = fill.r * cover + glow.r * shadow * (1 - cover);
                var g = fill.g * cover + glow.g * shadow * (1 - cover);
                var b = fill.b * cover + glow.b * shadow * (1 - cover);
                var i = (row * pixelWidth + x) * 4;
                bytes[i] = (byte)Math.Round(Math.Clamp(b, 0, 1) * 255);
                bytes[i + 1] = (byte)Math.Round(Math.Clamp(g, 0, 1) * 255);
                bytes[i + 2] = (byte)Math.Round(Math.Clamp(r, 0, 1) * 255);
                bytes[i + 3] = (byte)Math.Round(Math.Clamp(a, 0, 1) * 255);
            }
        }
        drift?.Dispose();
        // Mipmaps: it is drawn squashed while it grows.
        drift = gpu.textures.Create(pixelWidth, pixelHeight, bytes, mipmaps: true, keep: false);
    }

    /// The top of the drift: gentle rolling bumps, flat at the bottom. The Mac's path joins a point
    /// every 12 points with straight lines; this is that line's height at each pixel column.
    static double[] driftTops(double width, double height, int columns)
    {
        var steps = Math.Max(8, (int)(width / 12));
        var points = new double[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            var x = width * i / steps;
            var t = x / Math.Max(width, 1);
            var bumps = 0.72 + 0.14 * Math.Sin(t * 9.1 + 0.6) + 0.09 * Math.Sin(t * 23.7 + 2.1) + 0.05 * Math.Sin(t * 51.3);
            points[i] = height * bumps;
        }
        var tops = new double[columns];
        for (int c = 0; c < columns; c++)
        {
            var f = (c + 0.5) / columns * steps;
            var i = Math.Min((int)f, steps - 1);
            tops[c] = points[i] + (points[i + 1] - points[i]) * (f - i);
        }
        return tops;
    }

    /// The complementary error function (Abramowitz and Stegun 7.1.26), for x ≥ 0.
    static double erfc(double x)
    {
        var t = 1 / (1 + 0.3275911 * x);
        var poly = t * (0.254829592 + t * (-0.284496736 + t * (1.421413741 + t * (-1.453152027 + t * 1.061405429))));
        return poly * Math.Exp(-x * x);
    }

    public void Dispose()
    {
        pending = null;
        foreach (var layer in sceneLayers)
        {
            layer.image?.Dispose();
            layer.image = null;
        }
        drift?.Dispose();
        drift = null;
        overBuffer.Dispose();
        underBuffer.Dispose();
        snow.Dispose();
    }
}
