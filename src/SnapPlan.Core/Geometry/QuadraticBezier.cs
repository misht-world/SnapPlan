namespace SnapPlan.Core.Geometry;

/// <summary>A quadratic Bézier curve P0 → (control C) → P2.</summary>
public readonly record struct QuadraticBezier(PointD P0, PointD C, PointD P2)
{
    /// <summary>
    /// The curve that passes through <paramref name="mid"/> at t = 0.5 (SPEC §3.1):
    /// B(0.5) = (P0 + 2C + P2) / 4 = M  ⇒  C = 2·M − (P0 + P2) / 2.
    /// </summary>
    public static QuadraticBezier Through(PointD start, PointD mid, PointD end) =>
        new(start, mid * 2 - (start + end) * 0.5, end);

    public PointD PointAt(double t)
    {
        double u = 1 - t;
        return P0 * (u * u) + C * (2 * u * t) + P2 * (t * t);
    }

    /// <summary>Derivative B'(t) (not normalized).</summary>
    public PointD DerivativeAt(double t) => (C - P0) * (2 * (1 - t)) + (P2 - C) * (2 * t);

    /// <summary>Unit tangent at <paramref name="t"/>, falling back to the chord when the derivative vanishes.</summary>
    public PointD UnitTangentAt(double t)
    {
        var d = DerivativeAt(t);
        if (d.Length < 1e-9)
            d = P2 - P0;
        double len = d.Length;
        return len < 1e-9 ? new PointD(1, 0) : d * (1 / len);
    }

    /// <summary>The part of the curve for t in [t0, t1], as a quadratic Bézier (blossoming).</summary>
    public QuadraticBezier Segment(double t0, double t1)
    {
        var (p0, c, p2) = (P0, C, P2);
        PointD Blossom(double a, double b) =>
            p0 * ((1 - a) * (1 - b)) + c * ((1 - a) * b + a * (1 - b)) + p2 * (a * b);
        return new QuadraticBezier(Blossom(t0, t0), Blossom(t0, t1), Blossom(t1, t1));
    }

    /// <summary>Exact conversion to a cubic: control points (C1, C2).</summary>
    public (PointD C1, PointD C2) ToCubic() => (P0 + (C - P0) * (2.0 / 3), P2 + (C - P2) * (2.0 / 3));

    /// <summary>Polyline approximation with <paramref name="segments"/> equal-t steps.</summary>
    public PointD[] Flatten(int segments = 32)
    {
        var points = new PointD[segments + 1];
        for (int i = 0; i <= segments; i++)
            points[i] = PointAt((double)i / segments);
        return points;
    }

    public double DistanceTo(PointD p, int segments = 32)
    {
        var pts = Flatten(segments);
        double best = double.MaxValue;
        for (int i = 0; i < segments; i++)
            best = Math.Min(best, PointD.DistanceToSegment(p, pts[i], pts[i + 1]));
        return best;
    }

    /// <summary>Approximate arc length.</summary>
    public double Length(int segments = 32)
    {
        var pts = Flatten(segments);
        double total = 0;
        for (int i = 0; i < segments; i++)
            total += PointD.Distance(pts[i], pts[i + 1]);
        return total;
    }

    /// <summary>
    /// The parameter t at which the arc length from the start reaches <paramref name="distance"/> (clamped to [0, 1]),
    /// found on a fine polyline: precise enough for trimming the stroke under an arrowhead.
    /// </summary>
    public double ParameterAtLength(double distance, int segments = 64)
    {
        if (distance <= 0)
            return 0;
        var pts = Flatten(segments);
        double walked = 0;
        for (int i = 0; i < segments; i++)
        {
            double step = PointD.Distance(pts[i], pts[i + 1]);
            if (walked + step >= distance)
                return (i + (step > 0 ? (distance - walked) / step : 0)) / segments;
            walked += step;
        }
        return 1;
    }

    public RectD Bounds(int segments = 32)
    {
        var pts = Flatten(segments);
        double minX = pts.Min(p => p.X), minY = pts.Min(p => p.Y);
        return new RectD(minX, minY, pts.Max(p => p.X) - minX, pts.Max(p => p.Y) - minY);
    }
}

public static class Angles
{
    /// <summary>
    /// Snaps <paramref name="p"/> around <paramref name="origin"/> to the nearest multiple of <paramref name="stepDegrees"/>,
    /// keeping its distance (Shift-constrained drawing, SPEC §5).
    /// </summary>
    public static PointD Snap(PointD origin, PointD p, double stepDegrees = 15)
    {
        var d = p - origin;
        double length = d.Length;
        if (length < 1e-9)
            return p;
        double step = stepDegrees * Math.PI / 180;
        double angle = Math.Round(Math.Atan2(d.Y, d.X) / step) * step;
        return new PointD(origin.X + Math.Cos(angle) * length, origin.Y + Math.Sin(angle) * length);
    }
}
