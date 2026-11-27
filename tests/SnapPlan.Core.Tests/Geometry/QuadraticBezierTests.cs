using SnapPlan.Core.Geometry;

namespace SnapPlan.Core.Tests.Geometry;

public class QuadraticBezierTests
{
    private static void Near(PointD expected, PointD actual, double eps = 1e-9)
    {
        Assert.True(PointD.Distance(expected, actual) < eps, $"expected {expected}, got {actual}");
    }

    [Theory]
    [InlineData(0, 0, 50, 40, 100, 0)]
    [InlineData(10, 90, 60, 0, 200, 50)]
    [InlineData(0, 0, 50, 0, 100, 0)]
    public void Curve_through_handle_passes_through_it_at_half(double x0, double y0, double mx, double my, double x2, double y2)
    {
        var curve = QuadraticBezier.Through(new PointD(x0, y0), new PointD(mx, my), new PointD(x2, y2));
        Near(new PointD(mx, my), curve.PointAt(0.5));
        Near(new PointD(x0, y0), curve.PointAt(0));
        Near(new PointD(x2, y2), curve.PointAt(1));
    }

    [Fact]
    public void Control_point_formula_matches_spec()
    {
        var curve = QuadraticBezier.Through(new PointD(0, 0), new PointD(50, 40), new PointD(100, 0));
        Near(new PointD(50, 80), curve.C); // C = 2·M − (P0+P2)/2
    }

    [Fact]
    public void Tangent_at_end_points_from_control_to_end()
    {
        var curve = new QuadraticBezier(new PointD(0, 0), new PointD(100, 0), new PointD(100, 100));
        Near(new PointD(0, 1), curve.UnitTangentAt(1));
        Near(new PointD(1, 0), curve.UnitTangentAt(0));
    }

    [Fact]
    public void Degenerate_tangent_falls_back_to_chord()
    {
        var curve = new QuadraticBezier(new PointD(0, 0), new PointD(100, 0), new PointD(100, 0));
        Near(new PointD(1, 0), curve.UnitTangentAt(1));
    }

    [Fact]
    public void Segment_reproduces_the_same_points()
    {
        var curve = QuadraticBezier.Through(new PointD(0, 0), new PointD(40, 60), new PointD(120, 10));
        var part = curve.Segment(0.2, 0.7);
        foreach (double s in new[] { 0, 0.25, 0.5, 1 })
            Near(curve.PointAt(0.2 + s * 0.5), part.PointAt(s), 1e-9);
    }

    [Fact]
    public void Cubic_conversion_is_exact()
    {
        var q = QuadraticBezier.Through(new PointD(0, 0), new PointD(40, 60), new PointD(120, 10));
        var (c1, c2) = q.ToCubic();
        foreach (double t in new[] { 0.1, 0.5, 0.9 })
        {
            double u = 1 - t;
            var cubic = q.P0 * (u * u * u) + c1 * (3 * u * u * t) + c2 * (3 * u * t * t) + q.P2 * (t * t * t);
            Near(q.PointAt(t), cubic, 1e-9);
        }
    }

    [Fact]
    public void Straight_curve_length_and_parameter_by_length()
    {
        var line = QuadraticBezier.Through(new PointD(0, 0), new PointD(50, 0), new PointD(100, 0));
        Assert.Equal(100, line.Length(), 6);
        Assert.Equal(0.25, line.ParameterAtLength(25), 3);
        Assert.Equal(0, line.ParameterAtLength(-5));
        Assert.Equal(1, line.ParameterAtLength(500));
    }

    [Fact]
    public void Distance_to_curve()
    {
        var line = QuadraticBezier.Through(new PointD(0, 0), new PointD(50, 0), new PointD(100, 0));
        Assert.Equal(7, line.DistanceTo(new PointD(40, 7)), 6);
        Assert.Equal(5, line.DistanceTo(new PointD(105, 0)), 6);
    }

    [Theory]
    [InlineData(100, 3, 100, 0)]     // ~1.7° → 0°
    [InlineData(100, 30, 100.85, 27.02)] // ~16.7° → 15°, length 104.4 kept
    [InlineData(-5, 100, 0, 100.12)] // ~92.9° → 90°
    public void Angle_snaps_to_15_degrees_keeping_length(double x, double y, double ex, double ey)
    {
        var snapped = Angles.Snap(new PointD(0, 0), new PointD(x, y));
        Assert.Equal(ex, snapped.X, 1);
        Assert.Equal(ey, snapped.Y, 1);
    }
}
