// Twin of Sources/CozyApp/Overlay/WeatherLayers.swift
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using CozyKit;

namespace SkyDrift;

/// Fog, lightning and the "days to Christmas" marker over one screen (docs/CHANGE_PLAN.md, 2.9 and 2.10).
/// On the Mac these are Core Animation layers over the snow view: the fog banks are soft radial
/// gradients drifting on animations the window server runs, the flash is one layer's opacity animated
/// for 0.6 seconds, and the marker is a text layer. Windows has no layers, so each is a sprite drawn
/// over the snow every frame, from a texture drawn once, moved by the same animations (same durations,
/// same curves) worked out here from the clock.
///
/// One per screen. Register it in that screen renderer's `overLayers`, after the `EffectsLayer`: the
/// Mac's layers sit over everything the Metal view draws.
internal sealed class WeatherLayers : ISpriteLayer
{
    /// Where the drift lies, so the marker stands at its height above the ground (the top of the
    /// taskbar on Windows; the bottom of the screen on the Mac). Null: the bottom of the screen.
    readonly SettledSnow? settled;

    /// One fog bank: the layer's model opacity, its fade animation, and its drift animation.
    sealed class FogLayer
    {
        public int index;
        public FogBank bank;
        /// The opacity the layer settles at (`layer.opacity`).
        public double opacity;
        /// The fade in progress (`CABasicAnimation` on opacity, 4 seconds, linear): from, start.
        public double? fadeFrom;
        public double fadeStart;
        /// When the drift animation was added, or null with no drift (Reduce Motion).
        public double? driftStart;
    }

    List<FogLayer> fogLayers = new();
    bool fogOn = false;
    bool drifting = false;
    /// The flash animation's start, while it runs.
    double? flashStart;
    /// The marker's text ("❄︎ 8 days to Christmas"), size in points, and the scale its texture is drawn at.
    string? marker;
    double markerWidth;
    double markerHeight;
    double markerScale = 1;

    const double fogFadeDuration = 4;
    const double markerFontSize = 11;
    static readonly Typeface markerFont = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    public WeatherLayers(SettledSnow? settled = null)
    {
        this.settled = settled;
    }

    /// Fog on or off (it fades over a few seconds); `drift` false under Reduce Motion.
    public void setFog(bool on, bool drift)
    {
        var now = Clock.now;
        if (on && (fogLayers.Count == 0 || drift != drifting)) buildFog(drift, now);
        if (on == fogOn) return;
        fogOn = on;
        foreach (var layer in fogLayers)
        {
            var target = on ? layer.bank.opacity : 0;
            layer.fadeFrom = presentationOpacity(layer, now);
            layer.fadeStart = now;
            layer.opacity = target;
        }
    }

    /// One lightning flash. Never under Reduce Motion (the caller checks).
    public void flash()
    {
        flashStart = Clock.now;
    }

    /// "8 days to Christmas", at the height the drift may reach today, near the left of the screen
    /// (docs/CHANGE_PLAN.md, 2.10). null takes it away. `scale` is pixels per point (`Screens.scale`),
    /// for sharp text.
    public void setDriftMarker(string? text, double height, double scale)
    {
        if (text is null)
        {
            marker = null;
            return;
        }
        var label = "❄︎ " + text;
        marker = label;
        markerScale = scale > 0 ? scale : 1;
        var width = MakeText(label, markerScale).WidthIncludingTrailingWhitespace + 18;
        markerWidth = Math.Ceiling(width);
        markerHeight = height;
    }

    void buildFog(bool drift, double now)
    {
        fogLayers = new();
        drifting = drift;
        for (int index = 0; index < FogBank.banks.Count; index++)
        {
            var bank = FogBank.banks[index];
            fogLayers.Add(new FogLayer
            {
                index = index,
                bank = bank,
                opacity = fogOn ? bank.opacity : 0,
                driftStart = drift ? now : null,
            });
        }
    }

    /// The opacity on screen now: the fade animation's value while it runs, else the model value.
    static double presentationOpacity(FogLayer layer, double now)
    {
        if (layer.fadeFrom is not double from) return layer.opacity;
        var t = (now - layer.fadeStart) / fogFadeDuration;
        if (t >= 1)
        {
            layer.fadeFrom = null;
            return layer.opacity;
        }
        return from + (layer.opacity - from) * Math.Max(0, t);
    }

    public void step(double now) { }

    public void appendSprites(SpriteBatch sprites, Rect screen, double now, TextureLibrary textures)
    {
        double width = screen.width, height = screen.height;

        // Fog banks: a soft white ellipse each, fading to nothing at its edges.
        if (fogLayers.Count > 0 && textures.texture("_fogBank", 256, 256, DrawFogBank) is Texture fog)
        {
            foreach (var layer in fogLayers)
            {
                var opacity = presentationOpacity(layer, now);
                if (!(opacity > 0)) continue;
                var bank = layer.bank;
                var w = width * (1.6 + 0.2 * layer.index);
                var h = height * bank.thickness;
                var x = width / 2;
                if (layer.driftStart is double start)
                {
                    var reach = width * bank.drift / 2;
                    // Banks start at different points of their swing.
                    var sign = layer.index % 2 == 0 ? 1.0 : -1.0;
                    var from = width / 2 - reach * sign;
                    var to = width / 2 + reach * sign;
                    x = from + (to - from) * DriftProgress(now - start, bank.period / 2);
                }
                sprites.add(new SpriteInstance(new Float2((float)x, (float)(height * bank.height)), new Float2((float)w, (float)h),
                                               SpriteInstance.Mode.texture, color: new Float4(1, 1, 1, (float)opacity)), fog);
            }
        }

        // The marker, below the flash.
        if (marker is { } label)
        {
            var pixelWidth = (int)Math.Ceiling(markerWidth * markerScale);
            var pixelHeight = (int)Math.Ceiling(16 * markerScale);
            var name = $"_driftMarker|{label}|{markerScale:0.###}";
            var scale = markerScale;
            var boxWidth = markerWidth;
            if (textures.texture(name, pixelWidth, pixelHeight, (context, _) => DrawMarker(context, label, boxWidth, scale)) is Texture texture)
            {
                var ground = (settled?.groundY(screen.midX) ?? screen.minY) - screen.minY;
                var centre = new Float2((float)(28 + markerWidth / 2), (float)(ground + markerHeight + 12));
                sprites.add(new SpriteInstance(centre, new Float2((float)markerWidth, 16), SpriteInstance.Mode.texture), texture);
            }
        }

        // The flash: the whole screen white, its opacity through the keyframes.
        if (flashStart is double flashAt)
        {
            var t = (now - flashAt) / Thunder.flashDuration;
            if (t >= 1 || t < 0)
            {
                flashStart = null;
            }
            else
            {
                var a = (float)FlashOpacity(t);
                if (a > 0)
                {
                    sprites.add(new SpriteInstance(new Float2((float)(width / 2), (float)(height / 2)), new Float2((float)width, (float)height),
                                                   SpriteInstance.Mode.texture, color: new Float4(1, 1, 1, a)));
                }
            }
        }
    }

    /// `CAKeyframeAnimation` with linear calculation: straight lines between the key values.
    static double FlashOpacity(double t)
    {
        var times = Thunder.flashKeyTimes;
        var values = Thunder.flashOpacity;
        for (int i = 1; i < times.Count; i++)
        {
            if (t > times[i]) continue;
            var span = times[i] - times[i - 1];
            var f = span > 0 ? (t - times[i - 1]) / span : 1;
            return values[i - 1] + (values[i] - values[i - 1]) * f;
        }
        return values[^1];
    }

    /// Progress 0...1 of an animation of `duration` that autoreverses and repeats forever with
    /// `easeInEaseOut` timing, `elapsed` seconds after it was added.
    static double DriftProgress(double elapsed, double duration)
    {
        if (!(duration > 0)) return 0;
        var cycles = Math.Max(0, elapsed) / duration;
        var n = Math.Floor(cycles);
        var f = cycles - n;
        // Every other pass runs backwards.
        if ((long)n % 2 == 1) f = 1 - f;
        return EaseInEaseOut(f);
    }

    /// `CAMediaTimingFunction(name: .easeInEaseOut)`: the cubic Bézier (0.42, 0), (0.58, 1).
    static double EaseInEaseOut(double x)
    {
        const double p1x = 0.42, p1y = 0, p2x = 0.58, p2y = 1;
        static double Bezier(double t, double a, double b) =>
            3 * (1 - t) * (1 - t) * t * a + 3 * (1 - t) * t * t * b + t * t * t;
        if (x <= 0) return 0;
        if (x >= 1) return 1;
        // Solve x(t) = x by bisection (x(t) rises steadily), then read y(t).
        double lo = 0, hi = 1, t = x;
        for (int i = 0; i < 40; i++)
        {
            t = (lo + hi) / 2;
            if (Bezier(t, p1x, p2x) < x) lo = t; else hi = t;
        }
        return Bezier(t, p1y, p2y);
    }

    /// The fog bank's texture: `CAGradientLayer` of type radial from the centre to the edges, white
    /// at full, 0.45 and no opacity at 0, 0.45 and 1.
    static void DrawFogBank(DrawingContext context, System.Windows.Rect bounds)
    {
        var brush = new RadialGradientBrush
        {
            Center = new Point(0.5, 0.5),
            GradientOrigin = new Point(0.5, 0.5),
            RadiusX = 0.5,
            RadiusY = 0.5,
            SpreadMethod = GradientSpreadMethod.Pad,
        };
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(255, 255, 255, 255), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Round(0.45 * 255), 255, 255, 255), 0.45));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
        brush.Freeze();
        context.DrawRectangle(brush, null, bounds);
    }

    static FormattedText MakeText(string text, double scale) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, markerFont, markerFontSize, Brushes.White, scale);

    /// The marker's texture: white 11-point semibold text on a dark capsule (radius 8, 16 points high),
    /// `width` points wide, drawn at `scale` pixels per point.
    static void DrawMarker(DrawingContext context, string label, double width, double scale)
    {
        context.PushTransform(new ScaleTransform(scale, scale));
        var background = new SolidColorBrush(Color.FromArgb((byte)Math.Round(0.28 * 255), 0, 0, 0));
        background.Freeze();
        context.DrawRoundedRectangle(background, null, new System.Windows.Rect(0, 0, width, 16), 8, 8);
        var text = MakeText(label, scale);
        text.TextAlignment = TextAlignment.Left;
        var x = (width - text.WidthIncludingTrailingWhitespace) / 2;
        // Centred in the 16 points; the context is y up, so flip the text back about its top edge.
        var top = 16 - Math.Max(0, (16 - text.Height) / 2);
        context.PushTransform(new MatrixTransform(1, 0, 0, -1, 0, top));
        context.DrawText(text, new Point(x, 0));
        context.Pop();
        context.Pop();
    }
}
