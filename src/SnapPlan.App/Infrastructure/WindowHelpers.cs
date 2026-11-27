using System.Windows.Interop;
using System.Windows.Media;

namespace SnapPlan.App.Infrastructure;

internal static class WindowHelpers
{
    /// <summary>
    /// Software rendering keeps idle memory ~40 MB lower: the GPU path keeps full-screen D3D resources
    /// after the first show, with no speed gain at 1080p. Re-check drawing speed on 4K (M2b).
    /// </summary>
    public const bool UseSoftwareRendering = true;

    public static void ApplyRenderMode(IntPtr hwnd)
    {
        if (UseSoftwareRendering && HwndSource.FromHwnd(hwnd)?.CompositionTarget is { } target)
            target.RenderMode = RenderMode.SoftwareOnly;
    }

    public static void HideFromAltTab(IntPtr hwnd)
    {
        var ex = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, (IntPtr)((long)ex | NativeMethods.WS_EX_TOOLWINDOW));
    }

    public static void DisableTransitions(IntPtr hwnd)
    {
        int disable = 1;
        NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_TRANSITIONS_FORCEDISABLED, ref disable, sizeof(int));
    }

    public static void SetCloaked(IntPtr hwnd, bool cloaked)
    {
        int value = cloaked ? 1 : 0;
        NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_CLOAK, ref value, sizeof(int));
    }
}
