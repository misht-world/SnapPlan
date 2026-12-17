using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.Core.Tests.Model;

public class RotationTests
{
    private static readonly ShapeStyle Style = ShapeStyle.Default(1) with { FontSize = 10 };

    private static void Near(PointD expected, PointD actual, double tolerance = 1e-6) =>
        Assert.True(PointD.Distance(expected, actual) < tolerance, $"expected {expected}, got {actual}");

    [Fact]
    public void Inscribed_rectangle_fits_inside_the_turned_picture()
    {
        Assert.Equal(new SizeD(200, 100), Turning.InscribedSize(200, 100, 0));
        var quarter = Turning.InscribedSize(200, 100, Math.PI / 2);
        Assert.Equal(100, quarter.Width, 9);
        Assert.Equal(200, quarter.Height, 9);

        double a = Turning.ToRadians(20);
        var s = Turning.InscribedSize(200, 100, a);
        Assert.True(s.Width < 200 && s.Height < 100 && s.Width > 100);
        // All four corners of the inscribed box lie inside the turned picture.
        var turned = Turning.Corners(new RectD(0, 0, 200, 100), a);
        var c = new PointD(100, 50);
        foreach (var corner in Turning.Corners(new RectD(c.X - s.Width / 2, c.Y - s.Height / 2, s.Width, s.Height), 0))
            Assert.True(Polygon.Contains(turned, corner) || Polygon.DistanceToEdges(turned, corner) < 1e-6);
    }

    [Fact]
    public void Rotating_turns_marks_about_the_picture_centre_and_undo_restores_them()
    {
        var scene = new Scene(200, 100, 1);
        var history = new UndoStack(scene);
        var arrow = ArrowShape.FromDrag(Style, new(100, 50), new(150, 50), false);
        history.Execute(new AddShapesCommand([arrow]));

        history.Execute(new SetRotationCommand(90, cropEdges: false));
        var turned = (ArrowShape)scene.Shapes[0];
        Near(new(100, 50), turned.Start);
        Near(new(100, 100), turned.End); // clockwise on screen
        Assert.Equal(90, scene.Rotation);
        Assert.Equal(new PixelRect(50, -50, 100, 200), scene.CanvasBounds()); // the box around the turned picture

        history.Undo();
        Assert.Equal(arrow, scene.Shapes[0]);
        Assert.Equal(0, scene.Rotation);
    }

    [Fact]
    public void Slider_steps_merge_into_one_undo_step()
    {
        var scene = new Scene(200, 100, 1);
        var history = new UndoStack(scene);
        var rect = RectangleShape.FromDrag(Style, new(10, 10), new(50, 30), false);
        history.Execute(new AddShapesCommand([rect]));
        for (int deg = 1; deg <= 30; deg++)
            history.Execute(new SetRotationCommand(deg, false, "slider"));
        Assert.Equal(Turning.ToRadians(30), ((RectangleShape)scene.Shapes[0]).Angle, 9);
        history.Undo();
        Assert.Equal(rect, scene.Shapes[0]);
        history.Redo();
        Assert.Equal(Turning.ToRadians(30), ((RectangleShape)scene.Shapes[0]).Angle, 9);
    }

    [Fact]
    public void Text_stays_horizontal_and_moves_with_its_centre()
    {
        var text = TextShape.Create(Style, new(150, 40), "ab", new FakeMeasurer());
        var turned = (TextShape)text.Turn(new PointD(100, 50), Math.PI);
        Near(Turning.RotateAbout(text.Frame.Center, new(100, 50), Math.PI), turned.Frame.Center);
        Assert.Equal(text.Size, turned.Size);
    }

    [Fact]
    public void Ellipse_and_dimension_turn_with_the_picture()
    {
        var ellipse = (EllipseShape)EllipseShape.FromDrag(Style, new(0, 0), new(100, 40), false).Turn(new(50, 20), Math.PI / 2);
        var b = ellipse.Bounds;
        Assert.Equal(40, b.Width, 1);
        Assert.Equal(100, b.Height, 1);

        var dim = DimensionShape.Create(Style, new(0, 0), new(100, 30), new(50, -20), DimensionAxis.Horizontal, "", default);
        var turnedDim = (DimensionShape)dim.Turn(new(0, 0), Math.PI / 2);
        Near(new(0, 1), turnedDim.Direction); // horizontal turned a quarter: now points down
        Assert.Equal(dim.Offset, turnedDim.Offset, 9);
    }

    [Fact]
    public void Crop_edges_uses_the_inscribed_area()
    {
        var scene = new Scene(200, 100, 1);
        var history = new UndoStack(scene);
        history.Execute(new AddShapesCommand([RectangleShape.FromDrag(Style, new(-50, -50), new(300, 200), false)])); // marks far outside
        history.Execute(new SetRotationCommand(20, cropEdges: true));
        var size = Turning.InscribedSize(200, 100, Turning.ToRadians(20));
        var canvas = scene.CanvasBounds();
        Assert.InRange(canvas.Width, size.Width - 2, size.Width);   // rounded inward, and marks do not grow it
        Assert.InRange(canvas.Height, size.Height - 2, size.Height);
    }

    [Fact]
    public void North_sign_points_to_turned_north_and_keeps_its_corner()
    {
        var scene = new Scene(200, 100, 1);
        var history = new UndoStack(scene);
        var north = NorthArrowShape.Create(Style, new PointD(180, 30), 0, new FakeMeasurer());
        history.Execute(new AddShapesCommand([north]));
        Near(new(0, -1), north.Direction);
        Assert.False(scene.HasMarks);

        history.Execute(new SetRotationCommand(90, cropEdges: false));
        var turned = (NorthArrowShape)scene.Shapes[0];
        Near(new(1, 0), turned.Direction); // the picture turned clockwise: north now points right
        var area = scene.ImageArea;
        Near(new PointD(area.Right, area.Top) + new PointD(-20, 30), turned.Position);
    }

    [Fact]
    public void Angles_are_normalized()
    {
        Assert.Equal(-90, SetRotationCommand.Normalize(270));
        Assert.Equal(180, SetRotationCommand.Normalize(-180));
        Assert.Equal(10, SetRotationCommand.Normalize(370));
    }
}
