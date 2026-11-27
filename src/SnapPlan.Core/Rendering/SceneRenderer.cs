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

        // Fill of closed shapes first (SPEC §3.4): semi-transparent solid or ANSI31 hatch; no halo on fills.
        if (shape.IsFilled)
            DrawFill(scene, renderer, shape.FillRegion!, style);

        // Halo right under its own shape (SPEC §4), so overlapping marks stay separated. Always solid,
        // and around filled parts too (the arrowhead is outlined, its inside is covered by the fill).
        // Text halo is drawn by the renderer from the glyphs (see TextPart).
        bool halo = Scene.HasHalo(shape);
        if (halo)
        {
            var haloPen = HaloPenFor(style, scene);
            foreach (var part in parts)
            {
                if (part.TakesHalo && part is not TextPart)
                    renderer.StrokePath(part.Path, haloPen);
            }
        }

        var solid = new Pen(style.Color, style.Width);
        foreach (var part in parts)
        {
            switch (part)
            {
                case FillPart fill:
                    renderer.FillPath(fill.Path, fill.Color ?? style.Color);
                    if (fill.Outlined)
                        renderer.StrokePath(fill.Path, solid);
                    break;
                case StrokePart stroke:
                    renderer.StrokePath(stroke.Path, stroke.CanDash ? PenFor(style) : solid);
                    break;
                case TextPart text:
                    renderer.DrawText(text.Text, text.Origin, text.FontFamily, text.FontSize, style.Color,
                        halo ? style.HaloColor : null, scene.HaloWidth);
                    break;
            }
        }
    }

    private static void DrawFill(Scene scene, IRenderer renderer, IReadOnlyList<PointD> region, ShapeStyle style)
    {
        if (style.Fill == FillKind.Solid)
        {
            byte alpha = (byte)Math.Round(Math.Clamp(style.FillOpacity, 0, 1) * 255);
            renderer.FillPath(PathGeometry.Polygon([.. region]), style.Color.WithAlpha(alpha));
            return;
        }

        var lines = Hatch.Ansi31(region, scene.HatchStep);
        if (lines.Count == 0)
            return;
        var figures = lines.Select(l => new PathFigure(l.From, [new LineSegment(l.To)], Closed: false)).ToList();
        renderer.StrokePath(new PathGeometry(figures), new Pen(style.Color, Math.Max(1, scene.DpiScale)));
    }

    public static Pen PenFor(ShapeStyle style) => new(style.Color, style.Width, style.DashPattern);

    /// <summary>The halo: the same outline, wider by the halo width on each side, always solid.</summary>
    public static Pen HaloPenFor(ShapeStyle style, Scene scene) => new(style.HaloColor, style.Width + 2 * scene.HaloWidth);
}
