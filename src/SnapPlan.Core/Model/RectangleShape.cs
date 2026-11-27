using SnapPlan.Core.Geometry;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Model;

/// <summary>An outlined rectangle (fill arrives in M5). Handles: TL, T, TR, R, BR, B, BL, L.</summary>
public sealed record RectangleShape(Guid Id, ShapeStyle Style, RectD Rect) : Shape(Id, Style)
{
    /// <summary>Rectangle spanned by a drag from <paramref name="start"/> to <paramref name="end"/>; square when constrained.</summary>
    public static RectangleShape FromDrag(ShapeStyle style, PointD start, PointD end, bool square) =>
        new(Guid.NewGuid(), style, RectD.FromCorners(start, square ? SquareCorner(start, end) : end));

    public override RectD Bounds => Rect;

    public override IReadOnlyList<ShapePart> Parts => [new StrokePart(PathGeometry.Rectangle(Rect))];

    public override IReadOnlyList<PointD> Handles
    {
        get
        {
            var r = Rect;
            double cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            return
            [
                r.TopLeft, new PointD(cx, r.Top), r.TopRight, new PointD(r.Right, cy),
                r.BottomRight, new PointD(cx, r.Bottom), r.BottomLeft, new PointD(r.Left, cy),
            ];
        }
    }

    public override bool HitTest(PointD p, double tolerance)
    {
        double reach = tolerance + Style.Width / 2;
        var r = Rect;
        return PointD.DistanceToSegment(p, r.TopLeft, r.TopRight) <= reach
            || PointD.DistanceToSegment(p, r.TopRight, r.BottomRight) <= reach
            || PointD.DistanceToSegment(p, r.BottomRight, r.BottomLeft) <= reach
            || PointD.DistanceToSegment(p, r.BottomLeft, r.TopLeft) <= reach;
    }

    public override Shape Translate(double dx, double dy) => this with { Rect = Rect.Offset(dx, dy) };

    public override Shape MoveHandle(int index, PointD to, bool constrain)
    {
        var r = Rect;
        if (index is 0 or 2 or 4 or 6)
        {
            // Corner: the opposite corner stays fixed.
            var anchor = Handles[(index + 4) % 8];
            return this with { Rect = RectD.FromCorners(anchor, constrain ? SquareCorner(anchor, to) : to) };
        }

        double left = r.Left, top = r.Top, right = r.Right, bottom = r.Bottom;
        switch (index)
        {
            case 1: top = to.Y; break;
            case 3: right = to.X; break;
            case 5: bottom = to.Y; break;
            case 7: left = to.X; break;
            default: throw new ArgumentOutOfRangeException(nameof(index), index, null);
        }
        // Dragging an edge past the opposite one flips the rectangle (RectD normalizes).
        return this with { Rect = new RectD(left, top, right - left, bottom - top) };
    }

    private static PointD SquareCorner(PointD anchor, PointD to)
    {
        double dx = to.X - anchor.X, dy = to.Y - anchor.Y;
        double side = Math.Max(Math.Abs(dx), Math.Abs(dy));
        return new PointD(anchor.X + (dx < 0 ? -side : side), anchor.Y + (dy < 0 ? -side : side));
    }
}
