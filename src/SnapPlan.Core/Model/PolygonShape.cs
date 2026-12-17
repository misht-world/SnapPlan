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

    /// <summary>A finished outline with the cloud line type: its edge is a revision cloud.</summary>
    private bool Clouded => Style.CloudEdge && Closed && Points.Count >= 3;

    public override RectD Bounds => Clouded ? CloudEdge.Bounds(Points, Style.CloudArc) : Polygon.Bounds(Points);

    public override IReadOnlyList<ShapePart> Parts =>
        Clouded ? CloudEdge.Parts(Points, Style.CloudArc)
        : Points.Count < 2 ? [] : [new StrokePart(Closed ? PathGeometry.Polygon([.. Points]) : PathGeometry.Polyline([.. Points]))];

    public override IReadOnlyList<PointD>? FillRegion =>
        Clouded ? CloudEdge.Outline(Points, Style.CloudArc) : Closed && Points.Count >= 3 ? Points : null;

    public override IReadOnlyList<PointD> Handles => Points;

    public override bool HitTest(PointD p, double tolerance) => Clouded
        ? CloudEdge.HitTest(Points, Style.CloudArc, p, tolerance + Style.Width / 2, IsFilled)
        : (IsFilled && Polygon.Contains(Points, p))
          || (Points.Count >= 2 && Polygon.DistanceToEdges(Points, p, Closed) <= tolerance + Style.Width / 2);

    /// <summary>Middle of each edge of a finished outline, including the closing edge.</summary>
    public override IReadOnlyList<PointD> InsertHandles =>
        Closed && Points.Count >= 3
            ? Points.Select((p, i) => (p + Points[(i + 1) % Points.Count]) * 0.5).ToList()
            : [];

    public override Shape? InsertVertex(int edge, PointD at)
    {
        if (!Closed || edge < 0 || edge >= Points.Count)
            return null;
        var points = Points.ToList();
        points.Insert(edge + 1, at);
        return this with { Points = points };
    }

    /// <summary>Removes a vertex, keeping at least a triangle.</summary>
    public override Shape? RemoveVertex(int index)
    {
        if (Points.Count <= 3 || index < 0 || index >= Points.Count)
            return null;
        var points = Points.ToList();
        points.RemoveAt(index);
        return this with { Points = points };
    }

    public override Shape Turn(PointD center, double radians) =>
        this with { Points = Points.Select(q => Turning.RotateAbout(q, center, radians)).ToList() };

    public override Shape Translate(double dx, double dy) =>
        this with { Points = Points.Select(q => new PointD(q.X + dx, q.Y + dy)).ToList() };

    public override Shape MoveHandle(int index, PointD to, bool constrain)
    {
        var points = Points.ToList();
        points[index] = to;
        return this with { Points = points };
    }
}
