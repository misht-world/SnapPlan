using SnapPlan.Core.Geometry;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Model;

/// <summary>
/// A revision cloud (SPEC §3.3) around the polygon <see cref="Vertices"/>; arcs about <see cref="ArcLength"/>
/// pixels long (fixed when the cloud is created: 20 DIP on its monitor). Handles are the vertices.
/// </summary>
public sealed record CloudShape(Guid Id, ShapeStyle Style, IReadOnlyList<PointD> Vertices, double ArcLength) : Shape(Id, Style)
{
    /// <summary>Arc length in DIP (SPEC §3.3: L = 20 px, constant).</summary>
    public const double ArcLengthDip = 20;

    public static CloudShape Rectangle(ShapeStyle style, PointD a, PointD b, double arcLength)
    {
        var r = RectD.FromCorners(a, b);
        return new CloudShape(Guid.NewGuid(), style, [r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft], arcLength);
    }

    public override RectD Bounds => Polygon.Bounds(RevCloud.Outline(Vertices, ArcLength).Concat(Vertices));

    public override IReadOnlyList<ShapePart> Parts
    {
        get
        {
            var arcs = RevCloud.Arcs(Vertices, ArcLength);
            if (arcs.Count == 0)
                return [];
            var segments = arcs.Select(a => (PathSegment)new ArcSegment(a.To, a.Radius, a.Radius, 0, LargeArc: false, a.Clockwise)).ToList();
            return [new StrokePart(new PathGeometry([new PathFigure(arcs[0].From, segments, Closed: true)]))];
        }
    }

    public override IReadOnlyList<PointD>? FillRegion => Vertices.Count >= 3 ? RevCloud.Outline(Vertices, ArcLength) : null;

    public override IReadOnlyList<PointD> Handles => Vertices;

    public override bool HitTest(PointD p, double tolerance)
    {
        var outline = RevCloud.Outline(Vertices, ArcLength);
        return (IsFilled && Polygon.Contains(outline, p)) || Polygon.DistanceToEdges(outline, p) <= tolerance + Style.Width / 2;
    }

    public override Shape Translate(double dx, double dy) =>
        this with { Vertices = Vertices.Select(q => new PointD(q.X + dx, q.Y + dy)).ToList() };

    public override Shape MoveHandle(int index, PointD to, bool constrain)
    {
        var vertices = Vertices.ToList();
        vertices[index] = to;
        return this with { Vertices = vertices };
    }
}
