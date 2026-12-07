using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Tests.Model;

public class DimensionShapeTests
{
    // Font 10 → gap 1.5, overshoot 3, tick half 5; width 2.
    private static readonly ShapeStyle Style = ShapeStyle.Default(1) with { FontSize = 10, Plate = false };

    private static DimensionShape Horizontal(string text = "", ShapeStyle? style = null)
    {
        var s = style ?? Style;
        var size = text.Length == 0 ? new SizeD(0, 12) : new FakeMeasurer().Measure(text, s.FontFamily, s.FontSize);
        return DimensionShape.Create(s, new(0, 0), new(100, 0), new(50, -20), DimensionAxis.Aligned, text, size);
    }

    [Fact]
    public void Dimension_line_passes_through_the_picked_point()
    {
        var d = Horizontal();
        Assert.Equal(new PointD(0, -20), d.D1);
        Assert.Equal(new PointD(100, -20), d.D2);
        Assert.Equal(new PointD(50, -20), d.Middle);
        Assert.Equal(-20, d.Offset, 9);
    }

    [Fact]
    public void Extension_lines_leave_a_gap_at_the_point_and_run_past_the_line()
    {
        var lines = Horizontal().Parts.OfType<StrokePart>().Where(p => !p.CanDash).Select(Ends).ToList();
        Assert.Contains(((0, -1.5), (0, -23)), lines);
        Assert.Contains(((100, -1.5), (100, -23)), lines);
    }

    [Fact]
    public void Ticks_are_at_45_degrees_through_the_line_ends()
    {
        var ticks = Horizontal().Parts.OfType<StrokePart>().Where(p => !p.CanDash).Select(Ends)
            .Where(e => Math.Abs(Math.Abs(e.B.X - e.A.X) - Math.Abs(e.B.Y - e.A.Y)) < 1e-9 && e.A.X != e.B.X).ToList();
        Assert.Equal(2, ticks.Count);
        foreach (var (a, b) in ticks)
        {
            var mid = new PointD((a.X + b.X) / 2, (a.Y + b.Y) / 2);
            Assert.Equal(-20, mid.Y, 9);
            Assert.Equal(10, PointD.Distance(new(a.X, a.Y), new(b.X, b.Y)), 6);
            Assert.True((b.X - a.X) * (b.Y - a.Y) < 0); // "/" on screen
        }
    }

    [Fact]
    public void With_ticks_the_dimension_line_runs_past_the_extension_lines()
    {
        var line = Horizontal().Parts.OfType<StrokePart>().Single(p => p.CanDash);
        Assert.Equal(((-3, -20), (103, -20)), Ends(line));
    }

    [Fact]
    public void Text_sits_centred_in_a_gap_of_the_line()
    {
        var d = Horizontal("1200");
        var frame = d.Frame;
        Assert.Equal(50, frame.Center.X, 9);
        Assert.Equal(-20, frame.Center.Y, 9);
        var pieces = d.Parts.OfType<StrokePart>().Where(p => p.CanDash).Select(Ends).OrderBy(e => e.A.X).ToList();
        Assert.Equal(2, pieces.Count);
        Assert.Equal(frame.Left, pieces[0].B.X, 9);
        Assert.Equal(frame.Right, pieces[1].A.X, 9);
        Assert.Single(d.Parts.OfType<TextPart>());
    }

    [Fact]
    public void Text_wider_than_the_line_hides_it()
    {
        var d = Horizontal("a very long dimension text here");
        Assert.DoesNotContain(d.Parts.OfType<StrokePart>(), p => p.CanDash);
    }

    [Fact]
    public void Arrows_point_outward_at_the_extension_lines()
    {
        var d = Horizontal(style: Style with { DimensionEnd = DimensionEnd.Arrow });
        var heads = d.Parts.OfType<FillPart>().ToList();
        Assert.Equal(2, heads.Count);
        var tips = heads.Select(h => h.Path.Figures[0].Start).ToList();
        Assert.Contains(new PointD(0, -20), tips);
        Assert.Contains(new PointD(100, -20), tips);
    }

    [Fact]
    public void Open_arrows_are_right_angled_vees_opening_inward_with_the_line_to_the_tips()
    {
        var d = Horizontal(style: Style with { DimensionEnd = DimensionEnd.OpenArrow });
        Assert.Empty(d.Parts.OfType<FillPart>());
        var line = d.Parts.OfType<StrokePart>().Single(p => p.CanDash);
        Assert.Equal(((0, -20), (100, -20)), Ends(line));
        var vees = d.Parts.OfType<StrokePart>().Where(p => !p.CanDash && p.Path.Figures[0].Segments.Count == 2).ToList();
        Assert.Equal(2, vees.Count);
        foreach (var v in vees)
        {
            var f = v.Path.Figures[0];
            var a = f.Start;
            var tip = f.Segments[0].To;
            var b = f.Segments[1].To;
            Assert.Equal(0, (a.X - tip.X) * (b.X - tip.X) + (a.Y - tip.Y) * (b.Y - tip.Y), 9); // 90° at the tip
            Assert.Equal(-20, tip.Y, 9);
            Assert.True(tip.X is 0 or 100);
            Assert.True(tip.X == 0 ? a.X > 0 : a.X < 100); // opens inward
        }
    }

    [Fact]
    public void Orthogonal_axis_follows_the_pointer_like_dimlinear()
    {
        PointD a = new(0, 0), b = new(100, 60);
        Assert.Equal(DimensionAxis.Horizontal, DimensionShape.OrthogonalAxis(a, b, new(50, -30)));
        Assert.Equal(DimensionAxis.Vertical, DimensionShape.OrthogonalAxis(a, b, new(140, 30)));
        Assert.Equal(DimensionAxis.Horizontal, DimensionShape.OrthogonalAxis(a, b, new(-10, -10)));
    }

    [Fact]
    public void Vertical_dimension_measures_the_vertical_distance()
    {
        var d = DimensionShape.Create(Style, new(0, 0), new(40, 100), new(80, 50), DimensionAxis.Vertical, "", new SizeD(0, 12));
        Assert.Equal(new PointD(80, 0), d.D1);
        Assert.Equal(new PointD(80, 100), d.D2);
    }

    [Fact]
    public void Aligned_dimension_is_parallel_to_the_points()
    {
        var d = DimensionShape.Create(Style, new(0, 0), new(30, 40), new(-8, 6), DimensionAxis.Aligned, "", new SizeD(0, 12));
        Assert.Equal(10, Math.Abs(d.Offset), 9);
        var dir = d.D2 - d.D1;
        Assert.Equal(50, dir.Length, 9);
        Assert.Equal(0, dir.X * 40 - dir.Y * 30, 9);
    }

    [Fact]
    public void Middle_handle_moves_the_line_and_point_handles_keep_it_in_place()
    {
        var d = Horizontal();
        var moved = (DimensionShape)d.MoveHandle(2, new PointD(70, -40), false);
        Assert.Equal(-40, moved.D1.Y, 9);

        var stretched = (DimensionShape)moved.MoveHandle(1, new PointD(150, 0), false);
        Assert.Equal(-40, stretched.D2.Y, 9);
        Assert.Equal(new PointD(150, -40), stretched.D2);
    }

    [Fact]
    public void Hit_test_and_bounds_cover_lines_and_text()
    {
        var d = Horizontal("1200");
        Assert.True(d.HitTest(new(50, -20), 2));
        Assert.True(d.HitTest(new(0, -10), 2));
        Assert.True(d.HitTest(new(20, -20), 2));
        Assert.False(d.HitTest(new(50, 0), 2));
        Assert.True(d.Bounds.Contains(d.Frame));
        Assert.True(d.Bounds.Contains(new PointD(-2, -20)));
    }

    [Fact]
    public void Translate_moves_everything()
    {
        var d = (DimensionShape)Horizontal("5").Translate(10, 5);
        Assert.Equal(new PointD(10, -15), d.D1);
        Assert.Equal(-20, d.Offset, 9);
    }

    [Fact]
    public void Dimensions_are_drawn_on_top_like_text()
    {
        var rect = RectangleShape.FromDrag(Style, new(0, 0), new(10, 10), false);
        var dim = Horizontal("1");
        Assert.Equal([rect, dim], Scene.InDrawOrder([dim, rect]));
        Assert.Equal(ShapeKind.Dimension, ShapeKinds.Of(dim));
    }

    private static ((double X, double Y) A, (double X, double Y) B) Ends(StrokePart part)
    {
        var f = part.Path.Figures[0];
        var a = f.Start;
        var b = f.Segments[^1].To;
        return ((Math.Round(a.X, 9), Math.Round(a.Y, 9)), (Math.Round(b.X, 9), Math.Round(b.Y, 9)));
    }
}
