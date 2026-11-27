using System.Windows.Media;
using System.Windows.Media.Imaging;
using SnapPlan.Core.Export;
using SnapPlan.Core.Geometry;

namespace SnapPlan.App.Export;

/// <summary>Clipboard payload: the same image as PNG bytes and as a packed CF_DIB.</summary>
internal sealed record ExportedImage(byte[] Png, byte[] Dib, int Width, int Height);

internal static class ImageExporter
{
    /// <summary>Crops <paramref name="area"/> (physical pixels) out of a frozen Bgr32 screenshot. Thread-safe.</summary>
    public static ExportedImage Export(BitmapSource screenshot, PixelRect area)
    {
        int stride = area.Width * 4;
        var pixels = new byte[stride * area.Height];
        screenshot.CopyPixels(new System.Windows.Int32Rect(area.X, area.Y, area.Width, area.Height), pixels, stride, 0);

        // 96 DPI, like Windows' own screenshots: one image pixel per screen pixel at 100 %.
        var cropped = BitmapSource.Create(area.Width, area.Height, 96, 96, PixelFormats.Bgr32, null, pixels, stride);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(cropped));
        using var png = new MemoryStream();
        encoder.Save(png);

        return new ExportedImage(png.ToArray(), DibWriter.FromBgr32(pixels, area.Width, area.Height, stride), area.Width, area.Height);
    }
}
