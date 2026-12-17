using SnapPlan.Core.Geometry;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Model;

/// <summary>
/// An ellipse inscribed in <see cref="Rect"/>, turned by <see cref="Angle"/> radians about its centre (non-zero only
/// after the picture was rotated, SPEC §4г), with optional fill (SPEC §3.6). Handles as a rectangle, turned with it.
/// </summary>
public sealed record EllipseShape(Guid Id, ShapeStyle Style, RectD Rect, double Angle = 0) : Shape(Id, Style)
{
    /// <summary>Ellipse spanned by a drag; a circle when constrained.</summary>
    public static EllipseShape FromDrag(ShapeStyle style, PointD start, PointD end, bool circle) =>
        new(Guid.NewGuid(), style, RectD.FromCorners(start, circle ? BoxHandles.SquareCorner(start, end) : end));

    private IReadOnlyList<PointD> CloudVertices => TurnAll(CloudEdge.EllipseVertices(Rect, Style.CloudArc));

    private IReadOnlyList<PointD> Outline => TurnAll(Polygon.Ellipse(Rect));

    public override RectD Bounds =>
        Style.CloudEdge ? CloudEdge.Bounds(CloudVertices, Style.CloudArc)
        : Angle == 0 ? Rect
        : Polygon.Bounds(Outline);

    public override IReadOnlyList<ShapePart> Parts
    {
        get
        {
            if (Style.CloudEdge)
                return CloudEdge.Parts(CloudVertices, Style.CloudArc);
            // Two half-ellipse arcs: exact, and every renderer understands them (turned via the arc rotation).
            var c = Rect.Center;
            double rx = Rect.Width / 2, ry = Rect.Height / 2;
            var left = Turn(new PointD(Rect.Left, c.Y));
            var right = Turn(new PointD(Rect.Right, c.Y));
            double degrees = Angle * 180 / Math.PI;
            return
            [
                new StrokePart(new PathGeometry(
                [
                    new PathFigure(left,
                    [
                        new ArcSegment(right, rx, ry, degrees, LargeArc: false, Clockwise: true),
                        new ArcSegment(left, rx, ry, degrees, LargeArc: false, Clockwise: true),
                    ], Closed: true),
                ])),
            ];
        }
    }

    public override IReadOnlyList<PointD>? FillRegion => Style.CloudEdge ? CloudEdge.Outline(CloudVertices, Style.CloudArc) : Outline;

    public override IReadOnlyList<PointD> Handles => TurnAll(BoxHandles.Of(Rect));

    public override bool HitTest(PointD p, double tolerance)
    {
        if (Style.CloudEdge)
            return CloudEdge.HitTest(CloudVertices, Style.CloudArc, p, tolerance + Style.Width / 2, IsFilled);
        var outline = Outline;
        return (IsFilled && Polygon.Contains(outline, p)) || Polygon.DistanceToEdges(outline, p) <= tolerance + Style.Width / 2;
    }

    public override Shape Translate(double dx, double dy) => this with { Rect = Rect.Offset(dx, dy) };

    public override Shape MoveHandle(int index, PointD to, bool constrain) =>
        this with { Rect = Turning.MoveHandle(Rect, Angle, index, to, constrain) };

    public override Shape Turn(PointD center, double radians)
    {
        var c = Turning.RotateAbout(Rect.Center, center, radians);
        return this with { Rect = Rect.Offset(c.X - Rect.Center.X, c.Y - Rect.Center.Y), Angle = Angle + radians };
    }

    private PointD Turn(PointD p) => Angle == 0 ? p : Turning.RotateAbout(p, Rect.Center, Angle);

    private IReadOnlyList<PointD> TurnAll(IReadOnlyList<PointD> points) => Angle == 0 ? points : points.Select(p => Turn(p)).ToList();
}
