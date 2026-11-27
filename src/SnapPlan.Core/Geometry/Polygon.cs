namespace SnapPlan.Core.Geometry;

/// <summary>Helpers for closed polygons given as vertex lists (the closing edge is implied).</summary>
public static class Polygon
{
    /// <summary>
    /// Shoelace sum in screen coordinates (y down): positive when the vertices run clockwise on screen.
    /// </summary>
    public static double SignedArea(IReadOnlyList<PointD> points)
    {
        double sum = 0;
        for (int i = 0; i < points.Count; i++)
        {
            var a = points[i];
            var b = points[(i + 1) % points.Count];
            sum += a.X * b.Y - b.X * a.Y;
        }
        return sum / 2;
    }

    public static bool IsClockwise(IReadOnlyList<PointD> points) => SignedArea(points) > 0;

    /// <summary>Even-odd point-in-polygon test.</summary>
    public static bool Contains(IReadOnlyList<PointD> points, PointD p)
    {
        bool inside = false;
        for (int i = 0, j = points.Count - 1; i < points.Count; j = i++)
        {
            var a = points[i];
            var b = points[j];
            if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < (b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y) + a.X)
                inside = !inside;
        }
        return inside;
    }

    public static double DistanceToEdges(IReadOnlyList<PointD> points, PointD p, bool closed = true)
    {
        double best = double.MaxValue;
        int edges = closed ? points.Count : points.Count - 1;
        for (int i = 0; i < edges; i++)
            best = Math.Min(best, PointD.DistanceToSegment(p, points[i], points[(i + 1) % points.Count]));
        return best;
    }

    public static RectD Bounds(IEnumerable<PointD> points)
    {
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var p in points)
        {
            minX = Math.Min(minX, p.X);
            minY = Math.Min(minY, p.Y);
            maxX = Math.Max(maxX, p.X);
            maxY = Math.Max(maxY, p.Y);
        }
        return minX > maxX ? default : new RectD(minX, minY, maxX - minX, maxY - minY);
    }

    /// <summary>An ellipse inscribed in <paramref name="box"/>, as a polygon (for hit testing and hatching).</summary>
    public static PointD[] Ellipse(RectD box, int segments = 72)
    {
        var c = box.Center;
        double rx = box.Width / 2, ry = box.Height / 2;
        var points = new PointD[segments];
        for (int i = 0; i < segments; i++)
        {
            double a = 2 * Math.PI * i / segments;
            points[i] = new PointD(c.X + rx * Math.Cos(a), c.Y + ry * Math.Sin(a));
        }
        return points;
    }
}
