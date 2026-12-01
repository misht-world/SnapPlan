using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.Core.Tests.Model;

public class RectangleShapeTests
{
    private static readonly ShapeStyle Style = new(ShapeStyle.DefaultColor, 2, LinePattern.Solid, Halo: false, ShapeStyle.HaloWhite);

    private static RectangleShape Rect(double x, double y, double w, double h) => new(Guid.NewGuid(), Style, new RectD(x, y, w, h));

    [Fact]
    public void FromDrag_normalizes_and_squares()
    {
        var free = RectangleShape.FromDrag(Style, new PointD(50, 40), new PointD(10, 10), square: false);
        Assert.Equal(new RectD(10, 10, 40, 30), free.Rect);

        var square = RectangleShape.FromDrag(Style, new PointD(10, 10), new PointD(50, 25), square: true);
        Assert.Equal(new RectD(10, 10, 40, 40), square.Rect);

        var squareUpLeft = RectangleShape.FromDrag(Style, new PointD(50, 50), new PointD(40, 20), square: true);
        Assert.Equal(new RectD(20, 20, 30, 30), squareUpLeft.Rect);
    }

    [Theory]
    [InlineData(100, 100, true)]   // corner
    [InlineData(150, 101, true)]   // top edge (stroke + tolerance)
    [InlineData(150, 104, true)]   // 4 = 1 (half stroke) + 3 (tolerance)
    [InlineData(150, 105, false)]
    [InlineData(150, 150, false)]  // inside: outline only, no fill yet
    [InlineData(201, 150, true)]   // right edge
    public void HitTest_hits_the_outline(double x, double y, bool expected)
    {
        Assert.Equal(expected, Rect(100, 100, 100, 100).HitTest(new PointD(x, y), 3));
    }

    [Fact]
    public void Handles_are_corners_and_edge_midpoints_in_order()
    {
        var h = Rect(0, 0, 100, 50).Handles;
        Assert.Equal(
            [new(0, 0), new(50, 0), new(100, 0), new(100, 25), new(100, 50), new(50, 50), new(0, 50), new(0, 25)],
            h);
    }

    [Fact]
    public void Corner_handle_keeps_opposite_corner()
    {
        var r = (RectangleShape)Rect(0, 0, 100, 50).MoveHandle(0, new PointD(20, 10), constrain: false);
        Assert.Equal(new RectD(20, 10, 80, 40), r.Rect);
    }

    [Fact]
    public void Corner_handle_with_shift_makes_square()
    {
        var r = (RectangleShape)Rect(0, 0, 100, 50).MoveHandle(4, new PointD(80, 30), constrain: true);
        Assert.Equal(new RectD(0, 0, 80, 80), r.Rect);
    }

    [Fact]
    public void Edge_handle_moves_one_side_and_can_flip()
    {
        var right = (RectangleShape)Rect(0, 0, 100, 50).MoveHandle(3, new PointD(140, 999), constrain: false);
        Assert.Equal(new RectD(0, 0, 140, 50), right.Rect);

        var flipped = (RectangleShape)Rect(0, 0, 100, 50).MoveHandle(7, new PointD(130, 0), constrain: false);
        Assert.Equal(new RectD(100, 0, 30, 50), flipped.Rect);
    }

    [Fact]
    public void Translate_keeps_id_and_size()
    {
        var a = Rect(10, 10, 20, 20);
        var b = (RectangleShape)a.Translate(5, -3);
        Assert.Equal(a.Id, b.Id);
        Assert.Equal(new RectD(15, 7, 20, 20), b.Rect);
    }

    [Fact]
    public void VisualBounds_include_half_stroke()
    {
        Assert.Equal(new RectD(9, 9, 22, 22), Rect(10, 10, 20, 20).VisualBounds);
    }

    [Fact]
    public void Dashed_style_has_pattern_proportional_to_width()
    {
        Assert.Null(Style.DashPattern);
        Assert.Equal([12.0, 9.0], (Style with { Width = 3, Line = LinePattern.Dashed }).DashPattern);
    }
}
