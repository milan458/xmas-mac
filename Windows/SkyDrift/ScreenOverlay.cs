using System.Runtime.InteropServices;
using CozyKit;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;
using Vortice.Mathematics;
using Double2 = CozyKit.Double2;

namespace SkyDrift;

/// One monitor's snow window. It covers the whole monitor and is topmost, and clicks pass straight
/// through it (layered + transparent). It never takes focus and has no taskbar button. DirectComposition
/// shows a swap chain with premultiplied alpha, so only the flakes cover the desktop. The Mac's twin is
/// ScreenOverlay.swift with OverlayWindow.swift.
internal sealed unsafe class ScreenOverlay : IDisposable
{
    public readonly Monitor monitor;
    public readonly nint hwnd;
    readonly Gpu gpu;
    readonly IDXGISwapChain1 swapChain;
    readonly IDCompositionTarget target;
    readonly IDCompositionVisual visual;
    ID3D11RenderTargetView renderTarget;
    public readonly SnowLayer snow;
    bool shown;

    public const string windowClass = "SkyDriftOverlay";

    public ScreenOverlay(Gpu gpu, Monitor monitor, ulong seed)
    {
        this.gpu = gpu;
        this.monitor = monitor;
        var bounds = monitor.bounds;
        var exStyle = Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE |
                      Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED | Native.WS_EX_NOREDIRECTIONBITMAP;
        hwnd = Native.CreateWindowExW(exStyle, windowClass, "SkyDrift snow", Native.WS_POPUP,
                                      bounds.left, bounds.top, bounds.width, bounds.height,
                                      0, 0, Native.GetModuleHandleW(null), 0);
        if (hwnd == 0) throw new InvalidOperationException($"CreateWindowEx failed ({Marshal.GetLastWin32Error()})");
        // A layered window must have its attributes set before it shows; 255 is fully opaque, and the
        // swap chain's own alpha does the blending.
        Native.SetLayeredWindowAttributes(hwnd, 0, 255, Native.LWA_ALPHA);

        var description = new SwapChainDescription1
        {
            Width = (uint)Math.Max(1, bounds.width),
            Height = (uint)Math.Max(1, bounds.height),
            Format = Gpu.pixelFormat,
            BufferCount = 2,
            BufferUsage = Usage.RenderTargetOutput,
            SampleDescription = new SampleDescription(1, 0),
            SwapEffect = SwapEffect.FlipSequential,
            AlphaMode = AlphaMode.Premultiplied,
            Scaling = Scaling.Stretch,
        };
        swapChain = gpu.factory.CreateSwapChainForComposition(gpu.device, description);
        var composition = gpu.composition!;
        composition.CreateTargetForHwnd(hwnd, true, out target).CheckError();
        visual = composition.CreateVisual();
        visual.SetContent(swapChain);
        target.SetRoot(visual);
        composition.Commit();

        renderTarget = MakeRenderTarget();
        snow = new SnowLayer(gpu, monitor.sizeInPoints, seed);
    }

    ID3D11RenderTargetView MakeRenderTarget()
    {
        using var backBuffer = swapChain.GetBuffer<ID3D11Texture2D>(0);
        return gpu.device.CreateRenderTargetView(backBuffer);
    }

    /// Shows the window the first time it has something to draw, so it never flashes an empty frame.
    public void Show(bool show)
    {
        if (show == shown) return;
        shown = show;
        Native.ShowWindow(hwnd, show ? Native.SW_SHOWNOACTIVATE : Native.SW_HIDE);
        if (show)
        {
            var b = monitor.bounds;
            Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, b.left, b.top, b.width, b.height, Native.SWP_NOACTIVATE);
        }
    }

    /// Keeps the snow out of screenshots and screen recordings when the user asks (Settings on the Mac).
    public void ExcludeFromCapture(bool exclude) =>
        Native.SetWindowDisplayAffinity(hwnd, exclude ? Native.WDA_EXCLUDEFROMCAPTURE : Native.WDA_NONE);

    /// Draws one frame and presents it. `cursor` is the pointer push in this screen's points (y up).
    public int Render(SnowTuning tuning, Float4 cursor)
    {
        var context = gpu.context;
        context.OMSetRenderTargets(renderTarget);
        context.ClearRenderTargetView(renderTarget, new Color4(0, 0, 0, 0));
        context.RSSetViewport(new Viewport(0, 0, monitor.bounds.width, monitor.bounds.height));
        var drawn = snow.Draw(tuning, cursor);
        // Sync 0: the app paces itself with DwmFlush, and several screens present each frame.
        swapChain.Present(0, PresentFlags.None);
        Show(true);
        return drawn;
    }

    public void Dispose()
    {
        snow.Dispose();
        renderTarget.Dispose();
        visual.Dispose();
        target.Dispose();
        swapChain.Dispose();
        Native.DestroyWindow(hwnd);
    }
}

/// A monitor as Windows reports it: bounds in physical pixels (y down, the primary's top left at 0,0),
/// and its scale (1.0 at 96 dpi).
internal readonly record struct Monitor(nint handle, string device, Native.RECT bounds, double scale)
{
    public Double2 sizeInPoints => new(bounds.width / scale, bounds.height / scale);

    /// A global pointer position in physical pixels, as this screen's points with y up, like the Mac.
    public Double2 local(Native.POINT p) => new((p.x - bounds.left) / scale, (bounds.bottom - p.y) / scale);

    public static unsafe List<Monitor> All()
    {
        var list = new List<Monitor>();
        Native.EnumDisplayMonitors(0, 0, (handle, _, _, _) =>
        {
            var info = new Native.MONITORINFOEXW { cbSize = (uint)sizeof(Native.MONITORINFOEXW) };
            if (Native.GetMonitorInfoW(handle, ref info))
            {
                var scale = Native.GetDpiForMonitor(handle, Native.MDT_EFFECTIVE_DPI, out var dpi, out _) == 0 ? dpi / 96.0 : 1.0;
                list.Add(new Monitor(handle, new string(info.szDevice), info.rcMonitor, scale));
            }
            return true;
        }, 0);
        return list;
    }
}
