using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SnapPlan.App.Infrastructure;
using SnapPlan.Core.Geometry;

namespace SnapPlan.App.Capture;

/// <summary>Captures a screen area with GDI BitBlt into a frozen 32-bit BGR bitmap (physical pixels, no cursor).</summary>
internal static class ScreenCapture
{
    public static BitmapSource Capture(PixelRect area)
    {
        IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
        IntPtr memDc = IntPtr.Zero, dib = IntPtr.Zero, old = IntPtr.Zero;
        try
        {
            memDc = NativeMethods.CreateCompatibleDC(screenDc);
            var header = new NativeMethods.BITMAPINFOHEADER
            {
                biSize = Marshal.SizeOf<NativeMethods.BITMAPINFOHEADER>(),
                biWidth = area.Width,
                biHeight = -area.Height, // top-down
                biPlanes = 1,
                biBitCount = 32,
            };
            dib = NativeMethods.CreateDIBSection(screenDc, ref header, NativeMethods.DIB_RGB_COLORS, out IntPtr bits, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero)
                throw new Win32Exception("CreateDIBSection failed.");

            old = NativeMethods.SelectObject(memDc, dib);
            // No CAPTUREBLT: it makes the cursor flicker and is slower; DWM already composes layered windows.
            if (!NativeMethods.BitBlt(memDc, 0, 0, area.Width, area.Height, screenDc, area.X, area.Y, NativeMethods.SRCCOPY))
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "BitBlt failed.");
            NativeMethods.GdiFlush();

            int stride = area.Width * 4;
            var bitmap = BitmapSource.Create(area.Width, area.Height, 96, 96, PixelFormats.Bgr32, null, bits, stride * area.Height, stride);
            bitmap.Freeze();
            return bitmap;
        }
        finally
        {
            if (old != IntPtr.Zero) NativeMethods.SelectObject(memDc, old);
            if (dib != IntPtr.Zero) NativeMethods.DeleteObject(dib);
            if (memDc != IntPtr.Zero) NativeMethods.DeleteDC(memDc);
            NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }
}
