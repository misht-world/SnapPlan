using SnapPlan.Core.Geometry;

namespace SnapPlan.Core.Model;

/// <summary>A side of the canvas frame, for the crop / extend handles (SPEC §4б).</summary>
public enum FrameSide
{
    Left,
    Top,
    Right,
    Bottom,
}

/// <summary>
/// Crop / extend (SPEC §4б): a handle in the middle of each side of the canvas moves that side. Inward crops,
/// outward adds canvas (filled with the canvas background). Nothing is lost: the screenshot and marks stay in the
/// scene and come back when the side is moved out again.
/// </summary>
public static class CanvasFrame
{
    /// <summary>The frame is never smaller than this, in pixels, so the handles stay usable.</summary>
    public const int MinSize = 16;

    /// <summary>The handle positions: middles of the left, top, right and bottom sides.</summary>
    public static PointD Handle(PixelRect frame, FrameSide side) => side switch
    {
        FrameSide.Left => new PointD(frame.Left, frame.Top + frame.Height / 2.0),
        FrameSide.Top => new PointD(frame.Left + frame.Width / 2.0, frame.Top),
        FrameSide.Right => new PointD(frame.Right, frame.Top + frame.Height / 2.0),
        _ => new PointD(frame.Left + frame.Width / 2.0, frame.Bottom),
    };

    /// <summary>
    /// <paramref name="frame"/> with <paramref name="side"/> moved to <paramref name="to"/> (rounded to a whole pixel),
    /// keeping at least <see cref="MinSize"/> pixels between opposite sides.
    /// </summary>
    public static PixelRect MoveSide(PixelRect frame, FrameSide side, PointD to)
    {
        int x = (int)Math.Round(to.X), y = (int)Math.Round(to.Y);
        int left = frame.Left, top = frame.Top, right = frame.Right, bottom = frame.Bottom;
        switch (side)
        {
            case FrameSide.Left:
                left = Math.Min(x, right - MinSize);
                break;
            case FrameSide.Top:
                top = Math.Min(y, bottom - MinSize);
                break;
            case FrameSide.Right:
                right = Math.Max(x, left + MinSize);
                break;
            default:
                bottom = Math.Max(y, top + MinSize);
                break;
        }
        return new PixelRect(left, top, right - left, bottom - top);
    }
}
