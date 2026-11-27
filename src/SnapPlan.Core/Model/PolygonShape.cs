using SnapPlan.Core.Geometry;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Model;

/// <summary>
/// A filled outline (SPEC §3.4): a polygon drawn by clicks (or a Shift-dragged rectangle). Open while it is
/// being drawn, closed when finished. Handles are its vertices.
/// </summary>
public sealed record PolygonShape(Guid Id, ShapeStyle Style, IReadOnlyList<PointD> Points, bool Closed = true) : Shape(Id, Style)
{
    public static PolygonShape Rectangle(ShapeStyle style, PointD a, PointD b)
    {
        var r = RectD.FromCorners(a, b);
        return new PolygonShape(Guid.NewGuid(), style, [r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft]);
    }

    public override RectD Bounds => Polygon.Bounds(Points);

    public override IReadOnlyList<ShapePart> Parts =>
        Points.Count < 2 ? [] : [new StrokePart(Closed ? PathGeometry.Polygon([.. Points]) : PathGeometry.Polyline([.. Points]))];

    public override IReadOnlyList<PointD>? FillRegion => Closed && Points.Count >= 3 ? Points : null;

    public override IReadOnlyList<PointD> Handles => Points;

    public override bool HitTest(PointD p, double tolerance) =>
        (IsFilled && Polygon.Contains(Points, p))
        || (Points.Count >= 2 && Polygon.DistanceToEdges(Points, p, Closed) <= tolerance + Style.Width / 2);

    public override Shape Translate(double dx, double dy) =>
        this with { Points = Points.Select(q => new PointD(q.X + dx, q.Y + dy)).ToList() };

    public override Shape MoveHandle(int index, PointD to, bool constrain)
    {
        var points = Points.ToList();
        points[index] = to;
        return this with { Points = points };
    }
}
