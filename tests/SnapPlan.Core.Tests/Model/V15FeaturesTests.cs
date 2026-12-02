using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.Core.Tests.Model;

public class ThreePointRectangleTests
{
    private static readonly ShapeStyle Style = ShapeStyle.Default(1);

    private static void Near(PointD expected, PointD actual) =>
        Assert.True(PointD.Distance(expected, actual) < 1e-9, $"expected {expected}, got {actual}");

    [Fact]
    public void Axis_aligned_three_points_give_the_plain_box()
    {
        var r = RectangleShape.FromThreePoints(Style, new(10, 10), new(110, 10), new(70, 60), square: false);
        var c = r.Corners;
        Near(new(10, 10), c[0]);
        Near(new(110, 10), c[1]);
        Near(new(110, 60), c[2]);
        Near(new(10, 60), c[3]);
    }

    [Fact]
    public void Turned_rectangle_has_the_first_side_and_passes_through_the_third_point()
    {
        // Side from (0,0) to (60,80): length 100 at 53.13°; the third point 20 px off that side.
        var r = RectangleShape.FromThreePoints(Style, new(0, 0), new(60, 80), new(30 - 16, 40 + 12), square: false);
        Assert.Equal(100, r.Rect.Width, 9);
        Assert.Equal(20, r.Rect.Height, 9);
        Assert.Equal(Math.Atan2(80, 60), r.Angle, 9);
        Assert.Contains(r.Corners, c => PointD.Distance(c, new(0, 0)) < 1e-9);
        Assert.Contains(r.Corners, c => PointD.Distance(c, new(60, 80)) < 1e-9);
        Assert.Contains(r.Corners, c => PointD.Distance(c, new(-16, 12)) < 1e-9);
    }

    [Fact]
    public void Square_makes_the_other_side_as_long()
    {
        var r = RectangleShape.FromThreePoints(Style, new(0, 0), new(30, 40), new(-1, 1), square: true);
        Assert.Equal(50, r.Rect.Width, 9);
        Assert.Equal(50, r.Rect.Height, 9);
    }

    [Fact]
    public void Handles_turn_with_the_rectangle_and_move_along_its_sides()
    {
        var r = RectangleShape.FromThreePoints(Style, new(0, 0), new(0, 100), new(-40, 50), square: false); // turned 90°
        var handles = r.Handles;
        Assert.Equal(8, handles.Count);
        Assert.All(r.Corners, c => Assert.Contains(handles, h => PointD.Distance(h, c) < 1e-9));

        // Drag the middle of one long side outward by 10: the other long side stays put, the angle too.
        var before = r.Corners;
        int side = Enumerable.Range(0, 8).Where(i => i % 2 == 1).OrderBy(i => handles[i].X).First(); // the side at x = -40
        var moved = (RectangleShape)r.MoveHandle(side, handles[side] + new PointD(-10, 0), false);
        Assert.Equal(r.Angle, moved.Angle, 9);
        Assert.Equal(50, moved.Rect.Height, 9);
        Assert.Equal(2, moved.Corners.Count(c => before.Any(b => PointD.Distance(b, c) < 1e-9)));
    }

    [Fact]
    public void Turned_rectangle_hits_on_its_sides_and_fills_inside()
    {
        var r = RectangleShape.FromThreePoints(Style with { Fill = FillKind.Solid }, new(0, 0), new(100, 100), new(100, 0), square: false);
        Assert.True(r.HitTest(new(50, 50), 1));            // on the first side
        Assert.True(r.HitTest(new(60, 40), 1));            // inside, filled
        Assert.False(r.HitTest(new(0, 100), 1));           // the other side of the first side
        Assert.Equal(4, r.FillRegion!.Count);
    }

    [Fact]
    public void Drag_rectangles_stay_axis_aligned()
    {
        var r = RectangleShape.FromDrag(Style, new(10, 10), new(50, 40), false);
        Assert.Equal(0, r.Angle);
        Assert.Equal(new RectD(10, 10, 40, 30), r.Bounds);
    }
}

public class OutlineVertexTests
{
    private static readonly PolygonShape Square =
        new(Guid.NewGuid(), ShapeStyle.Default(1), [new(0, 0), new(100, 0), new(100, 100), new(0, 100)]);

    [Fact]
    public void Plus_handles_sit_in_the_middle_of_every_edge()
    {
        Assert.Equal([new(50, 0), new(100, 50), new(50, 100), new(0, 50)], Square.InsertHandles);
    }

    [Fact]
    public void Inserting_puts_the_vertex_after_the_edge_start()
    {
        var five = (PolygonShape)Square.InsertVertex(3, new PointD(-20, 50))!;
        Assert.Equal(5, five.Points.Count);
        Assert.Equal(new PointD(-20, 50), five.Points[4]);
        Assert.Equal(new PointD(-20, 50), five.Handles[4]);
    }

    [Fact]
    public void Removing_keeps_at_least_a_triangle()
    {
        var triangle = (PolygonShape)Square.RemoveVertex(1)!;
        Assert.Equal([new(0, 0), new(100, 100), new(0, 100)], triangle.Points);
        Assert.Null(triangle.RemoveVertex(0));
    }

    [Fact]
    public void Other_shapes_have_no_vertex_editing()
    {
        var rect = RectangleShape.FromDrag(ShapeStyle.Default(1), new(0, 0), new(10, 10), false);
        Assert.Empty(rect.InsertHandles);
        Assert.Null(rect.InsertVertex(0, new(5, 0)));
        Assert.Null(rect.RemoveVertex(0));
        var open = Square with { Closed = false };
        Assert.Empty(open.InsertHandles);
    }
}

public class TextAlignTests
{
    private static TextShape Label(TextAlign align) =>
        TextShape.Create(ShapeStyle.Default(1) with { FontSize = 10, Align = align }, new PointD(100, 50), "abcd", new FakeMeasurer());

    [Fact]
    public void Placed_point_is_the_left_edge_centre_or_right_edge()
    {
        // FakeMeasurer: 4 letters × 6 = 24 wide.
        Assert.Equal(new PointD(100, 50), Label(TextAlign.Left).TextOrigin);
        Assert.Equal(new PointD(88, 50), Label(TextAlign.Center).TextOrigin);
        Assert.Equal(new PointD(76, 50), Label(TextAlign.Right).TextOrigin);
        Assert.Equal(100, Label(TextAlign.Center).Frame.Center.X, 9);
    }

    [Fact]
    public void Text_part_carries_the_alignment_and_block_width()
    {
        var part = Label(TextAlign.Right).Parts.OfType<SnapPlan.Core.Rendering.TextPart>().Single();
        Assert.Equal(TextAlign.Right, part.Align);
        Assert.Equal(24, part.Width, 9);
        Assert.Equal(new PointD(76, 50), part.Origin);
    }

    [Fact]
    public void Alignment_is_remembered()
    {
        var p = SnapPlan.Core.Settings.EditorPreferences.Default
            .WithStyle(ShapeKind.Text, ShapeStyle.Default(1) with { Align = TextAlign.Center }, 1);
        var back = new SnapPlan.Core.Settings.AppSettings().WithPreferences(p).ToPreferences();
        Assert.Equal(TextAlign.Center, back.StyleFor(ShapeKind.Text, 1).Align);
    }
}
