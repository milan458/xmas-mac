using System.Runtime.InteropServices;
using CozyKit;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace SkyDrift;

/// One monitor's overlay: a borderless window covering it, topmost (or just above the desktop in
/// behind-windows mode), that clicks pass straight through. It never takes focus and has no taskbar
/// button. DirectComposition shows a swap chain with premultiplied alpha, so only the snow covers the
/// desktop. Twin of ScreenOverlay.swift with OverlayWindow.swift and OverlayView.swift.
///
/// Mouse input reaches it only while it "catches the pointer" (the pointer is over a snowball, the fox
/// or an ornament, or one is being carried) or an effect is interactive (scraping frost). Then the
/// window stops being click-through and its hit test answers HTCLIENT.
internal sealed class ScreenOverlay : IDisposable
{
    public readonly ScreenInfo screen;
    public readonly nint hwnd;
    public readonly SnowRenderer renderer;
    readonly Gpu gpu;
    readonly IDXGISwapChain1 swapChain;
    readonly IDCompositionTarget target;
    readonly IDCompositionVisual visual;
    readonly ID3D11RenderTargetView renderTarget;
    bool shown;
    bool behindWindows;
    double topmostCheckedAt;

    // Input, as OverlayView.swift.
    /// A drag while interactive, in this screen's points (y up).
    public Action<Double2, Double2>? onDrag;
    public Action? onClick;
    public Action? onDoubleClick;
    public Action? onEscape;
    /// A press outside an effect, at a global point. True if it picked something up.
    public Func<Double2, bool>? onPress;
    /// The button came up after `onPress` picked something up.
    public Action? onRelease;
    Double2? last;
    bool moved;
    bool carrying;

    public const string windowClass = "SkyDriftOverlay";
    static readonly Dictionary<nint, ScreenOverlay> byWindow = new();

    public ScreenOverlay(Gpu gpu, ScreenInfo screen, ulong seed)
    {
        this.gpu = gpu;
        this.screen = screen;
        var bounds = screen.pixels;
        var exStyle = Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE |
                      Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED | Native.WS_EX_NOREDIRECTIONBITMAP;
        hwnd = Native.CreateWindowExW(exStyle, windowClass, "SkyDrift snow", Native.WS_POPUP,
                                      bounds.left, bounds.top, bounds.width, bounds.height,
                                      0, 0, Native.GetModuleHandleW(null), 0);
        if (hwnd == 0) throw new InvalidOperationException($"CreateWindowEx failed ({Marshal.GetLastWin32Error()})");
        byWindow[hwnd] = this;
        // A layered window must have its attributes set before it shows; 255 is fully opaque, and the swap
        // chain's own alpha does the blending.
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
        using (var backBuffer = swapChain.GetBuffer<ID3D11Texture2D>(0))
            renderTarget = gpu.device.CreateRenderTargetView(backBuffer);

        renderer = new SnowRenderer(gpu, screen.size, seed) { screenFrame = screen.frame };
    }

    /// The window procedure for every overlay (registered once by the app).
    public static nint WindowProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        byWindow.TryGetValue(hwnd, out var overlay);
        switch (msg)
        {
            case Native.WM_NCHITTEST:
                return overlay is not null && overlay.takesMouse ? Native.HTCLIENT : Native.HTTRANSPARENT;
            case Native.WM_MOUSEACTIVATE:
                return overlay is not null && overlay.interactive && overlay.takesKeys ? 1 /* MA_ACTIVATE */ : Native.MA_NOACTIVATE;
            case Native.WM_SETCURSOR:
                Native.SetCursor(Native.LoadCursorW(0, 32512)); // IDC_ARROW
                return 1;
            case Native.WM_LBUTTONDOWN:
            case Native.WM_LBUTTONDBLCLK:
                overlay?.MouseDown(lParam, msg == Native.WM_LBUTTONDBLCLK);
                return 0;
            case Native.WM_MOUSEMOVE:
                overlay?.MouseMoved(lParam);
                return 0;
            case Native.WM_LBUTTONUP:
                overlay?.MouseUp(lParam);
                return 0;
            case Native.WM_CAPTURECHANGED:
                overlay?.CaptureLost();
                return 0;
            case Native.WM_KEYDOWN:
                if (wParam == 0x1B) overlay?.onEscape?.Invoke();
                return 0;
        }
        return Native.DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    // MARK: Pointer

    bool catches;
    bool interactive;
    bool takesKeys;
    bool takesMouse => catches || interactive || carrying;

    /// Take clicks where a snowball is under the pointer (or one is carried), or let them through.
    public void setCatchesPointer(bool value)
    {
        if (catches == value) return;
        catches = value;
        UpdateMouse();
    }

    /// Take clicks and keys (effects) or let everything through.
    public void setInteractive(bool value, bool takeKeys)
    {
        interactive = value;
        takesKeys = value && takeKeys;
        UpdateMouse();
        var ex = (uint)(long)Native.GetWindowLongPtr(hwnd, Native.GWL_EXSTYLE);
        ex = takesKeys ? ex & ~Native.WS_EX_NOACTIVATE : ex | Native.WS_EX_NOACTIVATE;
        Native.SetWindowLongPtr(hwnd, Native.GWL_EXSTYLE, (nint)ex);
        if (takesKeys) Native.SetForegroundWindow(hwnd);
    }

    void UpdateMouse()
    {
        var ex = (uint)(long)Native.GetWindowLongPtr(hwnd, Native.GWL_EXSTYLE);
        var wanted = takesMouse ? ex & ~Native.WS_EX_TRANSPARENT : ex | Native.WS_EX_TRANSPARENT;
        if (wanted != ex) Native.SetWindowLongPtr(hwnd, Native.GWL_EXSTYLE, (nint)wanted);
    }

    /// A mouse message's position, in this screen's points (y up).
    Double2 Local(nint lParam)
    {
        int x = (short)(lParam & 0xFFFF), y = (short)((lParam >> 16) & 0xFFFF);
        var global = Screens.ToGlobal(new Native.POINT { x = screen.pixels.left + x, y = screen.pixels.top + y });
        var frame = screen.frame;
        return new Double2(global.x - frame.minX, global.y - frame.minY);
    }

    Double2 Global(Double2 local) => new(local.x + screen.frame.minX, local.y + screen.frame.minY);

    void MouseDown(nint lParam, bool doubleClick)
    {
        var point = Local(lParam);
        if (!interactive)
        {
            // Only here because the pointer is over a toy. Where it goes is read each frame.
            if (onPress?.Invoke(Global(point)) == true)
            {
                carrying = true;
                Native.SetCapture(hwnd);
            }
            return;
        }
        Native.SetCapture(hwnd);
        last = point;
        moved = false;
        if (doubleClick) { onDoubleClick?.Invoke(); return; }
        onDrag?.Invoke(point, point);
    }

    void MouseMoved(nint lParam)
    {
        if (carrying || !interactive || last is not Double2 previous) return;
        var point = Local(lParam);
        onDrag?.Invoke(previous, point);
        if (Math.Sqrt(Math.Pow(point.x - previous.x, 2) + Math.Pow(point.y - previous.y, 2)) > 2) moved = true;
        last = point;
    }

    void MouseUp(nint lParam)
    {
        if (carrying)
        {
            carrying = false;
            Native.ReleaseCapture();
            UpdateMouse();
            onRelease?.Invoke();
            return;
        }
        Native.ReleaseCapture();
        if (!interactive) return;
        if (!moved && last is not null) onClick?.Invoke();
        last = null;
    }

    void CaptureLost()
    {
        if (!carrying) return;
        carrying = false;
        UpdateMouse();
        onRelease?.Invoke();
    }

    // MARK: Showing

    /// Topmost over every window, or just above the desktop for behind-windows mode.
    public void setBehindWindows(bool behind)
    {
        if (behind == behindWindows) return;
        behindWindows = behind;
        PlaceInZOrder();
    }

    void PlaceInZOrder()
    {
        var b = screen.pixels;
        if (behindWindows)
        {
            // Directly above the desktop window, below every normal window.
            var desktop = Native.FindWindowW("Progman", null);
            Native.SetWindowPos(hwnd, Native.HWND_NOTOPMOST, 0, 0, 0, 0,
                                Native.SWP_NOACTIVATE | Native.SWP_NOMOVE | Native.SWP_NOSIZE);
            var above = desktop != 0 ? Native.GetWindow(desktop, Native.GW_HWNDPREV) : 0;
            Native.SetWindowPos(hwnd, above != 0 && above != hwnd ? above : Native.HWND_BOTTOM, b.left, b.top, b.width, b.height,
                                Native.SWP_NOACTIVATE);
        }
        else
        {
            Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, b.left, b.top, b.width, b.height, Native.SWP_NOACTIVATE);
        }
    }

    /// Shows the window the first time it has something to draw, so it never flashes an empty frame.
    public void Show(bool show)
    {
        if (show == shown) return;
        shown = show;
        Native.ShowWindow(hwnd, show ? Native.SW_SHOWNOACTIVATE : Native.SW_HIDE);
        if (show) PlaceInZOrder();
    }

    public bool isShown => shown;

    /// Keeps the snow out of screenshots and screen recordings when the user asks.
    public void ExcludeFromCapture(bool exclude) =>
        Native.SetWindowDisplayAffinity(hwnd, exclude ? Native.WDA_EXCLUDEFROMCAPTURE : Native.WDA_NONE);

    /// Draws one frame and presents it.
    public void Render(double now)
    {
        var context = gpu.context;
        context.OMSetRenderTargets(renderTarget);
        context.ClearRenderTargetView(renderTarget, new Color4(0, 0, 0, 0));
        context.RSSetViewport(new Viewport(0, 0, screen.pixels.width, screen.pixels.height));
        renderer.Draw(now);
        // Sync 0: the app paces itself with the compositor, and several screens present each frame.
        swapChain.Present(0, PresentFlags.None);
        Show(true);
        // Other always-on-top windows (the taskbar, a video player) can come above; take the top back now
        // and then, as the Mac's status-bar level does by itself.
        if (!behindWindows && now - topmostCheckedAt > 2)
        {
            topmostCheckedAt = now;
            Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, 0, 0, 0, 0,
                                Native.SWP_NOACTIVATE | Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOOWNERZORDER);
        }
    }

    public void Dispose()
    {
        byWindow.Remove(hwnd);
        renderer.Dispose();
        renderTarget.Dispose();
        visual.Dispose();
        target.Dispose();
        swapChain.Dispose();
        Native.DestroyWindow(hwnd);
    }
}
