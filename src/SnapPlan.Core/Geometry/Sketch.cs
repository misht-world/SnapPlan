using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Geometry;

/// <summary>
/// The hand-drawn "sketch" look (SPEC §4, in the spirit of rough.js): every straight segment becomes slightly bowed
/// strokes with wobbling, overshooting ends; curves get gently jittered. Deterministic: the same path and seed always
/// give the same result, so a sketched mark never "jumps" on redraw.
/// </summary>
public static class Sketch
{
    /// <summary>Base wobble in DIP (scaled by the scene DPI), plus a share of the stroke width.</summary>
    public const double RoughnessDip = 1.0;
    public const double WidthShare = 0.35;

    /// <param name="seed">Per shape (and part), from the shape's id.</param>
    /// <param name="strokeWidth">Stroke width in pixels: thicker lines wobble a little more.</param>
    /// <param name="scale">Scene DPI scale.</param>
    /// <param name="strokes">Passes per segment: 2 for the classic double line, 1 for hatching.</param>
    public static PathGeometry Apply(PathGeometry path, int seed, double strokeWidth, double scale, int strokes = 2)
    {
        var random = new SketchRandom(seed);
        double amplitude = Amplitude(strokeWidth, scale);
        var runs = new List<(bool Straight, List<PointD> Points)>();
        var figures = new List<PathFigure>();

        foreach (var figure in path.Figures)
        {
            runs.Clear();
            var current = figure.Start;
            foreach (var segment in figure.Segments)
            {
                switch (segment)
                {
                    case LineSegment line:
                        runs.Add((true, [current, line.To]));
                        break;
                    case ArcSegment arc:
                        runs.Add((false, [current, .. PathFlattener.Arc(current, arc, Samples(current, arc.To, scale))]));
                        break;
                    case CubicBezierSegment cubic:
                        runs.Add((false, [current, .. PathFlattener.Cubic(current, cubic, Samples(current, cubic.To, scale))]));
                        break;
                }
                current = segment.To;
            }
            if (figure.Closed && PointD.Distance(current, figure.Start) > 1e-6)
                runs.Add((true, [current, figure.Start]));

            for (int pass = 0; pass < strokes; pass++)
            {
                foreach (var (straight, points) in runs)
                {
                    var stroke = straight ? Straight(points[0], points[1], amplitude, random) : Curve(points, amplitude, random);
                    if (stroke is not null)
                        figures.Add(stroke);
                }
            }
        }
        return new PathGeometry(figures);
    }

    /// <summary>The largest sideways wobble used (half of it at the ends, the bow up to this).</summary>
    public static double Amplitude(double strokeWidth, double scale) => RoughnessDip * scale + strokeWidth * WidthShare;

    /// <summary>A bowed cubic from a wobbly, slightly overshooting start to a wobbly end.</summary>
    private static PathFigure? Straight(PointD a, PointD b, double amplitude, SketchRandom random)
    {
        double length = PointD.Distance(a, b);
        if (length < 1e-6)
            return null;
        var direction = (b - a) * (1 / length);
        var normal = new PointD(-direction.Y, direction.X);

        // Short segments wobble less, so small marks stay legible.
        double wobble = Math.Min(amplitude, length * 0.1);
        double overshoot = Math.Min(amplitude * 1.5, length * 0.06);
        var start = a + Jitter(wobble * 0.5, random) - direction * random.Range(0, overshoot);
        var end = b + Jitter(wobble * 0.5, random) + direction * random.Range(0, overshoot);
        double bow = random.Range(-1, 1) * Math.Min(amplitude, length * 0.02 + wobble * 0.5);

        var span = end - start;
        var c1 = start + span * random.Range(0.25, 0.45) + normal * (bow * random.Range(0.6, 1.0));
        var c2 = start + span * random.Range(0.55, 0.75) + normal * (bow * random.Range(0.6, 1.0));
        return new PathFigure(start, [new CubicBezierSegment(c1, c2, end)], Closed: false);
    }

    /// <summary>A curve through jittered samples, smoothed (Catmull-Rom → cubic Béziers).</summary>
    private static PathFigure? Curve(List<PointD> points, double amplitude, SketchRandom random)
    {
        if (points.Count < 2)
            return null;
        var p = points.Select(q => q + Jitter(amplitude * 0.5, random)).ToList();
        var segments = new List<PathSegment>(p.Count - 1);
        for (int i = 0; i < p.Count - 1; i++)
        {
            var before = p[Math.Max(0, i - 1)];
            var after = p[Math.Min(p.Count - 1, i + 2)];
            var c1 = p[i] + (p[i + 1] - before) * (1.0 / 6);
            var c2 = p[i + 1] - (after - p[i]) * (1.0 / 6);
            segments.Add(new CubicBezierSegment(c1, c2, p[i + 1]));
        }
        return new PathFigure(p[0], segments, Closed: false);
    }

    /// <summary>Samples for a curved segment: one every ~8 DIP of chord, 3–48.</summary>
    private static int Samples(PointD from, PointD to, double scale) =>
        Math.Clamp((int)Math.Round(PointD.Distance(from, to) / (8 * scale)) + 2, 3, 48);

    private static PointD Jitter(double radius, SketchRandom random) =>
        new(random.Range(-radius, radius), random.Range(-radius, radius));
}

/// <summary>A tiny seeded generator (mulberry32): the same sequence on every machine and runtime.</summary>
public sealed class SketchRandom(int seed)
{
    private uint _state = unchecked((uint)seed);

    public double Next()
    {
        uint t = _state += 0x6D2B79F5;
        t = (t ^ (t >> 15)) * (t | 1);
        t ^= t + (t ^ (t >> 7)) * (t | 61);
        return ((t ^ (t >> 14)) >> 0) / 4294967296.0;
    }

    public double Range(double min, double max) => min + (max - min) * Next();
}
