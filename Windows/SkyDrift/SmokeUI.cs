using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SkyDrift;

/// CI's smoke run: opens every window once and saves a picture of each (our own windows only, drawn
/// by WPF itself; nothing on screen is captured), so the log shows any that throw and CI can print how
/// they look.
internal static class SmokeUI
{
    public static string folder => Path.Combine(Log.folder, "ui");

    public static void start()
    {
        Directory.CreateDirectory(folder);
        foreach (var old in Directory.GetFiles(folder)) File.Delete(old);
        var steps = new Queue<(string name, Action show)>(new (string, Action)[]
        {
            ("panel", () => MenuPanelWindow.shared.show()),
            ("main-home", () => MainWindow.shared.show(MainPage.home)),
            ("main-toys", () => MainWindow.shared.show(MainPage.toys)),
            ("main-pet", () => MainWindow.shared.show(MainPage.pet)),
            ("main-scenes", () => MainWindow.shared.show(MainPage.scenes)),
            ("main-general", () => MainWindow.shared.show(MainPage.general)),
            ("settings", () => SettingsWindow.shared.show()),
            ("licence", () => LicenceWindow.shared.show()),
            ("toolbar", () => DecorationsToolbar.shared.show()),
        });
        string? pending = null;
        var timer = new DispatcherTimer(TimeSpan.FromSeconds(1.2), DispatcherPriority.Background, (sender, _) =>
        {
            if (pending is not null)
            {
                Snapshot(pending);
                pending = null;
                return;
            }
            if (steps.Count == 0) { ((DispatcherTimer)sender!).Stop(); return; }
            var (name, show) = steps.Dequeue();
            try
            {
                show();
                pending = name;
                Log.Write($"Smoke window {name}: ok");
            }
            catch (Exception e) { Log.Write($"Smoke window {name} threw: {e}"); }
        }, Dispatcher.CurrentDispatcher);
        timer.Start();
    }

    static void Snapshot(string name)
    {
        var index = 0;
        foreach (Window window in Application.Current.Windows)
        {
            if (!window.IsVisible) continue;
            try
            {
                if (window.Content is FrameworkElement content && content.ActualWidth > 0 && content.ActualHeight > 0)
                {
                    var bitmap = new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth),
                                                        (int)Math.Ceiling(content.ActualHeight), 96, 96,
                                                        PixelFormats.Pbgra32);
                    // A solid backdrop, so transparent corners read as the desktop would.
                    var backed = new DrawingVisual();
                    using (var dc = backed.RenderOpen())
                    {
                        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x30, 0x4a, 0x6e)), null,
                                         new System.Windows.Rect(0, 0, bitmap.PixelWidth, bitmap.PixelHeight));
                        dc.DrawRectangle(new VisualBrush(content), null,
                                         new System.Windows.Rect(0, 0, content.ActualWidth, content.ActualHeight));
                    }
                    bitmap.Render(backed);
                    var encoder = new JpegBitmapEncoder { QualityLevel = 85 };
                    encoder.Frames.Add(BitmapFrame.Create(bitmap));
                    using var file = File.Create(Path.Combine(folder, $"{name}-{index++}.jpg"));
                    encoder.Save(file);
                }
            }
            catch (Exception e) { Log.Write($"Smoke window {name} threw while drawing: {e}"); }
            window.Hide();
        }
    }
}
