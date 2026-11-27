using SnapPlan.Core.Geometry;

namespace SnapPlan.Core.Model;

/// <summary>The 8 handles of a box-shaped shape (rectangle, ellipse): TL, T, TR, R, BR, B, BL, L.</summary>
public static class BoxHandles
{
    public static IReadOnlyList<PointD> Of(RectD r)
    {
        double cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
        return
        [
            r.TopLeft, new PointD(cx, r.Top), r.TopRight, new PointD(r.Right, cy),
            r.BottomRight, new PointD(cx, r.Bottom), r.BottomLeft, new PointD(r.Left, cy),
        ];
    }

    /// <summary>The box after dragging handle <paramref name="index"/> to <paramref name="to"/>; corners keep the opposite corner, Shift makes it square.</summary>
    public static RectD Move(RectD r, int index, PointD to, bool square)
    {
        if (index is 0 or 2 or 4 or 6)
        {
            var anchor = Of(r)[(index + 4) % 8];
            return RectD.FromCorners(anchor, square ? SquareCorner(anchor, to) : to);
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
        // Dragging an edge past the opposite one flips the box (RectD normalizes).
        return new RectD(left, top, right - left, bottom - top);
    }

    /// <summary>The far corner of a square drag from <paramref name="anchor"/> toward <paramref name="to"/>.</summary>
    public static PointD SquareCorner(PointD anchor, PointD to)
    {
        double dx = to.X - anchor.X, dy = to.Y - anchor.Y;
        double side = Math.Max(Math.Abs(dx), Math.Abs(dy));
        return new PointD(anchor.X + (dx < 0 ? -side : side), anchor.Y + (dy < 0 ? -side : side));
    }
}
