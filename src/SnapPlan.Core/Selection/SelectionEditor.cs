using SnapPlan.Core.Geometry;

namespace SnapPlan.Core.Selection;

/// <summary>
/// The capture selection frame on one monitor, in physical pixels local to that monitor.
/// The frame is drawn by dragging; it starts only after the pointer travels <see cref="DragThreshold"/>,
/// so a plain click changes nothing. Once released it is final (it opens in the editor, SPEC §2).
/// </summary>
public sealed class SelectionEditor(PixelRect bounds)
{
    /// <summary>Pointer travel (px) needed before a press starts a frame.</summary>
    public const double DragThreshold = 4; // Windows SM_CXDRAG default

    private enum Mode { Idle, Pending, Creating }

    private Mode _mode;
    private PointD _start;

    public PixelRect Bounds { get; } = bounds;

    public PixelRect? Selection { get; private set; }

    public bool IsDragging => _mode != Mode.Idle;

    public void PointerDown(PointD p)
    {
        Selection = null;
        _start = Clamp(p);
        _mode = Mode.Pending;
    }

    /// <summary>Updates the frame. Returns true when <see cref="Selection"/> changed.</summary>
    public bool PointerMove(PointD p)
    {
        if (_mode == Mode.Idle)
            return false;

        var q = Clamp(p);
        if (_mode == Mode.Pending)
        {
            if (Math.Max(Math.Abs(q.X - _start.X), Math.Abs(q.Y - _start.Y)) < DragThreshold)
                return false;
            _mode = Mode.Creating;
        }

        var old = Selection;
        var r = PixelRect.FromCorners(Round(_start.X), Round(_start.Y), Round(q.X), Round(q.Y));
        Selection = (r with { Width = Math.Max(1, r.Width), Height = Math.Max(1, r.Height) }).MoveInside(Bounds);
        return Selection != old;
    }

    /// <summary>Ends the drag. Returns the final frame, or null when it was just a click.</summary>
    public PixelRect? PointerUp(PointD p)
    {
        if (_mode == Mode.Idle)
            return null;
        PointerMove(p);
        _mode = Mode.Idle;
        return Selection;
    }

    public void Clear()
    {
        Selection = null;
        _mode = Mode.Idle;
    }

    private PointD Clamp(PointD p) =>
        new(Math.Clamp(p.X, Bounds.Left, Bounds.Right), Math.Clamp(p.Y, Bounds.Top, Bounds.Bottom));

    private static int Round(double v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
}
