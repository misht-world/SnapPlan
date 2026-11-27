using System.Runtime.InteropServices;
using SnapPlan.App.Infrastructure;

namespace SnapPlan.App.Export;

/// <summary>
/// Puts an image on the clipboard as "PNG" and CF_DIB via Win32. OpenClipboard can fail while another
/// process holds the clipboard, so it is retried.
/// </summary>
internal static class ClipboardWriter
{
    private const int Attempts = 10;
    private const int RetryDelayMs = 50;

    private static readonly uint PngFormat = NativeMethods.RegisterClipboardFormat("PNG");

    /// <summary>Must be called on the thread that owns <paramref name="owner"/>.</summary>
    public static bool TrySetImage(IntPtr owner, ExportedImage image)
    {
        for (int attempt = 1; attempt <= Attempts; attempt++)
        {
            if (NativeMethods.OpenClipboard(owner))
            {
                try
                {
                    NativeMethods.EmptyClipboard();
                    bool png = SetData(PngFormat, image.Png);
                    bool dib = SetData(NativeMethods.CF_DIB, image.Dib);
                    if (!png || !dib)
                        Log.Warn($"SetClipboardData failed (png: {png}, dib: {dib})");
                    return png || dib;
                }
                finally
                {
                    NativeMethods.CloseClipboard();
                }
            }

            Log.Warn($"OpenClipboard failed (attempt {attempt}), Win32 error {Marshal.GetLastPInvokeError()}");
            Thread.Sleep(RetryDelayMs);
        }
        return false;
    }

    private static bool SetData(uint format, byte[] data)
    {
        IntPtr handle = NativeMethods.GlobalAlloc(NativeMethods.GMEM_MOVEABLE, (nuint)data.Length);
        if (handle == IntPtr.Zero)
            return false;

        IntPtr target = NativeMethods.GlobalLock(handle);
        if (target == IntPtr.Zero)
        {
            NativeMethods.GlobalFree(handle);
            return false;
        }
        Marshal.Copy(data, 0, target, data.Length);
        NativeMethods.GlobalUnlock(handle);

        if (NativeMethods.SetClipboardData(format, handle) != IntPtr.Zero)
            return true; // The system owns the memory now.

        NativeMethods.GlobalFree(handle);
        return false;
    }
}
