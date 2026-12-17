using SnapPlan.Core.Geometry;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Model;

/// <summary>
/// A leader (SPEC §3.2): a dot or arrow at <see cref="Anchor"/>, a straight line, and a text block (as
/// <see cref="TextShape"/>) at <see cref="Position"/>. The line attaches to the nearest side midpoint or corner of
/// the text block and follows it when either end moves. Handles: 0 = anchor, 1 = text block (top-left of the frame).
/// </summary>
public sealed record LeaderShape(Guid Id, ShapeStyle Style, PointD Anchor, PointD Position, string Text, SizeD Size) : Shape(Id, Style)
{
    /// <summary>
    /// Places a text block of <paramref name="size"/> next to <paramref name="at"/> (where the drag ended), on the side
    /// away from the anchor, vertically centred, so the line meets the middle of the near side.
    /// </summary>
    public static PointD PlaceText(PointD anchor, PointD at, SizeD size, ShapeStyle style)
    {
        double pad = TextFrame.Padding(style);
        double x = at.X >= anchor.X ? at.X + pad : at.X - size.Width - pad;
        return new PointD(x, at.Y - size.Height / 2);
    }

    public RectD Frame => TextFrame.Frame(Position, Size, Style);

    /// <summary>Where the line meets the text block: the nearest of its corners and side midpoints.</summary>
    public PointD Attach
    {
        get
        {
            var f = Frame;
            PointD[] candidates =
            [
                f.TopLeft, new(f.Center.X, f.Top), f.TopRight, new(f.Right, f.Center.Y),
                f.BottomRight, new(f.Center.X, f.Bottom), f.BottomLeft, new(f.Left, f.Center.Y),
            ];
            return candidates.MinBy(c => PointD.Distance(c, Anchor));
        }
    }

    public double DotRadius => 1.5 * Style.Width + 2;

    public double HeadLength => 8 + 4 * Style.Width;

    public override RectD Bounds
    {
        get
        {
            double r = Style.LeaderEnd == LeaderEnd.Dot ? DotRadius : HeadLength;
            return Frame.Union(new RectD(Anchor.X - r, Anchor.Y - r, 2 * r, 2 * r));
        }
    }

    public override IReadOnlyList<ShapePart> Parts
    {
        get
        {
            var parts = new List<ShapePart>(4);
            var attach = Attach;
            var line = Anchor - attach;
            double length = line.Length;
            if (length > 1e-6)
            {
                var direction = line * (1 / length); // toward the anchor
                if (Style.LeaderEnd == LeaderEnd.Arrow)
                {
                    double headLength = Math.Min(HeadLength, length);
                    var baseCenter = Anchor - direction * headLength;
                    var normal = new PointD(-direction.Y, direction.X);
                    double half = headLength * 0.4;
                    var lineEnd = Anchor - direction * (headLength * 0.8);
                    if (PointD.Distance(attach, lineEnd) > 1e-6 && Vector.Dot(lineEnd - attach, direction) > 0)
                        parts.Add(new StrokePart(PathGeometry.Polyline(attach, lineEnd)));
                    parts.Add(new FillPart(PathGeometry.Polygon(Anchor, baseCenter + normal * half, baseCenter - normal * half)));
                }
                else
                {
                    parts.Add(new StrokePart(PathGeometry.Polyline(attach, Anchor)));
                }
            }
            if (Style.LeaderEnd == LeaderEnd.Dot)
                parts.Add(new FillPart(Circle(Anchor, DotRadius)));
            parts.AddRange(TextFrame.Parts(Position, Text, Size, Style));
            return parts;
        }
    }

    public override IReadOnlyList<PointD> Handles => [Anchor, Frame.TopLeft];

    public override bool HitTest(PointD p, double tolerance)
    {
        double reach = tolerance + Style.Width / 2;
        return Frame.Inflate(tolerance).Contains(p)
            || PointD.DistanceToSegment(p, Attach, Anchor) <= reach
            || PointD.Distance(p, Anchor) <= Math.Max(DotRadius, Style.Width) + tolerance;
    }

    /// <summary>The anchor turns; the text block moves with its centre and stays horizontal.</summary>
    public override Shape Turn(PointD center, double radians)
    {
        var c = Frame.Center;
        var d = Turning.RotateAbout(c, center, radians) - c;
        return this with { Anchor = Turning.RotateAbout(Anchor, center, radians), Position = Position + d };
    }

    public override Shape Translate(double dx, double dy)
    {
        var d = new PointD(dx, dy);
        return this with { Anchor = Anchor + d, Position = Position + d };
    }

    public override Shape MoveHandle(int index, PointD to, bool constrain) => index switch
    {
        0 => this with { Anchor = to },
        // The text-block handle sits on the frame corner, the text starts one padding inside it.
        1 => this with { Position = to + (Position - Frame.TopLeft) },
        _ => throw new ArgumentOutOfRangeException(nameof(index), index, null),
    };

    public LeaderShape Relayout(ITextMeasurer measurer) => this with { Size = TextFrame.Measure(Text, Style, measurer) };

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
}

internal static class Vector
{
    public static double Dot(PointD a, PointD b) => a.X * b.X + a.Y * b.Y;
}
