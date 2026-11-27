using SnapPlan.Core.Geometry;

namespace SnapPlan.Core.Tests.Geometry;

public class PolygonTests
{
    private static readonly PointD[] SquareCw = [new(0, 0), new(100, 0), new(100, 100), new(0, 100)];

    [Fact]
    public void Orientation_on_screen()
    {
        Assert.True(Polygon.IsClockwise(SquareCw));
        Assert.False(Polygon.IsClockwise(SquareCw.Reverse().ToArray()));
        Assert.Equal(10000, Math.Abs(Polygon.SignedArea(SquareCw)));
    }

    [Theory]
    [InlineData(50, 50, true)]
    [InlineData(150, 50, false)]
    [InlineData(-1, 50, false)]
    public void Contains(double x, double y, bool expected)
    {
        Assert.Equal(expected, Polygon.Contains(SquareCw, new PointD(x, y)));
    }

    [Fact]
    public void Distance_to_edges_open_and_closed()
    {
        Assert.Equal(10, Polygon.DistanceToEdges(SquareCw, new PointD(-10, 50)));
        Assert.Equal(10, Polygon.DistanceToEdges(SquareCw, new PointD(-10, 50), closed: true));
        Assert.True(Polygon.DistanceToEdges(SquareCw, new PointD(-10, 50), closed: false) > 10);
    }

    [Fact]
    public void Ellipse_polygon_lies_on_the_ellipse()
    {
        var box = new RectD(0, 0, 200, 100);
        foreach (var p in Polygon.Ellipse(box))
        {
            double nx = (p.X - 100) / 100, ny = (p.Y - 50) / 50;
            Assert.Equal(1, nx * nx + ny * ny, 9);
        }
    }
}

public class HatchTests
{
    private static readonly PointD[] Square = [new(0, 0), new(100, 0), new(100, 100), new(0, 100)];

    [Fact]
    public void Lines_are_at_45_degrees_as_slash_and_inside()
    {
        var lines = Hatch.Ansi31(Square, 8);
        Assert.NotEmpty(lines);
        foreach (var (a, b) in lines)
        {
            Assert.Equal(a.X + a.Y, b.X + b.Y, 6);                 // x + y = c → "/" with y down
            Assert.True(Polygon.Contains(Square, (a + b) * 0.5));  // the middle is inside
        }
    }

    [Fact]
    public void Spacing_is_the_step_perpendicular_to_the_lines()
    {
        var lines = Hatch.Ansi31(Square, 8);
        var cs = lines.Select(l => l.From.X + l.From.Y).Distinct().OrderBy(c => c).ToList();
        for (int i = 1; i < cs.Count; i++)
            Assert.Equal(8, (cs[i] - cs[i - 1]) / Math.Sqrt(2), 6);
        Assert.InRange(cs.Count, 16, 18); // 100·√2 / 8 ≈ 17.7 lines across the square
    }

    [Fact]
    public void Concave_polygon_gets_split_segments()
    {
        // A "U": lines crossing both arms produce two segments on the same line.
        PointD[] u = [new(0, 0), new(30, 0), new(30, 70), new(70, 70), new(70, 0), new(100, 0), new(100, 100), new(0, 100)];
        var lines = Hatch.Ansi31(u, 5);
        Assert.Contains(lines.GroupBy(l => Math.Round(l.From.X + l.From.Y, 6)), g => g.Count() == 2);
        Assert.All(lines, l => Assert.True(Polygon.Contains(u, (l.From + l.To) * 0.5)));
    }

    [Fact]
    public void Degenerate_input_gives_nothing()
    {
        Assert.Empty(Hatch.Ansi31([new(0, 0), new(10, 10)], 8));
        Assert.Empty(Hatch.Ansi31(Square, 0));
    }
}

public class RevCloudTests
{
    private static readonly PointD[] Rect = [new(0, 0), new(200, 0), new(200, 90), new(0, 90)];

    [Fact]
    public void Each_side_is_split_into_equal_arcs_of_about_L()
    {
        var arcs = RevCloud.Arcs(Rect, 20);
        // 200/20 = 10 per long side; 90/20 = 4.5 → round to 4 (banker's) or 5: per spec n = round(length / L).
        int shortSide = (int)Math.Round(90 / 20.0);
        Assert.Equal(2 * 10 + 2 * shortSide, arcs.Count);
        var top = arcs.Take(10).Select(a => PointD.Distance(a.From, a.To)).ToList();
        Assert.All(top, c => Assert.Equal(20, c, 9));
    }

    [Fact]
    public void Vertices_fall_on_arc_joints()
    {
        var arcs = RevCloud.Arcs(Rect, 20);
        var joints = arcs.Select(a => a.From).ToHashSet();
        Assert.All(Rect, v => Assert.Contains(v, joints));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Arcs_bulge_outward_in_both_directions(bool reversed)
    {
        var vertices = reversed ? Rect.Reverse().ToArray() : Rect;
        foreach (var arc in RevCloud.Arcs(vertices, 20))
            Assert.False(Polygon.Contains(Rect, arc.Apex), $"apex {arc.Apex} is inside");
    }

    [Fact]
    public void Short_edge_still_gets_one_arc()
    {
        PointD[] tri = [new(0, 0), new(5, 0), new(0, 5)];
        Assert.Equal(3, RevCloud.Arcs(tri, 20).Count);
    }

    [Fact]
    public void Outline_samples_lie_on_their_arcs_and_outside()
    {
        var arcs = RevCloud.Arcs(Rect, 20);
        var outline = RevCloud.Outline(Rect, 20, samplesPerArc: 8);
        Assert.Equal(arcs.Count * 8, outline.Count);
        // Samples between the chord ends are outside the polygon or on its boundary.
        Assert.All(outline, p => Assert.True(!Polygon.Contains(Rect, p) || Polygon.DistanceToEdges(Rect, p) < 1e-6));
    }
}
