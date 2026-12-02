using SnapPlan.Core.Model;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Geometry;

/// <summary>One drawn piece of a patterned line: a filled dot, or a short solid stroke (a dash with its head, a chevron).</summary>
public sealed record PatternMark(PathGeometry Path, bool Filled);

/// <summary>
/// Lays dots, dash-arrows "–>" and chevrons "&gt;" out along a path (SPEC §4, line type), following curves and arcs.
/// Sizes grow with the line width. Arrow-like marks point along the path's direction (start → end).
/// Plain dashes are not here: renderers dash a pen themselves (<see cref="ShapeStyle.DashPattern"/>).
/// </summary>
public static class LinePatterns
{
    private const int CurveSamples = 32;

    /// <summary>Dot radius and centre spacing.</summary>
    public static double DotRadius(double width) => Math.Max(1, 0.8 * width);

    public static double DotStep(double width) => 3.5 * width + 2;

    /// <summary>Length of one "–>" (dash + head) and the gap after it.</summary>
    public static double ArrowDash(double width) => 5 * width + 6;

    public static double ArrowGap(double width) => 2.5 * width + 3;

    /// <summary>Length of a chevron arm and the spacing between chevron tips.</summary>
    public static double ChevronArm(double width) => 1.5 * width + 3;

    public static double ChevronStep(double width) => 2.5 * width + 5;

    /// <summary>Arms of arrow heads and chevrons open 45° to each side of the path.</summary>
    private const double ArmAngle = Math.PI / 4;

    public static IReadOnlyList<PatternMark> Marks(PathGeometry path, LinePattern pattern, double width)
    {
        var marks = new List<PatternMark>();
        if (pattern is not (LinePattern.Dotted or LinePattern.DashArrows or LinePattern.Chevrons))
            return marks;
        foreach (var figure in path.Figures)
        {
            var line = new Polyline(Flatten(figure));
            if (line.Length < 1e-6)
                continue;
            switch (pattern)
            {
                case LinePattern.Dotted:
                    AddDots(marks, line, width);
                    break;
                case LinePattern.DashArrows:
                    AddDashArrows(marks, line, width);
                    break;
                case LinePattern.Chevrons:
                    AddChevrons(marks, line, width);
                    break;
            }
        }
        return marks;
    }

    private static void AddDots(List<PatternMark> marks, Polyline line, double width)
    {
        double r = DotRadius(width);
        // Whole number of steps so dots sit on both ends (and do not double up where a closed figure meets itself).
        int count = Math.Max(1, (int)Math.Round(line.Length / DotStep(width)));
        double step = line.Length / count;
        int last = line.Closed ? count - 1 : count;
        for (int i = 0; i <= last; i++)
            marks.Add(new PatternMark(Circle(line.At(i * step).Point, r), Filled: true));
    }

    private static void AddDashArrows(List<PatternMark> marks, Polyline line, double width)
    {
        double dash = ArrowDash(width), gap = ArrowGap(width), arm = ChevronArm(width) * 0.8;
        double period = dash + gap;
        int count = Math.Max(1, (int)Math.Floor((line.Length + gap) / period));
        // Centre the run of dashes on the line.
        double start = (line.Length - (count * period - gap)) / 2;
        for (int i = 0; i < count; i++)
        {
            double from = Math.Max(0, start + i * period);
            double to = Math.Min(line.Length, from + dash);
            var (tip, direction) = line.At(to);
            marks.Add(new PatternMark(PathGeometry.Polyline([.. line.Between(from, to)]), Filled: false));
            marks.Add(new PatternMark(Head(tip, direction, arm), Filled: false));
        }
    }

    private static void AddChevrons(List<PatternMark> marks, Polyline line, double width)
    {
        double step = ChevronStep(width), arm = ChevronArm(width);
        double reach = arm * Math.Cos(ArmAngle);
        // Tips from one arm length in, so the first chevron does not stick out behind the line's start.
        double usable = line.Length - reach;
        int count = Math.Max(1, (int)Math.Floor(usable / step) + 1);
        double first = reach + Math.Max(0, (usable - (count - 1) * step) / 2);
        for (int i = 0; i < count; i++)
        {
            var (tip, direction) = line.At(Math.Min(line.Length, first + i * step));
            marks.Add(new PatternMark(Head(tip, direction, arm), Filled: false));
        }
    }

    /// <summary>An open "&gt;" with its tip at <paramref name="tip"/>, pointing along <paramref name="direction"/>.</summary>
    private static PathGeometry Head(PointD tip, PointD direction, double arm)
    {
        var n = new PointD(-direction.Y, direction.X);
        var back = tip - direction * (arm * Math.Cos(ArmAngle));
        var side = n * (arm * Math.Sin(ArmAngle));
        return PathGeometry.Polyline(back + side, tip, back - side);
    }

    private static PathGeometry Circle(PointD c, double r)
    {
        var left = new PointD(c.X - r, c.Y);
        var right = new PointD(c.X + r, c.Y);
        return new PathGeometry(
        [
            new PathFigure(left,
            [
                new ArcSegment(right, r, r, 0, LargeArc: false, Clockwise: true),
                new ArcSegment(left, r, r, 0, LargeArc: false, Clockwise: true),
            ], Closed: true),
        ]);
    }

    private static (List<PointD> Points, bool Closed) Flatten(PathFigure figure)
    {
        var points = new List<PointD> { figure.Start };
        var current = figure.Start;
        foreach (var segment in figure.Segments)
        {
            switch (segment)
            {
                case ArcSegment arc:
                    points.AddRange(PathFlattener.Arc(current, arc, CurveSamples));
                    break;
                case CubicBezierSegment cubic:
                    points.AddRange(PathFlattener.Cubic(current, cubic, CurveSamples));
                    break;
                default:
                    points.Add(segment.To);
                    break;
            }
            current = segment.To;
        }
        if (figure.Closed && PointD.Distance(points[^1], figure.Start) > 1e-9)
            points.Add(figure.Start);
        return (points, figure.Closed);
    }

    /// <summary>A flattened figure with arc-length lookup.</summary>
    private sealed class Polyline
    {
        private readonly List<PointD> _points;
        private readonly double[] _at; // distance from the start to each point

        public Polyline((List<PointD> Points, bool Closed) figure)
        {
            _points = figure.Points;
            Closed = figure.Closed;
            _at = new double[_points.Count];
            for (int i = 1; i < _points.Count; i++)
                _at[i] = _at[i - 1] + PointD.Distance(_points[i - 1], _points[i]);
        }

        public bool Closed { get; }

        public double Length => _at[^1];

        /// <summary>Point and unit direction at <paramref name="distance"/> from the start.</summary>
        public (PointD Point, PointD Direction) At(double distance)
        {
            int i = Segment(distance);
            var a = _points[i];
            var b = _points[i + 1];
            double length = _at[i + 1] - _at[i];
            double t = length < 1e-12 ? 0 : Math.Clamp((distance - _at[i]) / length, 0, 1);
            var d = b - a;
            double dl = d.Length;
            return (a + d * t, dl < 1e-12 ? new PointD(1, 0) : d * (1 / dl));
        }

        /// <summary>The points of the piece between two distances (following the corners in between).</summary>
        public List<PointD> Between(double from, double to)
        {
            var result = new List<PointD> { At(from).Point };
            for (int i = 1; i < _points.Count - 1; i++)
            {
                if (_at[i] > from && _at[i] < to)
                    result.Add(_points[i]);
            }
            result.Add(At(to).Point);
            return result;
        }

        private int Segment(double distance)
        {
            for (int i = 0; i < _points.Count - 2; i++)
            {
                if (distance <= _at[i + 1])
                    return i;
            }
            return Math.Max(0, _points.Count - 2);
        }
    }
}
