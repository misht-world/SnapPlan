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

        // The screenshot, faded (SPEC §4а): only the screenshot, never the expanded canvas.
        var fade = scene.Fade;
        renderer.DrawBaseImage(scene.ImageBounds, grayscale: fade.Enabled && fade.Grayscale);
        if (fade.Enabled && fade.Intensity > 0)
            renderer.FillRectangle(scene.ImageBounds, Color32.FromHex("#FFFFFF").WithAlpha((byte)Math.Round(fade.Intensity * 255)));

        foreach (var shape in shapes ?? scene.Shapes)
            DrawShape(scene, renderer, shape);
        renderer.PopClip();
    }

    private static void DrawShape(Scene scene, IRenderer renderer, Shape shape)
    {
        var style = shape.Style;
        var parts = shape.Parts;

        // Halo right under its own shape (SPEC §4), so overlapping marks stay separated. Always solid,
        // and around filled parts too (the arrowhead is outlined, its inside is covered by the fill).
        if (Scene.HasHalo(shape))
        {
            var halo = HaloPenFor(style, scene);
            foreach (var part in parts)
                renderer.StrokePath(part.Path, halo);
        }

        var solid = new Pen(style.Color, style.Width);
        foreach (var part in parts)
        {
            switch (part)
            {
                case FillPart fill:
                    renderer.FillPath(fill.Path, style.Color);
                    renderer.StrokePath(fill.Path, solid);
                    break;
                case StrokePart stroke:
                    renderer.StrokePath(stroke.Path, stroke.CanDash ? PenFor(style) : solid);
                    break;
            }
        }
    }

    public static Pen PenFor(ShapeStyle style) => new(style.Color, style.Width, style.DashPattern);

    /// <summary>The halo: the same outline, wider by the halo width on each side, always solid.</summary>
    public static Pen HaloPenFor(ShapeStyle style, Scene scene) => new(style.HaloColor, style.Width + 2 * scene.HaloWidth);
}
