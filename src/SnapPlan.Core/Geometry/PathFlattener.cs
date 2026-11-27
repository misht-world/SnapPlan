using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Geometry;

/// <summary>Turns path segments into points (for the sketch effect).</summary>
public static class PathFlattener
{
    /// <summary>
    /// Points along an elliptical arc in SVG endpoint form (SVG 1.1, F.6.5), excluding <paramref name="from"/>.
    /// <paramref name="clockwise"/> is on screen (y down) = SVG sweep-flag 1.
    /// </summary>
    public static List<PointD> Arc(PointD from, ArcSegment arc, int segments)
    {
        var to = arc.To;
        double rx = Math.Abs(arc.RadiusX), ry = Math.Abs(arc.RadiusY);
        if (rx < 1e-9 || ry < 1e-9 || PointD.Distance(from, to) < 1e-9)
            return [to];

        double phi = arc.RotationDegrees * Math.PI / 180, cos = Math.Cos(phi), sin = Math.Sin(phi);
        double dx = (from.X - to.X) / 2, dy = (from.Y - to.Y) / 2;
        double x1 = cos * dx + sin * dy, y1 = -sin * dx + cos * dy;

        double lambda = x1 * x1 / (rx * rx) + y1 * y1 / (ry * ry);
        if (lambda > 1)
        {
            double k = Math.Sqrt(lambda);
            rx *= k;
            ry *= k;
        }

        double num = rx * rx * ry * ry - rx * rx * y1 * y1 - ry * ry * x1 * x1;
        double den = rx * rx * y1 * y1 + ry * ry * x1 * x1;
        double coef = (arc.LargeArc != arc.Clockwise ? 1 : -1) * Math.Sqrt(Math.Max(0, num / den));
        double cxp = coef * rx * y1 / ry, cyp = -coef * ry * x1 / rx;
        double cx = cos * cxp - sin * cyp + (from.X + to.X) / 2;
        double cy = sin * cxp + cos * cyp + (from.Y + to.Y) / 2;

        double theta1 = Math.Atan2((y1 - cyp) / ry, (x1 - cxp) / rx);
        double theta2 = Math.Atan2((-y1 - cyp) / ry, (-x1 - cxp) / rx);
        double delta = theta2 - theta1;
        if (arc.Clockwise && delta < 0) delta += 2 * Math.PI;
        if (!arc.Clockwise && delta > 0) delta -= 2 * Math.PI;

        var points = new List<PointD>(segments);
        for (int i = 1; i <= segments; i++)
        {
            double t = theta1 + delta * i / segments;
            double ct = Math.Cos(t), st = Math.Sin(t);
            points.Add(i == segments ? to : new PointD(cx + rx * cos * ct - ry * sin * st, cy + rx * sin * ct + ry * cos * st));
        }
        return points;
    }

    /// <summary>Points along a cubic Bézier, excluding <paramref name="from"/>.</summary>
    public static List<PointD> Cubic(PointD from, CubicBezierSegment c, int segments)
    {
        var points = new List<PointD>(segments);
        for (int i = 1; i <= segments; i++)
        {
            double t = (double)i / segments, u = 1 - t;
            points.Add(i == segments
                ? c.To
                : from * (u * u * u) + c.Control1 * (3 * u * u * t) + c.Control2 * (3 * u * t * t) + c.To * (t * t * t));
        }
        return points;
    }
}
