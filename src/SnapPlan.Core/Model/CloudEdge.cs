using SnapPlan.Core.Geometry;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Model;

/// <summary>
/// The revision-cloud edge (SPEC §3.3) around a closed polygon: rectangles, ellipses and outlines whose line type is
/// <see cref="LinePattern.Cloud"/> (SPEC §4).
/// </summary>
public static class CloudEdge
{
    /// <summary>Arc length in DIP (SPEC §3.3: L = 20 px on the capture's monitor, constant).</summary>
    public const double ArcLengthDip = 20;

    /// <summary>The scalloped edge as one closed stroke of outward arcs; empty for a degenerate polygon.</summary>
    public static IReadOnlyList<ShapePart> Parts(IReadOnlyList<PointD> vertices, double arcLength)
    {
        var arcs = RevCloud.Arcs(vertices, arcLength);
        if (arcs.Count == 0)
            return [];
        var segments = arcs.Select(a => (PathSegment)new ArcSegment(a.To, a.Radius, a.Radius, 0, LargeArc: false, a.Clockwise)).ToList();
        return [new StrokePart(new PathGeometry([new PathFigure(arcs[0].From, segments, Closed: true)]))];
    }

    /// <summary>The edge as a polygon (for fill, hit testing and bounds).</summary>
    public static IReadOnlyList<PointD> Outline(IReadOnlyList<PointD> vertices, double arcLength) => RevCloud.Outline(vertices, arcLength);

    public static RectD Bounds(IReadOnlyList<PointD> vertices, double arcLength) => Polygon.Bounds(Outline(vertices, arcLength).Concat(vertices));

    public static bool HitTest(IReadOnlyList<PointD> vertices, double arcLength, PointD p, double reach, bool filled)
    {
        var outline = Outline(vertices, arcLength);
        return (filled && Polygon.Contains(outline, p)) || Polygon.DistanceToEdges(outline, p) <= reach;
    }

    /// <summary>
    /// Vertices on an ellipse, evenly spaced along its perimeter about one <paramref name="arcLength"/> apart, so each
    /// side gets one arc and the scallops are even all round.
    /// </summary>
    public static IReadOnlyList<PointD> EllipseVertices(RectD box, double arcLength)
    {
        const int dense = 360;
        var points = Polygon.Ellipse(box, dense);
        var at = new double[dense + 1];
        for (int i = 1; i <= dense; i++)
            at[i] = at[i - 1] + PointD.Distance(points[i - 1], points[i % dense]);
        double perimeter = at[dense];
        int count = Math.Max(6, (int)Math.Round(perimeter / Math.Max(1e-6, arcLength)));
        var result = new List<PointD>(count);
        int j = 0;
        for (int k = 0; k < count; k++)
        {
            double target = perimeter * k / count;
            while (j < dense - 1 && at[j + 1] < target)
                j++;
            double length = at[j + 1] - at[j];
            double t = length < 1e-12 ? 0 : (target - at[j]) / length;
            var a = points[j];
            var b = points[(j + 1) % dense];
            result.Add(a + (b - a) * t);
        }
        return result;
    }
}
