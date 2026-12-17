using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SnapPlan.App.Rendering;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;
using SnapPlan.Core.Rendering;

namespace SnapPlan.App.Export;

/// <summary>Renders a scene's whole canvas at 1:1 (one scene pixel = one image pixel) into a Bgr32 bitmap.</summary>
internal static class SceneExporter
{
    public static BitmapSource Render(Scene scene, BitmapSource baseImage)
    {
        var canvas = scene.CanvasBounds();
        var visual = new DrawingVisual();
        // 1:1 pixels stay exact; a screenshot turned by an odd angle is resampled smoothly.
        RenderOptions.SetBitmapScalingMode(visual, scene.Rotation % 90 == 0 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new TranslateTransform(-canvas.X, -canvas.Y));
            SceneRenderer.Render(scene, new WpfRenderer(dc, baseImage), canvas);
            dc.Pop();
        }

        var target = new RenderTargetBitmap(canvas.Width, canvas.Height, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        var opaque = new FormatConvertedBitmap(target, PixelFormats.Bgr32, null, 0);
        opaque.Freeze();
        return opaque;
    }

    public static ExportedImage Export(Scene scene, BitmapSource baseImage)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var bitmap = Render(scene, baseImage);
        var rendered = System.Diagnostics.Stopwatch.GetElapsedTime(started);
        var image = ImageExporter.Export(bitmap, new PixelRect(0, 0, bitmap.PixelWidth, bitmap.PixelHeight));
        SnapPlan.App.Infrastructure.Log.Info($"Export {bitmap.PixelWidth}x{bitmap.PixelHeight}: render {rendered.TotalMilliseconds:F0} ms, " +
            $"total {System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0} ms");
        return image;
    }
}
