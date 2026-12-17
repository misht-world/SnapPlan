using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Tests.Rendering;

/// <summary>Records renderer calls as readable strings.</summary>
internal sealed class RecordingRenderer : IRenderer
{
    public List<string> Calls { get; } = [];
    public List<(PathGeometry Path, Pen Pen)> Strokes { get; } = [];
    public List<PathGeometry> Fills { get; } = [];

    public void FillRectangle(RectD rect, Color32 color) => Calls.Add($"rect {rect} {color}");
    public void FillPath(PathGeometry path, Color32 color) { Fills.Add(path); Calls.Add($"fill {path.Figures.Count} {color}"); }
    public void StrokePath(PathGeometry path, Pen pen) { Strokes.Add((path, pen)); Calls.Add($"stroke {path.Figures.Count} {pen.Color}"); }
    public void DrawBaseImage(RectD destination, bool grayscale, double rotationDegrees) => Calls.Add($"image {destination}{(grayscale ? " gray" : "")}");
    public List<(string Text, PointD Origin, Color32? Halo)> Texts { get; } = [];
    public void DrawText(string text, PointD origin, string fontFamily, double fontSize, Color32 color, Color32? haloColor, double haloWidth, TextAlign align, double width)
    {
        Texts.Add((text, origin, haloColor));
        Calls.Add($"text {text} {color}");
    }
    public void PushClip(RectD rect) => Calls.Add($"clip {rect}");
    public void PopClip() => Calls.Add("pop");
}

public class SceneRendererTests
{
    [Fact]
    public void Draws_background_then_image_then_shapes_inside_clip()
    {
        var scene = new Scene(100, 50, 1.0);
        var shape = new RectangleShape(Guid.NewGuid(), new ShapeStyle(Color32.FromHex("#2563EB"), 3, LinePattern.Dashed, Halo: false, ShapeStyle.HaloWhite), new RectD(10, 10, 20, 20));
        new UndoStack(scene).Execute(new AddShapesCommand([shape]));
        var r = new RecordingRenderer();

        SceneRenderer.Render(scene, r, scene.CanvasBounds());

        Assert.Equal(
        [
            "clip 0,0 100x50",
            "rect 0,0 100x50 #FFFFFF",
            "image 0,0 100x50",
            "stroke 1 #2563EB",
            "pop",
        ], r.Calls);
        Assert.Equal([12.0, 9.0], r.Strokes[0].Pen.Dashes);
        Assert.Equal(3, r.Strokes[0].Pen.Width);
    }

    [Fact]
    public void Preview_shapes_replace_scene_shapes()
    {
        var scene = new Scene(100, 50, 1.0);
        var r = new RecordingRenderer();
        var preview = new RectangleShape(Guid.NewGuid(), ShapeStyle.Default(1) with { Halo = false }, new RectD(0, 0, 5, 5));

        SceneRenderer.Render(scene, r, scene.CanvasBounds(), [preview]);

        Assert.Single(r.Strokes);
    }

    [Fact]
    public void Line_grid_is_anchored_to_image_origin()
    {
        var lines = CanvasBackgroundPainter.Lines(new RectD(-30, 0, 70, 30));
        // Vertical lines at x = -20, 0, 20, 40 (offset by half a pixel), horizontal at y = 0, 20.
        var xs = lines.Figures.Where(f => f.Start.Y == 0 && f.Segments[0].To.X == f.Start.X).Select(f => f.Start.X);
        Assert.Equal([-19.5, 0.5, 20.5, 40.5], xs);
        Assert.Equal(6, lines.Figures.Count);
    }

    [Fact]
    public void Dot_grid_has_a_dot_per_intersection()
    {
        var dots = CanvasBackgroundPainter.Dots(new RectD(0, 0, 40, 20));
        Assert.Equal(3 * 2, dots.Figures.Count);
        Assert.All(dots.Figures, f => Assert.True(f.Closed));
    }

    [Theory]
    [InlineData(CanvasBackground.White, 0, 0)]
    [InlineData(CanvasBackground.LightGray, 0, 0)]
    [InlineData(CanvasBackground.DotGrid, 1, 0)]
    [InlineData(CanvasBackground.LineGrid, 0, 1)]
    [InlineData(CanvasBackground.Dark, 0, 1)]
    public void Each_preset_paints_ground_and_its_grid(CanvasBackground bg, int fills, int strokes)
    {
        var r = new RecordingRenderer();
        CanvasBackgroundPainter.Paint(r, bg, new RectD(0, 0, 100, 100));
        Assert.StartsWith("rect", r.Calls[0]);
        Assert.Equal(fills, r.Fills.Count);
        Assert.Equal(strokes, r.Strokes.Count);
    }
}
