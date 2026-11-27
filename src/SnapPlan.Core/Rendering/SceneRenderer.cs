using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.Core.Rendering;

/// <summary>Draws a scene through an <see cref="IRenderer"/>. Used both for the editor view and for export.</summary>
public static class SceneRenderer
{
    /// <param name="canvas">Area to draw (and clip to), usually <see cref="Scene.CanvasBounds"/>.</param>
    /// <param name="shapes">Shapes to draw instead of <see cref="Scene.Shapes"/> (live previews); null = the scene's.</param>
    public static void Render(Scene scene, IRenderer renderer, PixelRect canvas, IEnumerable<Shape>? shapes = null)
    {
        var area = RectD.FromPixels(canvas);
        renderer.PushClip(area);
        CanvasBackgroundPainter.Paint(renderer, scene.Background, area);
        renderer.DrawBaseImage(scene.ImageBounds);
        foreach (var shape in shapes ?? scene.Shapes)
            renderer.StrokePath(shape.Outline, PenFor(shape.Style));
        renderer.PopClip();
    }

    public static Pen PenFor(ShapeStyle style) => new(style.Color, style.Width, style.DashPattern);
}
