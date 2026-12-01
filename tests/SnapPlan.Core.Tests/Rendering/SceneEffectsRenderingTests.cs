using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Tests.Rendering;

public class SceneEffectsRenderingTests
{
    private static RectangleShape Rect(ShapeStyle style) => new(Guid.NewGuid(), style, new RectD(10, 10, 20, 20));

    private static (Scene Scene, UndoStack Stack) SceneWith(params Shape[] shapes)
    {
        var scene = new Scene(100, 50, 1.5);
        var stack = new UndoStack(scene);
        if (shapes.Length > 0)
            stack.Execute(new AddShapesCommand(shapes));
        return (scene, stack);
    }

    [Fact]
    public void Halo_is_drawn_right_under_each_shape_solid_and_wider()
    {
        var style = new ShapeStyle(Color32.FromHex("#D92D20"), 3, LinePattern.Dashed, Halo: true, ShapeStyle.HaloWhite);
        var (scene, _) = SceneWith(Rect(style), Rect(style));
        var r = new RecordingRenderer();

        SceneRenderer.Render(scene, r, scene.CanvasBounds());

        Assert.Equal(["stroke 1 #FFFFFF", "stroke 1 #D92D20", "stroke 1 #FFFFFF", "stroke 1 #D92D20"],
            r.Calls.Where(c => c.StartsWith("stroke")));
        var halo = r.Strokes[0].Pen;
        Assert.Equal(3 + 2 * 2 * 1.5, halo.Width);
        Assert.Null(halo.Dashes);
    }

    [Fact]
    public void Halo_is_per_shape()
    {
        var on = Rect(ShapeStyle.Default(1));
        var off = Rect(ShapeStyle.Default(1) with { Halo = false });
        var (scene, _) = SceneWith(on, off);
        var r = new RecordingRenderer();

        SceneRenderer.Render(scene, r, scene.CanvasBounds());

        Assert.Equal(3, r.Strokes.Count); // halo + shape, then shape only
        Assert.True(Scene.HasHalo(on));
        Assert.False(Scene.HasHalo(off));
    }

    [Fact]
    public void Black_halo_uses_black()
    {
        var (scene, _) = SceneWith(Rect(ShapeStyle.Default(1) with { HaloColor = ShapeStyle.HaloBlack }));
        var r = new RecordingRenderer();
        SceneRenderer.Render(scene, r, scene.CanvasBounds());
        Assert.Equal(ShapeStyle.HaloBlack, r.Strokes[0].Pen.Color);
    }

    [Fact]
    public void Fade_veils_and_grays_only_the_screenshot()
    {
        var (scene, stack) = SceneWith();
        stack.Execute(new SetFadeCommand(new FadeSettings(true, 0.4, Grayscale: true)));
        var r = new RecordingRenderer();

        SceneRenderer.Render(scene, r, new PixelRect(-20, 0, 140, 50));

        Assert.Equal(
        [
            "clip -20,0 140x50",
            "rect -20,0 140x50 #FFFFFF",
            "image 0,0 100x50 gray",
            "rect 0,0 100x50 #66FFFFFF",
            "pop",
        ], r.Calls);
    }

    [Fact]
    public void Disabled_fade_draws_nothing_extra()
    {
        var (scene, _) = SceneWith();
        var r = new RecordingRenderer();
        SceneRenderer.Render(scene, r, scene.CanvasBounds());
        Assert.Equal(["clip 0,0 100x50", "rect 0,0 100x50 #FFFFFF", "image 0,0 100x50", "pop"], r.Calls);
    }
}
