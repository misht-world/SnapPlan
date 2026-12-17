using SnapPlan.Core.Geometry;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Model;

/// <summary>
/// A highlighter stroke (SPEC §3.8): a wide, semi-transparent freehand line with round ends, drawn under every other
/// mark, without halo or sketch wobble. One stroke is drawn in one pass, so where it crosses itself it does not get
/// darker. No handles: it is moved, copied and restyled as a whole.
/// </summary>
public sealed record HighlighterShape(Guid Id, ShapeStyle Style, IReadOnlyList<PointD> Points) : Shape(Id, Style)
{
    /// <summary>How opaque the highlighter colour is.</summary>
    public const double Opacity = 0.4;

    /// <summary>Widths offered in the style panel, in DIP (default 20).</summary>
    public static IReadOnlyList<double> WidthsDip { get; } = [12, 20, 28];

    public const double DefaultWidthDip = 20;

    public static readonly Color32 DefaultColor = Color32.FromHex("#FACC15");

    /// <summary>A stroke through <paramref name="points"/>, thinned out (points closer than <paramref name="tolerance"/> to the line dropped).</summary>
    public static HighlighterShape Create(ShapeStyle style, IReadOnlyList<PointD> points, double tolerance) =>
        new(Guid.NewGuid(), style, Simplify(points, tolerance));

    /// <summary>The colour as drawn: the style colour at <see cref="Opacity"/>.</summary>
    public Color32 InkColor => Style.Color.WithAlpha((byte)Math.Round(Opacity * 255));

    public PathGeometry Path =>
        Points.Count == 1
            ? PathGeometry.Polyline(Points[0], Points[0] + new PointD(0.01, 0)) // a click: a round dot
            : PathGeometry.Polyline([.. Points]);

    public override RectD Bounds => Polygon.Bounds(Points);

    public override IReadOnlyList<ShapePart> Parts =>
        Points.Count == 0 ? [] : [new StrokePart(Path, CanDash: false) { TakesHalo = false }];

    public override IReadOnlyList<PointD> Handles => [];

    public override bool HitTest(PointD p, double tolerance)
    {
        double reach = tolerance + Style.Width / 2;
        if (Points.Count == 1)
            return PointD.Distance(p, Points[0]) <= reach;
        for (int i = 1; i < Points.Count; i++)
        {
            if (PointD.DistanceToSegment(p, Points[i - 1], Points[i]) <= reach)
                return true;
        }
        return false;
    }

    public override Shape Turn(PointD center, double radians) =>
        this with { Points = Points.Select(q => Turning.RotateAbout(q, center, radians)).ToList() };

    public override Shape Translate(double dx, double dy) =>
        this with { Points = Points.Select(q => new PointD(q.X + dx, q.Y + dy)).ToList() };

    public override Shape MoveHandle(int index, PointD to, bool constrain) => this;

    /// <summary>Ramer–Douglas–Peucker: keeps the ends and every point further than <paramref name="tolerance"/> from the simplified line.</summary>
    public static IReadOnlyList<PointD> Simplify(IReadOnlyList<PointD> points, double tolerance)
    {
        if (points.Count <= 2)
            return points.ToList();
        var keep = new bool[points.Count];
        keep[0] = keep[^1] = true;
        var stack = new Stack<(int From, int To)>();
        stack.Push((0, points.Count - 1));
        while (stack.Count > 0)
        {
            var (from, to) = stack.Pop();
            double worst = -1;
            int index = -1;
            for (int i = from + 1; i < to; i++)
            {
                double d = PointD.DistanceToSegment(points[i], points[from], points[to]);
                if (d > worst)
                {
                    worst = d;
                    index = i;
                }
            }
            if (index >= 0 && worst > tolerance)
            {
                keep[index] = true;
                stack.Push((from, index));
                stack.Push((index, to));
            }
        }
        return points.Where((_, i) => keep[i]).ToList();
    }
}
