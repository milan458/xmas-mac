using System.Runtime.InteropServices;
using CozyKit;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace SkyDrift;

/// SkyDrift running as the screen saver (SkyDrift.scr, see ScreenSaverInstaller.cs). Windows starts the
/// .scr with `/s` to show it, `/p <hwnd>` for the little preview in Screen Saver Settings and `/c` for
/// its options. This is the Windows side of the Mac's ScreenSaverView host; the scenes and what falls
/// over them are CozySaverView.cs.
///
/// Full screen: one borderless topmost window per monitor, each with its own CozySaverView (as the Mac
/// gives each screen its own view, with its own shuffle of the scenes), drawn with Direct3D 11 into a
/// plain opaque swap chain at the display's rate. The pointer is hidden, and a key, a mouse button or
/// moving the mouse more than a few pixels ends it, as every Windows screen saver does.
internal static unsafe class ScreenSaver
{
    public const string windowClass = "SkyDriftSaver";

    /// True while the full-screen saver is up (in this or another process). The app's overlays should
    /// stay out of its way meanwhile: on the Mac the screen saver is above every window by itself.
    public static bool isRunning => Native.FindWindowW(windowClass, null) != 0;

    /// One window and what it shows.
    sealed class Host : IDisposable
    {
        public readonly nint hwnd;
        readonly Gpu gpu;
        readonly IDXGISwapChain1 swapChain;
        readonly ID3D11RenderTargetView renderTarget;
        readonly int width, height;
        public readonly CozySaverView view;

        public Host(Gpu gpu, nint hwnd, int width, int height, Double2 size, double pixelsPerPoint, bool preview, ulong seed)
        {
            this.gpu = gpu;
            this.hwnd = hwnd;
            this.width = Math.Max(1, width);
            this.height = Math.Max(1, height);
            var description = new SwapChainDescription1
            {
                Width = (uint)this.width,
                Height = (uint)this.height,
                Format = Gpu.pixelFormat,
                BufferCount = 2,
                BufferUsage = Usage.RenderTargetOutput,
                SampleDescription = new SampleDescription(1, 0),
                SwapEffect = SwapEffect.FlipDiscard,
                AlphaMode = AlphaMode.Ignore,
                Scaling = Scaling.Stretch,
            };
            swapChain = gpu.factory.CreateSwapChainForHwnd(gpu.device, hwnd, description);
            // No Alt+Enter: the window is already as big as the monitor.
            gpu.factory.MakeWindowAssociation(hwnd, WindowAssociationFlags.IgnoreAll);
            using (var backBuffer = swapChain.GetBuffer<ID3D11Texture2D>(0))
                renderTarget = gpu.device.CreateRenderTargetView(backBuffer);
            view = new CozySaverView(gpu, size, pixelsPerPoint, preview, seed);
        }

        /// Draws one frame and presents it. `sync` 1 waits for the display (the first window paces the
        /// rest). Returns false when the window cannot be seen (the display is off or covered).
        public bool Render(double now, uint sync)
        {
            var context = gpu.context;
            context.OMSetRenderTargets(renderTarget);
            context.ClearRenderTargetView(renderTarget, new Color4(0, 0, 0, 1));
            context.RSSetViewport(new Viewport(0, 0, width, height));
            view.Draw(now);
            var result = swapChain.Present(sync, PresentFlags.None);
            // DXGI_STATUS_OCCLUDED
            return result.Code != unchecked((int)0x087A0001);
        }

        public void Dispose()
        {
            view.Dispose();
            renderTarget.Dispose();
            swapChain.Dispose();
            Native.DestroyWindow(hwnd);
        }
    }

    static readonly List<Host> hosts = new();
    static bool fullScreen;
    static Native.POINT startPointer;
    /// For noticing a key while another window has the keyboard (see `keyWhileInactive`).
    static Native.POINT keyPointer;
    static uint keyInputTick;
    static double startedAt;
    static nint previewParent;
    static bool registered;
    // Kept alive for as long as the windows use it.
    static readonly Native.WndProc proc = WindowProc;

    /// The one entry point: call from App.Main, before the single-instance mutex, when
    /// `ScreenSaverInstaller.parse(args)` returns a mode. Runs until the saver ends and returns the exit code.
    public static int Run(ScreenSaverMode mode)
    {
        try
        {
            return mode switch
            {
                ScreenSaverMode.Configure configure => SaverOptionsWindow.run(configure.parent),
                ScreenSaverMode.Preview preview => runPreview(preview.parent),
                _ => runFullScreen(),
            };
        }
        catch (Exception e)
        {
            Log.Write($"SkyDrift saver failed: {e}");
            return 1;
        }
    }

    static int runFullScreen()
    {
        // Windows can start the saver again while it runs (a second /s); one is enough.
        if (isRunning) return 0;
        Log.Write($"SkyDrift saver {typeof(ScreenSaver).Assembly.GetName().Version?.ToString(3)} starting full screen");
        registerClass();
        Screens.Refresh();
        fullScreen = true;
        Native.GetCursorPos(out startPointer);
        keyPointer = startPointer;
        keyInputTick = lastInputTick;
        startedAt = Clock.now;
        using var gpu = new Gpu(composition: false);
        try
        {
            var index = 0UL;
            var seed = (ulong)Environment.TickCount64;
            foreach (var screen in Screens.all)
            {
                var b = screen.pixels;
                var hwnd = Native.CreateWindowExW(Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW, windowClass, "SkyDrift",
                                                  Native.WS_POPUP | Native.WS_VISIBLE,
                                                  b.left, b.top, b.width, b.height, 0, 0, Native.GetModuleHandleW(null), 0);
                if (hwnd == 0) throw new InvalidOperationException($"CreateWindowEx failed ({Marshal.GetLastWin32Error()})");
                hosts.Add(new Host(gpu, hwnd, b.width, b.height, screen.size, Screens.scale, preview: false, seed + 7919 * index++));
            }
            if (hosts.Count == 0) return 0;
            // Keys come to the saver, not the window that was in front.
            Native.SetForegroundWindow(hosts[0].hwnd);
            Native.Saver.ShowCursor(false);
            return loop();
        }
        finally
        {
            foreach (var host in hosts) host.Dispose();
            hosts.Clear();
        }
    }

    static int runPreview(nint parent)
    {
        if (!Native.IsWindow(parent)) return 0;
        registerClass();
        previewParent = parent;
        Native.Saver.GetClientRect(parent, out var client);
        var hwnd = Native.CreateWindowExW(0, windowClass, "SkyDrift preview",
                                          Native.WS_CHILD | Native.WS_VISIBLE | Native.Saver.WS_CLIPSIBLINGS,
                                          0, 0, client.width, client.height, parent, 0, Native.GetModuleHandleW(null), 0);
        if (hwnd == 0) return 1;
        // The little monitor in Screen Saver Settings is about half the size, in points, of the Mac's
        // preview: draw at twice the points so the snow, petals and drift keep their proportions.
        var monitor = Native.MonitorFromWindow(parent, Native.MONITOR_DEFAULTTONEAREST);
        var dpi = Native.GetDpiForMonitor(monitor, Native.MDT_EFFECTIVE_DPI, out var x, out _) == 0 ? x / 96.0 : 1.0;
        var pixelsPerPoint = dpi / 2;
        var size = new Double2(Math.Max(1, client.width) / pixelsPerPoint, Math.Max(1, client.height) / pixelsPerPoint);
        using var gpu = new Gpu(composition: false);
        try
        {
            hosts.Add(new Host(gpu, hwnd, client.width, client.height, size, pixelsPerPoint, preview: true,
                               (ulong)Environment.TickCount64));
            return loop();
        }
        finally
        {
            foreach (var host in hosts) host.Dispose();
            hosts.Clear();
        }
    }

    /// Messages, then a frame on every window, until the saver is dismissed (or the preview's parent
    /// goes away).
    static int loop()
    {
        Native.timeBeginPeriod(1);
        try
        {
            while (true)
            {
                while (Native.PeekMessageW(out var msg, 0, 0, 0, Native.PM_REMOVE))
                {
                    if (msg.message == Native.WM_QUIT) return (int)msg.wParam;
                    Native.TranslateMessage(ref msg);
                    Native.DispatchMessageW(ref msg);
                }
                if (previewParent != 0 && !Native.IsWindow(previewParent)) return 0;
                if (fullScreen && keyWhileInactive()) return 0;
                if (hosts.Count == 0) return 0;
                var before = Clock.now;
                var visible = false;
                try
                {
                    for (int i = 0; i < hosts.Count; i++) visible |= hosts[i].Render(before, sync: i == 0 ? 1u : 0u);
                }
                catch (SharpGen.Runtime.SharpGenException e)
                {
                    // The GPU was reset or removed (a driver update): end, as the Mac's host does on errors.
                    Log.Write($"SkyDrift saver: drawing failed: {e.Message}");
                    return 1;
                }
                // Nothing to show, or presenting did not wait for the display: don't spin.
                if (!visible) Thread.Sleep(50);
                else if (Clock.now - before < 0.002) Thread.Sleep(4);
            }
        }
        finally
        {
            Native.Saver.timeEndPeriod(1);
        }
    }

    static uint lastInputTick
    {
        get
        {
            var info = new Native.LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<Native.LASTINPUTINFO>() };
            return Native.GetLastInputInfo(ref info) ? info.dwTime : 0;
        }
    }

    /// Keys go to the window in front. If Windows did not let the saver come to the front, its windows
    /// never hear a key: then any input with the pointer exactly where it was is taken as one (a moved
    /// pointer is the mouse, which the windows under it do hear).
    static bool keyWhileInactive()
    {
        var front = Native.GetForegroundWindow();
        if (hosts.Any(h => h.hwnd == front)) return false;
        var tick = lastInputTick;
        if (tick == keyInputTick) return false;
        keyInputTick = tick;
        // The release of the key or click that started it.
        if (Clock.now - startedAt < 0.5) return false;
        Native.GetCursorPos(out var p);
        if (p.x == keyPointer.x && p.y == keyPointer.y) return true;
        keyPointer = p;
        return false;
    }

    static void registerClass()
    {
        if (registered) return;
        registered = true;
        fixed (char* name = windowClass)
        {
            var wc = new Native.WNDCLASSEXW
            {
                cbSize = (uint)sizeof(Native.WNDCLASSEXW),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(proc),
                hInstance = Native.GetModuleHandleW(null),
                // Black until the first frame.
                hbrBackground = Native.Saver.GetStockObject(Native.Saver.BLACK_BRUSH),
                lpszClassName = name,
            };
            Native.RegisterClassExW(ref wc);
        }
    }

    static void dismiss() => Native.PostQuitMessage(0);

    static nint WindowProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        switch (msg)
        {
            case Native.WM_SETCURSOR when fullScreen:
                Native.SetCursor(0);
                return 1;
            case Native.Saver.WM_SYSCOMMAND when fullScreen && ((int)wParam & 0xFFF0) == Native.Saver.SC_SCREENSAVE:
                // Already the screen saver.
                return 0;
            case Native.WM_ACTIVATEAPP when fullScreen && wParam == 0:
                // Another program came to the front.
                dismiss();
                return 0;
            case Native.WM_KEYDOWN or Native.Saver.WM_SYSKEYDOWN
                or Native.WM_LBUTTONDOWN or Native.Saver.WM_RBUTTONDOWN or Native.Saver.WM_MBUTTONDOWN
                or Native.Saver.WM_XBUTTONDOWN or Native.Saver.WM_MOUSEWHEEL or Native.Saver.WM_MOUSEHWHEEL when fullScreen:
                dismiss();
                return 0;
            case Native.WM_MOUSEMOVE when fullScreen:
            {
                // Windows sends moves when the windows appear and for a nudge of the desk: only a real
                // move of more than a few pixels from where the pointer was ends the saver.
                Native.GetCursorPos(out var p);
                if (Math.Abs(p.x - startPointer.x) + Math.Abs(p.y - startPointer.y) > 8) dismiss();
                return 0;
            }
            case Native.WM_DESTROY:
                // The preview's parent closed it, or something closed a full-screen window.
                if (hosts.Any(h => h.hwnd == hwnd)) dismiss();
                break;
        }
        return Native.DefWindowProcW(hwnd, msg, wParam, lParam);
    }
}
