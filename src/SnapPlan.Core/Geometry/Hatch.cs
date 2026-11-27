namespace SnapPlan.Core.Geometry;

/// <summary>
/// ANSI31 hatch (SPEC §3.4): parallel lines at 45° ("/" on screen) clipped to a polygon, <c>step</c> pixels apart
/// (measured perpendicular to the lines). The spacing is in image pixels, so it looks the same on any capture.
/// </summary>
public static class Hatch
{
    public static List<(PointD From, PointD To)> Ansi31(IReadOnlyList<PointD> polygon, double step)
    {
        var segments = new List<(PointD, PointD)>();
        if (polygon.Count < 3 || step <= 0)
            return segments;

        // Lines x + y = c ("/" with y pointing down); consecutive c differ by step·√2 for a perpendicular gap of step.
        double cStep = step * Math.Sqrt(2);
        double cMin = polygon.Min(p => p.X + p.Y), cMax = polygon.Max(p => p.X + p.Y);
        var hits = new List<PointD>();

        // Anchor the family at c = 0 so hatches of neighbouring shapes line up.
        for (double c = Math.Ceiling(cMin / cStep) * cStep; c <= cMax; c += cStep)
        {
            hits.Clear();
            for (int i = 0; i < polygon.Count; i++)
            {
                var a = polygon[i];
                var b = polygon[(i + 1) % polygon.Count];
                double fa = a.X + a.Y - c, fb = b.X + b.Y - c;
                // Half-open rule so a line through a vertex is counted once.
                if ((fa < 0 && fb >= 0) || (fb < 0 && fa >= 0))
                {
                    double t = fa / (fa - fb);
                    hits.Add(a + (b - a) * t);
                }
            }
            hits.Sort((p, q) => p.X.CompareTo(q.X));
            for (int k = 0; k + 1 < hits.Count; k += 2)
                segments.Add((hits[k], hits[k + 1]));
        }
        return segments;
    }
}
