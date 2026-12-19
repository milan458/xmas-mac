// Twin of Sources/CozyApp/Toys/ProceduralArt.swift
using System.Windows;
using System.Windows.Media;
using WRect = System.Windows.Rect;

namespace SkyDrift;

/// Small pieces of art drawn with WPF (Core Graphics on the Mac) until finished pictures replace them
/// (docs/assets.md lists what to make). Drawn white or neutral where the app tints them. The drawing
/// context is flipped like Core Graphics (origin bottom left, y up), so the coordinates are the Mac's.
internal static class ProceduralArt
{
    /// A glass bulb hanging from a dark socket, neutral white so it can be tinted. 64 x 96 px.
    public static Texture? bulb(TextureLibrary library) =>
        library.texture("_bulb", 64, 96, (context, _) =>
        {
            // Glass: round at the bottom, narrowing to the neck.
            var glass = Path(g =>
            {
                g.BeginFigure(P(24, 70), isFilled: true, isClosed: true);
                g.BezierTo(P(20, 58), P(8, 46), P(8, 30), true, false);
                // Core Graphics' arc from pi to 0, anticlockwise in y-up space: under the centre, through (32, 6).
                // In WPF's own y-down space that bottom point is above the chord, which is a clockwise sweep.
                g.ArcTo(P(56, 30), new Size(24, 24), 0, false, SweepDirection.Clockwise, true, false);
                g.BezierTo(P(56, 46), P(44, 58), P(40, 70), true, false);
            });
            var gradient = new RadialGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                GradientOrigin = P(28, 34),
                Center = P(32, 32),
                RadiusX = 34,
                RadiusY = 34,
                GradientStops =
                {
                    new GradientStop(C(1, 1, 1, 1), 0),
                    new GradientStop(C(0.86, 0.86, 0.86, 1), 0.55),
                    new GradientStop(C(0.62, 0.62, 0.62, 1), 1),
                },
            };
            context.DrawGeometry(gradient, null, glass);
            // Highlight, upper left.
            context.DrawEllipse(Brush(C(1, 1, 1, 0.9)), null, P(15 + 4.5, 34 + 8), 4.5, 8);
            // Socket.
            context.DrawRectangle(Brush(C(0.13, 0.14, 0.13, 1)), null, new WRect(21, 68, 22, 26));
            var stripe = Brush(C(0.3, 0.31, 0.3, 1));
            for (double y = 72; y < 92; y += 6) context.DrawRectangle(stripe, null, new WRect(21, y, 22, 1.5));
        });

    /// A carrot nose pointing right. 128 x 40 px.
    public static Texture? carrot(TextureLibrary library) =>
        library.texture("_carrot", 128, 40, (context, _) =>
        {
            var cone = Path(g =>
            {
                g.BeginFigure(P(4, 6), isFilled: true, isClosed: true);
                g.QuadraticBezierTo(P(70, 8), P(124, 21), true, false);
                g.QuadraticBezierTo(P(70, 30), P(4, 34), true, false);
            });
            context.PushClip(cone);
            var gradient = new LinearGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                StartPoint = P(0, 34),
                EndPoint = P(0, 6),
                GradientStops =
                {
                    new GradientStop(C(1.0, 0.62, 0.25, 1), 0),
                    new GradientStop(C(0.93, 0.42, 0.08, 1), 0.5),
                    new GradientStop(C(0.62, 0.24, 0.04, 1), 1),
                },
            };
            context.DrawGeometry(gradient, null, cone);
            var pen = new Pen(Brush(C(0.55, 0.22, 0.05, 0.6)), 1.5);
            for (double x = 22.0; x < 100.0; x += 17.0) context.DrawLine(pen, P(x, 8), P(x + 3, 16));
            context.Pop();
        });

    /// A small snow plough facing right, blade at the front. A stylised stand-in until the owner
    /// picks realistic or stylised and a finished picture is made. 360 x 200 px, ground at y = 0.
    public static Texture? plough(TextureLibrary library) =>
        library.texture("_plough", 360, 200, (context, _) =>
        {
            void fill(WRect rect, double radius, Color[] colors, bool vertical = true)
            {
                var start = vertical ? P(rect.Left, rect.Bottom) : P(rect.Left, rect.Top);
                var end = vertical ? P(rect.Left, rect.Top) : P(rect.Right, rect.Top);
                context.DrawRoundedRectangle(Gradient(start, end, colors), null, rect, radius, radius);
            }
            Color[] red = [C(0.95, 0.33, 0.2, 1), C(0.62, 0.12, 0.08, 1)];
            Color[] steel = [C(0.86, 0.88, 0.9, 1), C(0.45, 0.48, 0.52, 1)];
            Color[] glassColours = [C(0.75, 0.86, 0.95, 1), C(0.28, 0.38, 0.5, 1)];
            // Body and cab. (WPF's Rect.Bottom is the larger y: in this flipped context, the top edge.)
            fill(new WRect(30, 40, 230, 62), 12, red);
            fill(new WRect(70, 96, 110, 80), 14, red);
            fill(new WRect(84, 108, 82, 54), 8, glassColours);
            context.DrawRectangle(Brush(C(1, 1, 1, 0.35)), null, new WRect(90, 140, 30, 16));
            // Beacon.
            fill(new WRect(114, 174, 22, 14), 6, [C(1, 0.78, 0.2, 1), C(0.85, 0.45, 0.05, 1)]);
            // Arm and blade.
            fill(new WRect(250, 50, 50, 14), 4, steel);
            var blade = Path(g =>
            {
                g.BeginFigure(P(292, 4), isFilled: true, isClosed: true);
                g.QuadraticBezierTo(P(336, 54), P(300, 112), true, false);
                g.LineTo(P(316, 116), true, false);
                g.QuadraticBezierTo(P(356, 56), P(316, 0), true, false);
            });
            context.DrawGeometry(Gradient(P(290, 116), P(340, 0), [C(1, 0.8, 0.2, 1), C(0.8, 0.5, 0.05, 1)]), null, blade);
            // Wheels.
            foreach (var x in new[] { 78.0, 214.0 })
            {
                context.DrawEllipse(Brush(C(0.08, 0.08, 0.09, 1)), null, P(x, 34), 34, 34);
                context.DrawEllipse(Brush(C(0.55, 0.57, 0.6, 1)), null, P(x, 34), 15, 15);
                context.DrawEllipse(Brush(C(0.3, 0.31, 0.33, 1)), null, P(x, 34), 6, 6);
            }
        });

    static Point P(double x, double y) => new(x, y);

    /// An sRGB colour from Core Graphics' 0...1 components.
    static Color C(double r, double g, double b, double a) =>
        Color.FromArgb(Byte(a), Byte(r), Byte(g), Byte(b));

    static byte Byte(double v) => (byte)Math.Round(Math.Clamp(v, 0, 1) * 255, MidpointRounding.AwayFromZero);

    static SolidColorBrush Brush(Color c) => new(c);

    /// Evenly spaced stops, as `CGGradient` with nil locations.
    static LinearGradientBrush Gradient(Point start, Point end, Color[] colors)
    {
        var brush = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = start, EndPoint = end };
        for (int i = 0; i < colors.Length; i++)
            brush.GradientStops.Add(new GradientStop(colors[i], colors.Length > 1 ? (double)i / (colors.Length - 1) : 0));
        return brush;
    }

    static StreamGeometry Path(Action<StreamGeometryContext> build)
    {
        var geometry = new StreamGeometry();
        using (var g = geometry.Open()) build(g);
        geometry.Freeze();
        return geometry;
    }
}
