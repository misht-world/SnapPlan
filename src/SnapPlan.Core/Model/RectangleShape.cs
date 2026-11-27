using SnapPlan.Core.Geometry;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Model;

/// <summary>A rectangle with optional fill (SPEC §3.6). Handles: TL, T, TR, R, BR, B, BL, L.</summary>
public sealed record RectangleShape(Guid Id, ShapeStyle Style, RectD Rect) : Shape(Id, Style)
{
    /// <summary>Rectangle spanned by a drag from <paramref name="start"/> to <paramref name="end"/>; square when constrained.</summary>
    public static RectangleShape FromDrag(ShapeStyle style, PointD start, PointD end, bool square) =>
        new(Guid.NewGuid(), style, RectD.FromCorners(start, square ? BoxHandles.SquareCorner(start, end) : end));

    public override RectD Bounds => Rect;

    public override IReadOnlyList<ShapePart> Parts => [new StrokePart(PathGeometry.Rectangle(Rect))];

    public override IReadOnlyList<PointD>? FillRegion => [Rect.TopLeft, Rect.TopRight, Rect.BottomRight, Rect.BottomLeft];

    public override IReadOnlyList<PointD> Handles => BoxHandles.Of(Rect);

    public override bool HitTest(PointD p, double tolerance) =>
        (IsFilled && Rect.Contains(p))
        || Polygon.DistanceToEdges(FillRegion!, p) <= tolerance + Style.Width / 2;

    public override Shape Translate(double dx, double dy) => this with { Rect = Rect.Offset(dx, dy) };

    public override Shape MoveHandle(int index, PointD to, bool constrain) =>
        this with { Rect = BoxHandles.Move(Rect, index, to, constrain) };
}
