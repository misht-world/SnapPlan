using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;
using SnapPlan.Core.Rendering;
using SnapPlan.Core.Tests.Rendering;

namespace SnapPlan.Core.Tests.Model;

public class ArrowShapeTests
{
    private static readonly ShapeStyle Style = new(ShapeStyle.DefaultColor, 2, LinePattern.Solid, Halo: false, ShapeStyle.HaloWhite);

    private static ArrowShape Straight(double x2 = 100, double y2 = 0, ShapeStyle? style = null) =>
        ArrowShape.FromDrag(style ?? Style, new PointD(0, 0), new PointD(x2, y2), constrain: false);

    [Fact]
    public void Drag_makes_a_straight_arrow_with_mid_on_the_chord()
    {
        var a = Straight(100, 40);
        Assert.True(a.IsStraight);
        Assert.Equal(new PointD(50, 20), a.Mid);
        Assert.Equal([a.Start, a.Mid, a.End], a.Handles);
    }

    [Fact]
    public void Shift_snaps_the_direction()
    {
        var a = ArrowShape.FromDrag(Style, new PointD(0, 0), new PointD(100, 4), constrain: true);
        Assert.Equal(0, a.End.Y, 6);
        Assert.Equal(100.08, a.End.X, 2);
    }

    [Fact]
    public void Mid_handle_bends_the_curve_through_it()
    {
        var bent = (ArrowShape)Straight().MoveHandle(1, new PointD(50, 30), constrain: false);
        Assert.False(bent.IsStraight);
        Assert.True(PointD.Distance(new PointD(50, 30), bent.Curve.PointAt(0.5)) < 1e-9);
    }

    [Fact]
    public void Moving_an_end_keeps_the_bend_relative_to_the_chord()
    {
        var bent = (ArrowShape)Straight().MoveHandle(1, new PointD(50, 20), constrain: false);
        var moved = (ArrowShape)bent.MoveHandle(2, new PointD(200, 0), constrain: false);
        // Chord doubled: mid stays at the middle, the bend scales with the chord.
        Assert.Equal(100, moved.Mid.X, 6);
        Assert.Equal(40, moved.Mid.Y, 6);
    }

    [Fact]
    public void Moving_an_end_with_shift_snaps_around_the_other_end()
    {
        var moved = (ArrowShape)Straight().MoveHandle(2, new PointD(100, 6), constrain: true);
        Assert.Equal(0, moved.End.Y, 6);
    }

    [Fact]
    public void Straightened_puts_mid_back_on_the_chord()
    {
        var bent = (ArrowShape)Straight().MoveHandle(1, new PointD(50, 30), constrain: false);
        Assert.True(bent.Straightened().IsStraight);
    }

    [Fact]
    public void Head_length_grows_with_width()
    {
        Assert.Equal(16, Straight().HeadLength);
        Assert.Equal(28, Straight(style: Style with { Width = 5 }).HeadLength);
    }

    [Fact]
    public void Filled_head_is_a_triangle_pointing_along_the_end_tangent()
    {
        var parts = Straight().Parts;
        Assert.Equal(2, parts.Count);
        var head = Assert.IsType<FillPart>(parts[1]);
        var figure = head.Path.Figures[0];
        Assert.Equal(new PointD(100, 0), figure.Start);              // tip
        Assert.Equal(new PointD(84, 6.4), figure.Segments[0].To);    // base: 16 back, ±0.4·16 across
        Assert.Equal(new PointD(84, -6.4), figure.Segments[1].To);
    }

    [Fact]
    public void Body_is_trimmed_under_a_filled_head_but_not_under_an_open_one()
    {
        var filled = Straight();
        var body = Assert.IsType<StrokePart>(filled.Parts[0]);
        Assert.Equal(100 - 16 * 0.8, body.Path.Figures[0].Segments[0].To.X, 1);

        var open = Straight(style: Style with { Head = ArrowHead.Open });
        Assert.Equal(100, open.Parts[0].Path.Figures[0].Segments[0].To.X, 6);
        var head = Assert.IsType<StrokePart>(open.Parts[1]);
        Assert.False(head.CanDash);
        Assert.False(head.Path.Figures[0].Closed);
    }

    [Fact]
    public void No_head_and_both_ends()
    {
        Assert.Single(Straight(style: Style with { Head = ArrowHead.None }).Parts);
        var both = Straight(style: Style with { BothEnds = true });
        Assert.Equal(3, both.Parts.Count);
        Assert.Equal(new PointD(0, 0), both.Parts[2].Path.Figures[0].Start); // second tip at the start
    }

    [Fact]
    public void Head_follows_the_curve_tangent_not_the_chord()
    {
        var bent = (ArrowShape)Straight().MoveHandle(1, new PointD(50, 40), constrain: false);
        var tip = bent.Parts[1].Path.Figures[0];
        var baseCenter = (tip.Segments[0].To + tip.Segments[1].To) * 0.5;
        var direction = tip.Start - baseCenter;
        var tangent = bent.Curve.UnitTangentAt(1);
        Assert.Equal(tangent.X, direction.X / direction.Length, 6);
        Assert.Equal(tangent.Y, direction.Y / direction.Length, 6);
    }

    [Theory]
    [InlineData(50, 2, true)]    // on the line
    [InlineData(50, 5, false)]
    [InlineData(95, 5, true)]    // inside the head
    [InlineData(-6, 0, false)]
    public void HitTest(double x, double y, bool expected)
    {
        Assert.Equal(expected, Straight().HitTest(new PointD(x, y), 3));
    }

    [Fact]
    public void Bounds_include_the_head()
    {
        var b = Straight().Bounds;
        Assert.Equal(-6.4, b.Top, 6);
        Assert.Equal(6.4, b.Bottom, 6);
    }

    [Fact]
    public void Dashed_arrow_keeps_a_solid_head_and_halo_outlines_everything()
    {
        var scene = new Scene(200, 100, 1.0);
        var arrow = Straight(style: Style with { Line = LinePattern.Dashed, Halo = true }) with { Start = new PointD(10, 50), Mid = new PointD(60, 50), End = new PointD(110, 50) };
        new UndoStack(scene).Execute(new AddShapesCommand([arrow]));
        var r = new RecordingRenderer();

        SceneRenderer.Render(scene, r, scene.CanvasBounds());

        // halo body, halo head, body (dashed), head fill + head outline (solid)
        Assert.Equal(4, r.Strokes.Count);
        Assert.Single(r.Fills);
        Assert.Null(r.Strokes[0].Pen.Dashes);
        Assert.Null(r.Strokes[1].Pen.Dashes);
        Assert.NotNull(r.Strokes[2].Pen.Dashes);
        Assert.Null(r.Strokes[3].Pen.Dashes);
    }
}

public class OpenArrowHeadTests
{
    [Fact]
    public void Open_head_has_a_right_angle_tip()
    {
        var style = new ShapeStyle(ShapeStyle.DefaultColor, 2, LinePattern.Solid, Halo: false, ShapeStyle.HaloWhite, ArrowHead.Open);
        var arrow = ArrowShape.FromDrag(style, new PointD(0, 0), new PointD(100, 0), constrain: false);
        var figure = arrow.Parts[1].Path.Figures[0];
        var left = figure.Start;               // wing end
        var tip = figure.Segments[0].To;
        var right = figure.Segments[1].To;     // other wing end
        var a = left - tip;
        var b = right - tip;
        double cos = (a.X * b.X + a.Y * b.Y) / (a.Length * b.Length);
        Assert.Equal(0, cos, 9);               // 90°
        Assert.Equal(new PointD(100, 0), tip);
        Assert.Equal(100 - 16 * 0.6, left.X, 9);
    }
}
