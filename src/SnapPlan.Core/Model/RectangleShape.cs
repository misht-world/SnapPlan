using SnapPlan.Core.Geometry;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Model;

/// <summary>
/// A rectangle with optional fill (SPEC §3.6): the box <see cref="Rect"/> turned by <see cref="Angle"/> radians about
/// its centre (0 = axis-aligned, drawn by a drag; otherwise drawn by three points). Handles: TL, T, TR, R, BR, B, BL, L
/// of the box, turned with it; they move along the rectangle's own sides.
/// </summary>
public sealed record RectangleShape(Guid Id, ShapeStyle Style, RectD Rect, double Angle = 0) : Shape(Id, Style)
{
    /// <summary>Rectangle spanned by a drag from <paramref name="start"/> to <paramref name="end"/>; square when constrained.</summary>
    public static RectangleShape FromDrag(ShapeStyle style, PointD start, PointD end, bool square) =>
        new(Guid.NewGuid(), style, RectD.FromCorners(start, square ? BoxHandles.SquareCorner(start, end) : end));

    /// <summary>
    /// Rectangle by three points: <paramref name="p1"/>–<paramref name="p2"/> is one side (at any angle), and the
    /// opposite side passes through <paramref name="p3"/>. Square: the other side as long as the first.
    /// </summary>
    public static RectangleShape FromThreePoints(ShapeStyle style, PointD p1, PointD p2, PointD p3, bool square)
    {
        var d = p2 - p1;
        double length = d.Length;
        if (length < 1e-9)
            return new RectangleShape(Guid.NewGuid(), style, new RectD(p1.X, p1.Y, 0, 0));
        var u = d * (1 / length);
        var n = new PointD(-u.Y, u.X);
        double h = (p3.X - p1.X) * n.X + (p3.Y - p1.Y) * n.Y;
        if (square)
            h = (h < 0 ? -1 : 1) * length;
        var center = p1 + d * 0.5 + n * (h / 2);
        double angle = Math.Atan2(u.Y, u.X);
        double height = Math.Abs(h);
        return new RectangleShape(Guid.NewGuid(), style,
            new RectD(center.X - length / 2, center.Y - height / 2, length, height), angle);
    }

    /// <summary>Corners TL, TR, BR, BL of the turned box.</summary>
    public PointD[] Corners => [Turn(Rect.TopLeft), Turn(Rect.TopRight), Turn(Rect.BottomRight), Turn(Rect.BottomLeft)];

    public override RectD Bounds => Style.CloudEdge ? CloudEdge.Bounds(Corners, Style.CloudArc) : Polygon.Bounds(Corners);

    public override IReadOnlyList<ShapePart> Parts =>
        Style.CloudEdge ? CloudEdge.Parts(Corners, Style.CloudArc)
        : Angle == 0 ? [new StrokePart(PathGeometry.Rectangle(Rect))]
        : [new StrokePart(PathGeometry.Polygon(Corners))];

    public override IReadOnlyList<PointD>? FillRegion => Style.CloudEdge ? CloudEdge.Outline(Corners, Style.CloudArc) : Corners;

    public override IReadOnlyList<PointD> Handles => BoxHandles.Of(Rect).Select(Turn).ToList();

    public override bool HitTest(PointD p, double tolerance) => Style.CloudEdge
        ? CloudEdge.HitTest(Corners, Style.CloudArc, p, tolerance + Style.Width / 2, IsFilled)
        : (IsFilled && Polygon.Contains(Corners, p)) || Polygon.DistanceToEdges(Corners, p) <= tolerance + Style.Width / 2;

    public override Shape Translate(double dx, double dy) => this with { Rect = Rect.Offset(dx, dy) };

    /// <summary>Moves a handle in the rectangle's own frame, so a turned rectangle keeps its angle.</summary>
    public override Shape MoveHandle(int index, PointD to, bool constrain)
    {
        if (Angle == 0)
            return this with { Rect = BoxHandles.Move(Rect, index, to, constrain) };
        var c = Rect.Center;
        var local = BoxHandles.Move(Rect, index, Rotate(to - c, -Angle) + c, constrain);
        // The box moved in the turned frame: its centre on screen is the turned local centre.
        var center = Rotate(local.Center - c, Angle) + c;
        return this with { Rect = new RectD(center.X - local.Width / 2, center.Y - local.Height / 2, local.Width, local.Height) };
    }

    private PointD Turn(PointD p) => Angle == 0 ? p : Rotate(p - Rect.Center, Angle) + Rect.Center;

    private static PointD Rotate(PointD v, double angle)
    {
        double cos = Math.Cos(angle), sin = Math.Sin(angle);
        return new PointD(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
    }
}
