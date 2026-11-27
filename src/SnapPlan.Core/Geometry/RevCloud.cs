namespace SnapPlan.Core.Geometry;

/// <summary>
/// Revision cloud geometry (SPEC §3.3). Each edge of the polygon is split separately into
/// n = max(1, round(length / L)) equal chords, so vertices always fall on arc joints and corners stay crisp.
/// Every arc bulges outward, whatever the direction the polygon was drawn in.
/// </summary>
public static class RevCloud
{
    /// <summary>Arc radius relative to its chord: ≈112° arcs, a classic cloud look.</summary>
    public const double RadiusRatio = 0.6;

    public sealed record Arc(PointD From, PointD To, double Radius, bool Clockwise, PointD Apex);

    public static List<Arc> Arcs(IReadOnlyList<PointD> vertices, double arcLength)
    {
        var arcs = new List<Arc>();
        if (vertices.Count < 2 || arcLength <= 0)
            return arcs;

        // On screen (y down), a clockwise polygon has its outside on the left of each edge; an arc drawn
        // clockwise from one chord end to the other bulges to that side.
        bool clockwise = Polygon.IsClockwise(vertices);
        for (int i = 0; i < vertices.Count; i++)
        {
            var a = vertices[i];
            var b = vertices[(i + 1) % vertices.Count];
            double length = PointD.Distance(a, b);
            if (length < 1e-9)
                continue;
            int n = Math.Max(1, (int)Math.Round(length / arcLength));
            var direction = (b - a) * (1 / length);
            var outward = clockwise ? new PointD(direction.Y, -direction.X) : new PointD(-direction.Y, direction.X);
            for (int k = 0; k < n; k++)
            {
                var from = a + (b - a) * ((double)k / n);
                var to = a + (b - a) * ((double)(k + 1) / n);
                double chord = length / n;
                double radius = chord * RadiusRatio;
                double sagitta = radius - Math.Sqrt(radius * radius - chord * chord / 4);
                var apex = (from + to) * 0.5 + outward * sagitta;
                arcs.Add(new Arc(from, to, radius, clockwise, apex));
            }
        }
        return arcs;
    }

    /// <summary>Points along the cloud outline (each arc sampled), for hit testing, bounds and fills.</summary>
    public static List<PointD> Outline(IReadOnlyList<PointD> vertices, double arcLength, int samplesPerArc = 8)
    {
        var points = new List<PointD>();
        foreach (var arc in Arcs(vertices, arcLength))
        {
            // Centre is on the inner side, at distance sqrt(r² − (c/2)²) from the chord midpoint.
            var mid = (arc.From + arc.To) * 0.5;
            var toApex = arc.Apex - mid;
            double sagitta = toApex.Length;
            var outward = sagitta > 1e-12 ? toApex * (1 / sagitta) : new PointD(0, 0);
            var center = arc.Apex - outward * arc.Radius;
            double start = Math.Atan2(arc.From.Y - center.Y, arc.From.X - center.X);
            double end = Math.Atan2(arc.To.Y - center.Y, arc.To.X - center.X);
            // The arcs are minor arcs (radius > chord/2), so the short way round is the one through the apex.
            double sweep = Normalize(end - start);
            for (int s = 0; s < samplesPerArc; s++)
            {
                double angle = start + sweep * s / samplesPerArc;
                points.Add(new PointD(center.X + arc.Radius * Math.Cos(angle), center.Y + arc.Radius * Math.Sin(angle)));
            }
        }
        return points;
    }

    private static double Normalize(double angle)
    {
        while (angle > Math.PI) angle -= 2 * Math.PI;
        while (angle < -Math.PI) angle += 2 * Math.PI;
        return angle;
    }
}
