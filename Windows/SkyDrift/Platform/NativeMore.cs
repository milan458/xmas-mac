namespace SkyDrift;

internal static unsafe partial class Native
{
    public const uint GW_HWNDPREV = 3;
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern nint GetWindow(nint hwnd, uint cmd);
}
