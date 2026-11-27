using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.Core.Tests.Model;

public class SceneTests
{
    private static readonly ShapeStyle Style = new(ShapeStyle.DefaultColor, 2, false);

    private static RectangleShape Rect(double x, double y, double w, double h) => new(Guid.NewGuid(), Style, new RectD(x, y, w, h));

    private static Scene With(params Shape[] shapes) => WithHalo(false, shapes);

    private static Scene WithHalo(bool halo, params Shape[] shapes)
    {
        var scene = new Scene(400, 300, 1.0, halo: HaloSettings.Default with { Enabled = halo });
        new UndoStack(scene).Execute(new AddShapesCommand(shapes));
        return scene;
    }

    [Fact]
    public void Canvas_equals_image_when_shapes_are_inside()
    {
        Assert.Equal(new PixelRect(0, 0, 400, 300), With(Rect(10, 10, 100, 100)).CanvasBounds());
    }

    [Fact]
    public void Canvas_grows_on_the_right_with_margin()
    {
        // Visual right edge = 450 + 1 (half stroke); + 10 margin.
        Assert.Equal(new PixelRect(0, 0, 461, 300), With(Rect(350, 10, 100, 50)).CanvasBounds());
    }

    [Fact]
    public void Canvas_grows_left_and_up_into_negative_coordinates()
    {
        // Visual left/top = -21; minus 10 margin.
        Assert.Equal(new PixelRect(-31, -31, 431, 331), With(Rect(-20, -20, 50, 50)).CanvasBounds());
    }

    [Fact]
    public void Canvas_includes_the_halo()
    {
        // Right edge 398, visual 399: inside. With a 2 px halo: 401 → grows to 411.
        Assert.Equal(new PixelRect(0, 0, 400, 300), With(Rect(10, 10, 388, 50)).CanvasBounds());
        Assert.Equal(new PixelRect(0, 0, 411, 300), WithHalo(true, Rect(10, 10, 388, 50)).CanvasBounds());
    }

    [Fact]
    public void Shape_touching_the_edge_from_inside_does_not_grow_canvas()
    {
        Assert.Equal(new PixelRect(0, 0, 400, 300), With(Rect(1, 1, 398, 298)).CanvasBounds());
    }

    [Fact]
    public void CanvasBoundsFor_uses_given_shapes()
    {
        var scene = With(Rect(10, 10, 10, 10));
        Assert.Equal(new PixelRect(0, 0, 400, 321), scene.CanvasBoundsFor([Rect(10, 280, 10, 30)]));
    }
}
