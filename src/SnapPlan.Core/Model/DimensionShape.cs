using SnapPlan.Core.Geometry;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Model;

/// <summary>Direction a dimension measures along (SPEC §3.7).</summary>
public enum DimensionAxis
{
    /// <summary>Parallel to the line between the two points.</summary>
    Aligned,
    Horizontal,
    Vertical,
}

/// <summary>
/// A linear dimension (SPEC §3.7): two measured points <see cref="P1"/>, <see cref="P2"/>, extension lines from
/// them to a dimension line set <see cref="Offset"/> pixels away from <see cref="P1"/> (along the normal of the
/// axis), ticks / arrows / dots at its ends, and a manually typed text centred on it in a gap of the line.
/// The text stays horizontal. Handles: 0 = P1, 1 = P2, 2 = middle of the dimension line (sets the offset).
/// </summary>
public sealed record DimensionShape(
    Guid Id, ShapeStyle Style, PointD P1, PointD P2, double Offset, DimensionAxis Axis, string Text, SizeD Size, double AxisTurn = 0) : Shape(Id, Style)
{
    /// <summary>Gap between a measured point and its extension line, relative to the font size (≈2 DIP at 14).</summary>
    public const double ExtensionGapRatio = 0.15;

    /// <summary>How far extension lines (and, with ticks, the dimension line) run past, relative to the font size (≈4 DIP).</summary>
    public const double OvershootRatio = 0.3;

    /// <summary>Half the length of a 45° tick, relative to the font size (a tick ≈ 14 DIP long at 14).</summary>
    public const double TickRatio = 0.5;

    /// <summary>Measuring direction (unit vector).</summary>
    public PointD Direction => Axis switch
    {
        // Horizontal / vertical as drawn, turned with the picture when it was rotated (AxisTurn).
        DimensionAxis.Horizontal => Turning.Rotate(new PointD(1, 0), AxisTurn),
        DimensionAxis.Vertical => Turning.Rotate(new PointD(0, 1), AxisTurn),
        _ => Unit(P2 - P1) ?? new PointD(1, 0),
    };

    /// <summary>Normal of the measuring direction: the side the dimension line is offset to.</summary>
    public PointD Normal
    {
        get
        {
            var d = Direction;
            return new PointD(-d.Y, d.X);
        }
    }

    /// <summary>Start of the dimension line (on the extension line from <see cref="P1"/>).</summary>
    public PointD D1 => P1 + Normal * Offset;

    /// <summary>End of the dimension line (on the extension line from <see cref="P2"/>).</summary>
    public PointD D2 => P2 + Normal * (Offset - Dot(P2 - P1, Normal));

    public PointD Middle => (D1 + D2) * 0.5;

    /// <summary>Top-left of the text block, centred on the dimension line.</summary>
    public PointD TextPosition => new(Middle.X - Size.Width / 2, Middle.Y - Size.Height / 2);

    public RectD Frame => TextFrame.Frame(TextPosition, Size, Style);

    public double Gap => Style.FontSize * ExtensionGapRatio;

    public double Overshoot => Style.FontSize * OvershootRatio;

    public double TickHalf => Style.FontSize * TickRatio;

    public double HeadLength => 8 + 4 * Style.Width;

    public double DotRadius => 1.5 * Style.Width + 2;

    /// <summary>Depth of an open "V" end relative to the head length; with equal sideways reach the tip is 90° (as arrows, SPEC §3.1).</summary>
    public const double OpenDepthRatio = 0.6;

    /// <summary>A dimension from <paramref name="p1"/> to <paramref name="p2"/> whose line passes through <paramref name="at"/>.</summary>
    public static DimensionShape Create(ShapeStyle style, PointD p1, PointD p2, PointD at, DimensionAxis axis, string text, SizeD size)
    {
        var shape = new DimensionShape(Guid.NewGuid(), style, p1, p2, 0, axis, text, size);
        return shape.WithOffsetThrough(at);
    }

    /// <summary>
    /// The axis AutoCAD's DIMLINEAR would pick for the pointer at <paramref name="at"/>: horizontal when the pointer is
    /// above or below the points, vertical when it is beside them, otherwise along the longer side.
    /// </summary>
    public static DimensionAxis OrthogonalAxis(PointD p1, PointD p2, PointD at)
    {
        bool betweenX = at.X >= Math.Min(p1.X, p2.X) && at.X <= Math.Max(p1.X, p2.X);
        bool betweenY = at.Y >= Math.Min(p1.Y, p2.Y) && at.Y <= Math.Max(p1.Y, p2.Y);
        if (betweenX && !betweenY)
            return DimensionAxis.Horizontal;
        if (betweenY && !betweenX)
            return DimensionAxis.Vertical;
        return Math.Abs(p2.X - p1.X) >= Math.Abs(p2.Y - p1.Y) ? DimensionAxis.Horizontal : DimensionAxis.Vertical;
    }

    /// <summary>Moves the dimension line so it passes through <paramref name="at"/>.</summary>
    public DimensionShape WithOffsetThrough(PointD at) => this with { Offset = Dot(at - P1, Normal) };

    public override RectD Bounds
    {
        get
        {
            double reach = Math.Max(Math.Max(TickHalf, Overshoot), Style.DimensionEnd switch { DimensionEnd.Arrow => HeadLength * 0.4, DimensionEnd.OpenArrow => HeadLength * OpenDepthRatio, _ => DotRadius });
            var lines = Bound([P1, P2, D1, D2]).Inflate(reach);
            return TextGap() is { } frame ? lines.Union(frame) : lines;
        }
    }

    public override IReadOnlyList<ShapePart> Parts
    {
        get
        {
            var parts = new List<ShapePart>(10);
            var n = Normal;
            var d1 = D1;
            var d2 = D2;

            // Extension lines: from a small gap off each point to a little past the dimension line. Always solid.
            AddExtension(parts, P1, d1, n);
            AddExtension(parts, P2, d2, n);

            var along = Unit(d2 - d1);
            if (along is not { } u)
                return WithText(parts);

            // The dimension line runs past the extension lines with ticks (architectural style), not with arrows or dots.
            var end = Style.DimensionEnd;
            var lineStart = end == DimensionEnd.Tick ? d1 - u * Overshoot : d1;
            var lineEnd = end == DimensionEnd.Tick ? d2 + u * Overshoot : d2;
            if (end == DimensionEnd.Arrow)
            {
                double head = Math.Min(HeadLength, PointD.Distance(d1, d2) / 2);
                lineStart = d1 + u * (head * 0.8);
                lineEnd = d2 - u * (head * 0.8);
            }

            // Gap in the line where the text sits (SPEC §3.7: text in a break of the line, centred).
            foreach (var (a, b) in Outside(lineStart, lineEnd, TextGap()))
                parts.Add(new StrokePart(PathGeometry.Polyline(a, b)));

            switch (end)
            {
                case DimensionEnd.Tick:
                    // 45° to the dimension line, running from lower-left to upper-right of the measured direction.
                    var t = (u - n) * (TickHalf / Math.Sqrt(2));
                    parts.Add(new StrokePart(PathGeometry.Polyline(d1 - t, d1 + t), CanDash: false));
                    parts.Add(new StrokePart(PathGeometry.Polyline(d2 - t, d2 + t), CanDash: false));
                    break;
                case DimensionEnd.Arrow:
                    double length = Math.Min(HeadLength, PointD.Distance(d1, d2) / 2);
                    parts.Add(new FillPart(Arrowhead(d1, u * -1, n, length)));
                    parts.Add(new FillPart(Arrowhead(d2, u, n, length)));
                    break;
                case DimensionEnd.Dot:
                    parts.Add(new FillPart(Circle(d1, DotRadius)));
                    parts.Add(new FillPart(Circle(d2, DotRadius)));
                    break;
                case DimensionEnd.OpenArrow:
                    // The dimension line runs to the tips; each "V" opens inward with a right angle at the tip.
                    double depth = Math.Min(HeadLength, PointD.Distance(d1, d2) / 2) * OpenDepthRatio;
                    parts.Add(new StrokePart(OpenHead(d1, u, n, depth), CanDash: false));
                    parts.Add(new StrokePart(OpenHead(d2, u * -1, n, depth), CanDash: false));
                    break;
            }
            return WithText(parts);
        }
    }

    public override IReadOnlyList<PointD> Handles => [P1, P2, Middle];

    public override bool HitTest(PointD p, double tolerance)
    {
        double reach = tolerance + Style.Width / 2;
        return (TextGap() is { } frame && frame.Inflate(tolerance).Contains(p))
            || PointD.DistanceToSegment(p, D1, D2) <= reach
            || PointD.DistanceToSegment(p, P1, D1) <= reach
            || PointD.DistanceToSegment(p, P2, D2) <= reach;
    }

    /// <summary>The points and the measuring direction turn; the text stays horizontal in the middle of the line.</summary>
    public override Shape Turn(PointD center, double radians) => this with
    {
        P1 = Turning.RotateAbout(P1, center, radians),
        P2 = Turning.RotateAbout(P2, center, radians),
        AxisTurn = Axis == DimensionAxis.Aligned ? AxisTurn : AxisTurn + radians,
    };

    public override Shape Translate(double dx, double dy)
    {
        var d = new PointD(dx, dy);
        return this with { P1 = P1 + d, P2 = P2 + d };
    }

    /// <param name="constrain">Shift on a point handle: keep the measured direction horizontal or vertical.</param>
    public override Shape MoveHandle(int index, PointD to, bool constrain)
    {
        switch (index)
        {
            case 0:
            case 1:
            {
                // Keep the dimension line where it is on screen while a point moves.
                var middle = Middle;
                var moved = index == 0 ? this with { P1 = to } : this with { P2 = to };
                if (constrain)
                    moved = moved with { Axis = Math.Abs(moved.P2.X - moved.P1.X) >= Math.Abs(moved.P2.Y - moved.P1.Y) ? DimensionAxis.Horizontal : DimensionAxis.Vertical, AxisTurn = 0 };
                return moved.WithOffsetThrough(middle);
            }
            case 2:
                return WithOffsetThrough(to);
            default:
                throw new ArgumentOutOfRangeException(nameof(index), index, null);
        }
    }

    public DimensionShape Relayout(ITextMeasurer measurer) => this with { Size = TextFrame.Measure(Text, Style, measurer) };

    /// <summary>The area the dimension line skips: the text frame, or nothing while there is no text.</summary>
    private RectD? TextGap() => Text.Length > 0 || Size.Width > 0 ? Frame : null;

    private List<ShapePart> WithText(List<ShapePart> parts)
    {
        // The dimension line already stops at the frame; the plate (if on) sits in the gap.
        if (TextGap() is not null)
            parts.AddRange(TextFrame.Parts(TextPosition, Text, Size, Style));
        return parts;
    }

    private void AddExtension(List<ShapePart> parts, PointD point, PointD onLine, PointD normal)
    {
        double side = Dot(onLine - point, normal);
        if (Math.Abs(side) <= Gap)
            return; // The dimension line passes (almost) through the point: no extension line.
        double sign = Math.Sign(side);
        parts.Add(new StrokePart(PathGeometry.Polyline(point + normal * (sign * Gap), onLine + normal * (sign * Overshoot)), CanDash: false));
    }

    /// <summary>Pieces of segment a–b outside <paramref name="hole"/> (Liang–Barsky clipping).</summary>
    public static IReadOnlyList<(PointD From, PointD To)> Outside(PointD a, PointD b, RectD? hole)
    {
        if (hole is not { } r)
            return [(a, b)];
        var d = b - a;
        double t0 = 0, t1 = 1;
        bool Clip(double p, double q)
        {
            if (Math.Abs(p) < 1e-12)
                return q >= 0;
            double t = q / p;
            if (p < 0)
            {
                if (t > t1) return false;
                if (t > t0) t0 = t;
            }
            else
            {
                if (t < t0) return false;
                if (t < t1) t1 = t;
            }
            return true;
        }
        bool inside = Clip(-d.X, a.X - r.Left) && Clip(d.X, r.Right - a.X) && Clip(-d.Y, a.Y - r.Top) && Clip(d.Y, r.Bottom - a.Y);
        if (!inside || t1 - t0 < 1e-9)
            return [(a, b)];
        var pieces = new List<(PointD, PointD)>(2);
        if (t0 > 1e-9)
            pieces.Add((a, a + d * t0));
        if (t1 < 1 - 1e-9)
            pieces.Add((a + d * t1, b));
        return pieces;
    }

    /// <summary>An open "V" with its tip at <paramref name="tip"/>, arms going back along <paramref name="back"/> at 45° each side.</summary>
    private static PathGeometry OpenHead(PointD tip, PointD back, PointD normal, double depth) =>
        PathGeometry.Polyline(tip + back * depth + normal * depth, tip, tip + back * depth - normal * depth);

    private static PathGeometry Arrowhead(PointD tip, PointD direction, PointD normal, double length)
    {
        var baseCenter = tip - direction * length;
        double half = length * 0.4;
        return PathGeometry.Polygon(tip, baseCenter + normal * half, baseCenter - normal * half);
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

    private static RectD Bound(IEnumerable<PointD> points)
    {
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var p in points)
        {
            minX = Math.Min(minX, p.X);
            minY = Math.Min(minY, p.Y);
            maxX = Math.Max(maxX, p.X);
            maxY = Math.Max(maxY, p.Y);
        }
        return new RectD(minX, minY, maxX - minX, maxY - minY);
    }

    private static PointD? Unit(PointD v)
    {
        double length = v.Length;
        return length < 1e-9 ? null : v * (1 / length);
    }

    private static double Dot(PointD a, PointD b) => a.X * b.X + a.Y * b.Y;
}
