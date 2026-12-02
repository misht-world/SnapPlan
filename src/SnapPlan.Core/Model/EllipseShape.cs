using SnapPlan.Core.Geometry;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Model;

/// <summary>An ellipse inscribed in <see cref="Rect"/>, with optional fill (SPEC §3.6). Handles as a rectangle.</summary>
public sealed record EllipseShape(Guid Id, ShapeStyle Style, RectD Rect) : Shape(Id, Style)
{
    /// <summary>Ellipse spanned by a drag; a circle when constrained.</summary>
    public static EllipseShape FromDrag(ShapeStyle style, PointD start, PointD end, bool circle) =>
        new(Guid.NewGuid(), style, RectD.FromCorners(start, circle ? BoxHandles.SquareCorner(start, end) : end));

    private IReadOnlyList<PointD> CloudVertices => CloudEdge.EllipseVertices(Rect, Style.CloudArc);

    public override RectD Bounds => Style.CloudEdge ? CloudEdge.Bounds(CloudVertices, Style.CloudArc) : Rect;

    public override IReadOnlyList<ShapePart> Parts
    {
        get
        {
            if (Style.CloudEdge)
                return CloudEdge.Parts(CloudVertices, Style.CloudArc);
            // Two half-ellipse arcs: exact, and every renderer understands them.
            var c = Rect.Center;
            double rx = Rect.Width / 2, ry = Rect.Height / 2;
            var left = new PointD(Rect.Left, c.Y);
            var right = new PointD(Rect.Right, c.Y);
            return
            [
                new StrokePart(new PathGeometry(
                [
                    new PathFigure(left,
                    [
                        new ArcSegment(right, rx, ry, 0, LargeArc: false, Clockwise: true),
                        new ArcSegment(left, rx, ry, 0, LargeArc: false, Clockwise: true),
                    ], Closed: true),
                ])),
            ];
        }
    }

    public override IReadOnlyList<PointD>? FillRegion => Style.CloudEdge ? CloudEdge.Outline(CloudVertices, Style.CloudArc) : Polygon.Ellipse(Rect);

    public override IReadOnlyList<PointD> Handles => BoxHandles.Of(Rect);

    public override bool HitTest(PointD p, double tolerance)
    {
        if (Style.CloudEdge)
            return CloudEdge.HitTest(CloudVertices, Style.CloudArc, p, tolerance + Style.Width / 2, IsFilled);
        var outline = Polygon.Ellipse(Rect);
        return (IsFilled && Polygon.Contains(outline, p)) || Polygon.DistanceToEdges(outline, p) <= tolerance + Style.Width / 2;
    }

    public override Shape Translate(double dx, double dy) => this with { Rect = Rect.Offset(dx, dy) };

    public override Shape MoveHandle(int index, PointD to, bool constrain) =>
        this with { Rect = BoxHandles.Move(Rect, index, to, constrain) };
}
