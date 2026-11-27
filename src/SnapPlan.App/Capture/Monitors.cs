using SnapPlan.App.Infrastructure;
using SnapPlan.Core.Geometry;

namespace SnapPlan.App.Capture;

/// <summary>A display monitor. <see cref="Bounds"/> and <see cref="WorkArea"/> (minus taskbar) are physical pixels of the virtual screen.</summary>
internal sealed record MonitorInfo(IntPtr Handle, PixelRect Bounds, PixelRect WorkArea, double DpiScale, bool IsPrimary)
{
    /// <summary>Same physical layout (handles may change between enumerations).</summary>
    public bool SameLayout(MonitorInfo other) => Bounds == other.Bounds && WorkArea == other.WorkArea && DpiScale.Equals(other.DpiScale);
}

internal static class Monitors
{
    public static IReadOnlyList<MonitorInfo> GetAll()
    {
        var result = new List<MonitorInfo>();
        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (hMonitor, _, _, _) =>
        {
            var info = new NativeMethods.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.MONITORINFO>() };
            if (!NativeMethods.GetMonitorInfo(hMonitor, ref info))
                return true;

            var r = info.rcMonitor;
            var w = info.rcWork;
            double scale = NativeMethods.GetDpiForMonitor(hMonitor, NativeMethods.MDT_EFFECTIVE_DPI, out uint dpiX, out _) == 0
                ? dpiX / 96.0
                : 1.0;
            result.Add(new MonitorInfo(
                hMonitor,
                new PixelRect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top),
                new PixelRect(w.Left, w.Top, w.Right - w.Left, w.Bottom - w.Top),
                scale,
                (info.dwFlags & NativeMethods.MONITORINFOF_PRIMARY) != 0));
            return true;
        }, IntPtr.Zero);
        return result;
    }

    public static bool SameLayout(IReadOnlyList<MonitorInfo> a, IReadOnlyList<MonitorInfo> b) =>
        a.Count == b.Count && a.Zip(b).All(pair => pair.First.SameLayout(pair.Second));

    /// <summary>Index of the monitor under the mouse cursor, or of the primary one.</summary>
    public static int IndexUnderCursor(IReadOnlyList<MonitorInfo> monitors)
    {
        if (NativeMethods.GetCursorPos(out var pt))
        {
            for (int i = 0; i < monitors.Count; i++)
            {
                if (monitors[i].Bounds.Contains(new PointD(pt.X, pt.Y)))
                    return i;
            }
        }
        int primary = monitors.ToList().FindIndex(m => m.IsPrimary);
        return Math.Max(0, primary);
    }
}
