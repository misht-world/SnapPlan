using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;
using SnapPlan.Core.Rendering;
using SnapPlan.Core.Settings;

namespace SnapPlan.Core.Tests.Geometry;

public class LinePatternsTests
{
    private static readonly PathGeometry Line = PathGeometry.Polyline(new(0, 0), new(100, 0));

    [Fact]
    public void Solid_and_dashed_have_no_marks()
    {
        Assert.Empty(LinePatterns.Marks(Line, LinePattern.Solid, 2));
        Assert.Empty(LinePatterns.Marks(Line, LinePattern.Dashed, 2));
    }

    [Fact]
    public void Dots_sit_on_both_ends_evenly_spaced()
    {
        var dots = LinePatterns.Marks(Line, LinePattern.Dotted, 2);
        Assert.All(dots, d => Assert.True(d.Filled));
        var centres = dots.Select(Centre).Select(c => c.X).ToList();
        Assert.Equal(0, centres[0], 9);
        Assert.Equal(100, centres[^1], 9);
        double step = centres[1] - centres[0];
        Assert.InRange(step, 0.8 * LinePatterns.DotStep(2), 1.2 * LinePatterns.DotStep(2));
        for (int i = 1; i < centres.Count; i++)
            Assert.Equal(step, centres[i] - centres[i - 1], 9);
    }

    [Fact]
    public void Closed_figure_does_not_double_the_seam_dot()
    {
        var square = PathGeometry.Rectangle(new RectD(0, 0, 40, 40));
        var dots = LinePatterns.Marks(square, LinePattern.Dotted, 2).Select(Centre).ToList();
        Assert.Single(dots, c => PointD.Distance(c, new PointD(0, 0)) < 1e-6);
    }

    [Fact]
    public void Chevrons_point_along_the_line_and_stay_on_it()
    {
        var chevrons = LinePatterns.Marks(Line, LinePattern.Chevrons, 2);
        Assert.True(chevrons.Count >= 5);
        foreach (var c in chevrons)
        {
            Assert.False(c.Filled);
            var f = c.Path.Figures[0];
            var a = f.Start;
            var tip = f.Segments[0].To;
            var b = f.Segments[1].To;
            Assert.True(tip.X > a.X && tip.X > b.X);     // ">" toward the end
            Assert.Equal(0, tip.Y, 9);
            Assert.Equal(-a.Y, b.Y, 9);
            Assert.InRange(Math.Min(a.X, b.X), -1e-9, 100);
            Assert.InRange(tip.X, 0, 100 + 1e-9);
        }
    }

    [Fact]
    public void Dash_arrows_are_dashes_with_heads_at_their_ends()
    {
        var marks = LinePatterns.Marks(Line, LinePattern.DashArrows, 2);
        Assert.Equal(0, marks.Count % 2);
        for (int i = 0; i < marks.Count; i += 2)
        {
            var dash = marks[i].Path.Figures[0];
            var head = marks[i + 1].Path.Figures[0];
            var dashEnd = dash.Segments[^1].To;
            Assert.Equal(dashEnd, head.Segments[0].To);   // head tip at the dash end
            Assert.True(dashEnd.X > dash.Start.X);
            Assert.Equal(LinePatterns.ArrowDash(2), dashEnd.X - dash.Start.X, 6);
        }
        // Centred: equal margins at both ends.
        double left = marks[0].Path.Figures[0].Start.X;
        double right = 100 - marks[^2].Path.Figures[0].Segments[^1].To.X;
        Assert.Equal(left, right, 6);
    }

    [Fact]
    public void Marks_follow_curves()
    {
        var arc = new PathGeometry([new PathFigure(new(0, 0), [new ArcSegment(new(100, 0), 50, 50, 0, false, true)], false)]);
        var dots = LinePatterns.Marks(arc, LinePattern.Dotted, 2).Select(Centre).ToList();
        foreach (var d in dots)
            Assert.Equal(50, PointD.Distance(d, new PointD(50, 0)), 0); // on the circle (flattening tolerance)
    }

    [Fact]
    public void Old_dashed_flag_is_read_as_the_dashed_line_type()
    {
        Assert.Equal(LinePattern.Dashed, new StyleSettings { Dashed = true }.ToStyleDip().Line);
        Assert.Equal(LinePattern.Solid, new StyleSettings().ToStyleDip().Line);
        Assert.Equal(LinePattern.Chevrons, StyleSettings.From(StyleDip.Default with { Line = LinePattern.Chevrons }).ToStyleDip().Line);
    }

    private static PointD Centre(PatternMark dot)
    {
        var f = dot.Path.Figures[0];
        var right = f.Segments[0].To;
        return new PointD((f.Start.X + right.X) / 2, f.Start.Y);
    }
}
