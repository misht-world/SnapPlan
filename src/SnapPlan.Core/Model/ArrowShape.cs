using SnapPlan.Core.Geometry;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Model;

/// <summary>
/// A curved arrow (SPEC §3.1): a quadratic Bézier from <see cref="Start"/> to <see cref="End"/> that passes
/// through <see cref="Mid"/> (the bend handle). Handles: 0 = start, 1 = mid, 2 = end.
/// </summary>
public sealed record ArrowShape(Guid Id, ShapeStyle Style, PointD Start, PointD Mid, PointD End) : Shape(Id, Style)
{
    /// <summary>Head width as a fraction of its length.</summary>
    private const double HeadWidthRatio = 0.8;

    /// <summary>Depth of the open "V" relative to <see cref="HeadLength"/>; its wings are then ≈0.85 of it.</summary>
    private const double OpenHeadLengthRatio = 0.6;

    /// <summary>
    /// An arrow from a drag; with <paramref name="constrain"/> the angle snaps to 15°. <paramref name="bend"/> (see
    /// <see cref="Bend"/>) repeats the last arrow's curve; null = straight.
    /// </summary>
    public static ArrowShape FromDrag(ShapeStyle style, PointD start, PointD end, bool constrain, PointD? bend = null)
    {
        var e = constrain ? Angles.Snap(start, end) : end;
        var mid = bend is { } b ? FromChordCoordinates(start, e, b.X, b.Y) : Midpoint(start, e);
        return new ArrowShape(Guid.NewGuid(), style, start, mid, e);
    }

    /// <summary>The bend as the mid point's position along (X) and across (Y) the chord, in chord lengths.</summary>
    public PointD Bend
    {
        get
        {
            var (u, v) = ChordCoordinates(Start, End, Mid);
            return new PointD(u, v);
        }
    }

    public QuadraticBezier Curve => QuadraticBezier.Through(Start, Mid, End);

    /// <summary>Arrowhead length in pixels: grows with the line width (SPEC §3.1).</summary>
    public double HeadLength => 8 + 4 * Style.Width;

    public bool IsStraight => PointD.Distance(Mid, Midpoint(Start, End)) < 1e-6;

    private bool HeadAtEnd => Style.Head != ArrowHead.None;

    private bool HeadAtStart => Style.Head != ArrowHead.None && Style.BothEnds;

    public override IReadOnlyList<ShapePart> Parts
    {
        get
        {
            var curve = Curve;
            var parts = new List<ShapePart>(3);

            // Under a filled head the line stops at the head's base, so its round cap never pokes past the tip.
            double trim = Style.Head == ArrowHead.Filled ? HeadLength * 0.8 : 0;
            double length = curve.Length();
            double t0 = HeadAtStart && trim > 0 ? curve.ParameterAtLength(trim) : 0;
            double t1 = HeadAtEnd && trim > 0 ? curve.ParameterAtLength(length - trim) : 1;
            if (t1 > t0)
            {
                var body = curve.Segment(t0, t1);
                var (c1, c2) = body.ToCubic();
                parts.Add(new StrokePart(new PathGeometry(
                    [new PathFigure(body.P0, [new CubicBezierSegment(c1, c2, body.P2)], Closed: false)])));
            }

            if (HeadAtEnd)
                parts.Add(HeadPart(End, curve.UnitTangentAt(1)));
            if (HeadAtStart)
                parts.Add(HeadPart(Start, curve.UnitTangentAt(0) * -1));
            return parts;
        }
    }

    public override RectD Bounds
    {
        get
        {
            var bounds = Curve.Bounds();
            foreach (var p in HeadPoints())
                bounds = bounds.Union(new RectD(p.X, p.Y, 0, 0));
            return bounds;
        }
    }

    public override IReadOnlyList<PointD> Handles => [Start, Mid, End];

    public override bool HitTest(PointD p, double tolerance)
    {
        double reach = tolerance + Style.Width / 2;
        if (Curve.DistanceTo(p) <= reach)
            return true;
        foreach (var (tip, left, right) in Heads())
        {
            if (PointInTriangle(p, tip, left, right)
                || PointD.DistanceToSegment(p, tip, left) <= reach
                || PointD.DistanceToSegment(p, tip, right) <= reach)
                return true;
        }
        return false;
    }

    public override Shape Turn(PointD center, double radians) => this with
    {
        Start = Turning.RotateAbout(Start, center, radians),
        Mid = Turning.RotateAbout(Mid, center, radians),
        End = Turning.RotateAbout(End, center, radians),
    };

    public override Shape Translate(double dx, double dy)
    {
        var d = new PointD(dx, dy);
        return this with { Start = Start + d, Mid = Mid + d, End = End + d };
    }

    /// <param name="constrain">Moving an end with Shift snaps the arrow's direction to 15°.</param>
    public override Shape MoveHandle(int index, PointD to, bool constrain)
    {
        switch (index)
        {
            case 1:
                return this with { Mid = to };
            case 0 or 2:
                // Keep the bend relative to the chord, so moving an end reshapes the arc instead of kinking it.
                var (u, v) = ChordCoordinates(Start, End, Mid);
                var start = index == 0 ? (constrain ? Angles.Snap(End, to) : to) : Start;
                var end = index == 2 ? (constrain ? Angles.Snap(Start, to) : to) : End;
                return this with { Start = start, End = end, Mid = FromChordCoordinates(start, end, u, v) };
            default:
                throw new ArgumentOutOfRangeException(nameof(index), index, null);
        }
    }

    /// <summary>The same arrow without a bend.</summary>
    public ArrowShape Straightened() => this with { Mid = Midpoint(Start, End) };

    private ShapePart HeadPart(PointD tip, PointD direction)
    {
        var (t, l, r) = HeadTriangle(tip, direction);
        return Style.Head == ArrowHead.Filled
            ? new FillPart(PathGeometry.Polygon(t, l, r))
            : new StrokePart(PathGeometry.Polyline(l, t, r), CanDash: false);
    }

    private (PointD Tip, PointD Left, PointD Right) HeadTriangle(PointD tip, PointD direction)
    {
        // Filled: a slim triangle. Open: a blunter "V" with a 90° tip (each wing at 45°), a bit shorter.
        bool open = Style.Head == ArrowHead.Open;
        double length = open ? HeadLength * OpenHeadLengthRatio : HeadLength;
        double half = open ? length : length * HeadWidthRatio / 2;
        var normal = new PointD(-direction.Y, direction.X);
        var baseCenter = tip - direction * length;
        return (tip, baseCenter + normal * half, baseCenter - normal * half);
    }

    private IEnumerable<(PointD Tip, PointD Left, PointD Right)> Heads()
    {
        var curve = Curve;
        if (HeadAtEnd)
            yield return HeadTriangle(End, curve.UnitTangentAt(1));
        if (HeadAtStart)
            yield return HeadTriangle(Start, curve.UnitTangentAt(0) * -1);
    }

    private IEnumerable<PointD> HeadPoints() =>
        Heads().SelectMany(h => new[] { h.Tip, h.Left, h.Right });

    private static PointD Midpoint(PointD a, PointD b) => (a + b) * 0.5;

    /// <summary>Mid as fractions of the chord: along it (u) and across it (v).</summary>
    private static (double U, double V) ChordCoordinates(PointD start, PointD end, PointD mid)
    {
        var d = end - start;
        double lengthSquared = d.X * d.X + d.Y * d.Y;
        if (lengthSquared < 1e-12)
            return (0.5, 0);
        var w = mid - start;
        return ((w.X * d.X + w.Y * d.Y) / lengthSquared, (d.X * w.Y - d.Y * w.X) / lengthSquared);
    }

    private static PointD FromChordCoordinates(PointD start, PointD end, double u, double v)
    {
        var d = end - start;
        var perpendicular = new PointD(-d.Y, d.X);
        return start + d * u + perpendicular * v;
    }

    private static bool PointInTriangle(PointD p, PointD a, PointD b, PointD c)
    {
        static double Cross(PointD o, PointD x, PointD y) => (x.X - o.X) * (y.Y - o.Y) - (x.Y - o.Y) * (y.X - o.X);
        double d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
        bool negative = d1 < 0 || d2 < 0 || d3 < 0, positive = d1 > 0 || d2 > 0 || d3 > 0;
        return !(negative && positive);
    }
}
