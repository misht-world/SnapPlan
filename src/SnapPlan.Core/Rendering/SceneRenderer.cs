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
        renderer.DrawBaseImage(scene.ImageBounds, grayscale: fade.Enabled && fade.Grayscale, scene.Rotation);
        if (fade.Enabled && fade.Intensity > 0)
        {
            var white = Color32.FromHex("#FFFFFF").WithAlpha((byte)Math.Round(fade.Intensity * 255));
            if (scene.Rotation == 0)
                renderer.FillRectangle(scene.ImageBounds, white);
            else
                renderer.FillPath(PathGeometry.Polygon(scene.ImageCorners), white); // the turned screenshot only
        }

        foreach (var shape in Scene.InDrawOrder(shapes ?? scene.Shapes))
            DrawShape(scene, renderer, shape);
        renderer.PopClip();
    }

    /// <summary>Draws only the given shapes (in draw order), without canvas or screenshot: e.g. a drag preview of copies.</summary>
    public static void RenderShapes(Scene scene, IRenderer renderer, IEnumerable<Shape> shapes)
    {
        foreach (var shape in Scene.InDrawOrder(shapes))
            DrawShape(scene, renderer, shape);
    }

    private static void DrawShape(Scene scene, IRenderer renderer, Shape shape)
    {
        var style = shape.Style;
        if (shape is HighlighterShape marker)
        {
            // One translucent pass with round ends: no halo, no wobble, no darker overlaps within the stroke.
            if (marker.Points.Count > 0)
                renderer.StrokePath(marker.Path, new Pen(marker.InkColor, style.Width));
            return;
        }
        var parts = shape.Parts;

        // Fill of closed shapes first (SPEC §3.4): semi-transparent solid or ANSI31 hatch; no halo on fills.
        if (shape.IsFilled)
            DrawFill(scene, renderer, shape.FillRegion!, style, shape.SketchSeed);

        // Halo right under its own shape (SPEC §4), so overlapping marks stay separated. Always solid,
        // and around filled parts too (the arrowhead is outlined, its inside is covered by the fill).
        // Text halo is drawn by the renderer from the glyphs (see TextPart).
        // Lines as drawn: sketched (same wobble for the halo and the stroke) or exact. Fills keep the exact path.
        var lines = new PathGeometry[parts.Count];
        for (int i = 0; i < parts.Count; i++)
        {
            var part = parts[i];
            bool stroked = part is StrokePart || (part is FillPart f && f.Outlined);
            lines[i] = stroked && scene.Sketch
                ? Sketch.Apply(part.Path, unchecked(shape.SketchSeed + i * 7919), style.Width, scene.DpiScale)
                : part.Path;
        }

        bool halo = Scene.HasHalo(shape);
        if (halo)
        {
            var haloPen = HaloPenFor(style, scene);
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].TakesHalo && parts[i] is not TextPart)
                    renderer.StrokePath(lines[i], haloPen);
            }
        }

        var solid = new Pen(style.Color, style.Width);
        for (int i = 0; i < parts.Count; i++)
        {
            switch (parts[i])
            {
                case FillPart fill:
                    renderer.FillPath(fill.Path, fill.Color ?? style.Color);
                    if (fill.Outlined)
                        renderer.StrokePath(lines[i], solid);
                    break;
                case StrokePart stroke when stroke.CanDash && style.Line is LinePattern.Dotted or LinePattern.DashArrows or LinePattern.Chevrons:
                    // Patterned lines are drawn as their marks, on the exact path (marks stay neat in sketch mode).
                    foreach (var mark in LinePatterns.Marks(parts[i].Path, style.Line, style.Width))
                    {
                        if (mark.Filled)
                            renderer.FillPath(mark.Path, style.Color);
                        else
                            renderer.StrokePath(mark.Path, solid);
                    }
                    break;
                case StrokePart stroke:
                    renderer.StrokePath(lines[i], stroke.CanDash ? PenFor(style) : solid);
                    break;
                case TextPart text:
                    renderer.DrawText(text.Text, text.Origin, text.FontFamily, text.FontSize, style.Color,
                        halo ? style.HaloColor : null, scene.HaloWidth, text.Align, text.Width);
                    break;
            }
        }
    }

    private static void DrawFill(Scene scene, IRenderer renderer, IReadOnlyList<PointD> region, ShapeStyle style, int seed)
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
        double width = Math.Max(1, scene.DpiScale);
        var hatch = new PathGeometry(figures);
        if (scene.Sketch)
            hatch = Sketch.Apply(hatch, unchecked(seed - 104729), width, scene.DpiScale, strokes: 1); // single strokes, or it gets too dense
        renderer.StrokePath(hatch, new Pen(style.Color, width));
    }

    public static Pen PenFor(ShapeStyle style) => new(style.Color, style.Width, style.DashPattern);

    /// <summary>The halo: the same outline, wider by the halo width on each side, always solid.</summary>
    public static Pen HaloPenFor(ShapeStyle style, Scene scene) => new(style.HaloColor, style.Width + 2 * scene.HaloWidth);
}
