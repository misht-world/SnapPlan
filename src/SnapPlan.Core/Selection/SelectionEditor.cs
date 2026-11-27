using SnapPlan.Core.Geometry;

namespace SnapPlan.Core.Selection;

/// <summary>
/// Interaction model of the capture selection frame on one monitor, in physical pixels
/// local to that monitor. Pointer outside the frame starts a new frame (only after the
/// pointer travels <see cref="DragThreshold"/>, so a plain click changes nothing);
/// inside moves it; handles resize it. The frame always stays inside <see cref="Bounds"/>.
/// </summary>
public sealed class SelectionEditor(PixelRect bounds)
{
    /// <summary>Pointer travel (px) needed before a press outside the frame starts a new frame.</summary>
    public const double DragThreshold = 4; // Windows SM_CXDRAG default

    private enum Mode { Idle, PendingCreate, Create, Move, Resize }

    private Mode _mode;
    private SelectionHandle _handle;
    private PointD _start;
    private PixelRect? _before;

    public PixelRect Bounds { get; } = bounds;

    public PixelRect? Selection { get; private set; }

    public bool IsDragging => _mode != Mode.Idle;

    /// <summary>The handle the active drag operates on (<see cref="SelectionHandle.None"/> when creating or idle).</summary>
    public SelectionHandle ActiveHandle => _mode is Mode.Move or Mode.Resize ? _handle : SelectionHandle.None;

    public SelectionHandle HitTest(PointD p, double tolerance)
    {
        if (Selection is not { } r)
            return SelectionHandle.None;

        bool nearLeft = Math.Abs(p.X - r.Left) <= tolerance;
        bool nearRight = Math.Abs(p.X - r.Right) <= tolerance;
        bool nearTop = Math.Abs(p.Y - r.Top) <= tolerance;
        bool nearBottom = Math.Abs(p.Y - r.Bottom) <= tolerance;
        bool withinX = p.X >= r.Left - tolerance && p.X <= r.Right + tolerance;
        bool withinY = p.Y >= r.Top - tolerance && p.Y <= r.Bottom + tolerance;

        if (nearTop && nearLeft) return SelectionHandle.TopLeft;
        if (nearTop && nearRight) return SelectionHandle.TopRight;
        if (nearBottom && nearRight) return SelectionHandle.BottomRight;
        if (nearBottom && nearLeft) return SelectionHandle.BottomLeft;
        if (nearTop && withinX) return SelectionHandle.Top;
        if (nearBottom && withinX) return SelectionHandle.Bottom;
        if (nearLeft && withinY) return SelectionHandle.Left;
        if (nearRight && withinY) return SelectionHandle.Right;
        if (r.Contains(p)) return SelectionHandle.Move;
        return SelectionHandle.None;
    }

    public void PointerDown(PointD p, double tolerance)
    {
        _start = Clamp(p);
        _before = Selection;
        _handle = HitTest(p, tolerance);
        _mode = _handle switch
        {
            SelectionHandle.None => Mode.PendingCreate,
            SelectionHandle.Move => Mode.Move,
            _ => Mode.Resize,
        };
    }

    /// <summary>Updates the active drag. Returns true when <see cref="Selection"/> changed.</summary>
    public bool PointerMove(PointD p)
    {
        var old = Selection;
        var q = Clamp(p);
        switch (_mode)
        {
            case Mode.PendingCreate:
                if (Math.Max(Math.Abs(q.X - _start.X), Math.Abs(q.Y - _start.Y)) < DragThreshold)
                    return false;
                _mode = Mode.Create;
                goto case Mode.Create;

            case Mode.Create:
                Selection = EnsureNotEmpty(PixelRect.FromCorners(Round(_start.X), Round(_start.Y), Round(q.X), Round(q.Y)));
                break;

            case Mode.Move:
                var origin = _before!.Value;
                Selection = origin.Offset(Round(q.X - _start.X), Round(q.Y - _start.Y)).MoveInside(Bounds);
                break;

            case Mode.Resize:
                Selection = Resize(_before!.Value, _handle, Round(q.X), Round(q.Y));
                break;

            default:
                return false;
        }
        return Selection != old;
    }

    public void PointerUp(PointD p)
    {
        if (_mode != Mode.Idle)
            PointerMove(p);
        _mode = Mode.Idle;
        _before = null;
    }

    /// <summary>Aborts the active drag and restores the frame as it was before it.</summary>
    public void CancelDrag()
    {
        if (_mode == Mode.Idle)
            return;
        Selection = _before;
        _mode = Mode.Idle;
        _before = null;
    }

    /// <summary>Moves the frame by whole pixels, staying inside bounds. Returns true when it moved.</summary>
    public bool Nudge(int dx, int dy)
    {
        if (Selection is not { } r || IsDragging)
            return false;
        Selection = r.Offset(dx, dy).MoveInside(Bounds);
        return Selection != r;
    }

    public void Clear()
    {
        Selection = null;
        _mode = Mode.Idle;
        _before = null;
    }

    private PixelRect Resize(PixelRect r, SelectionHandle handle, int x, int y)
    {
        int left = r.Left, top = r.Top, right = r.Right, bottom = r.Bottom;
        switch (handle)
        {
            case SelectionHandle.TopLeft: left = x; top = y; break;
            case SelectionHandle.Top: top = y; break;
            case SelectionHandle.TopRight: right = x; top = y; break;
            case SelectionHandle.Right: right = x; break;
            case SelectionHandle.BottomRight: right = x; bottom = y; break;
            case SelectionHandle.Bottom: bottom = y; break;
            case SelectionHandle.BottomLeft: left = x; bottom = y; break;
            case SelectionHandle.Left: left = x; break;
        }
        // Dragging an edge past the opposite one flips the frame instead of collapsing it.
        return EnsureNotEmpty(PixelRect.FromCorners(left, top, right, bottom));
    }

    /// <summary>Keeps at least 1×1 px so the frame never degenerates while dragging.</summary>
    private PixelRect EnsureNotEmpty(PixelRect r)
    {
        int width = Math.Max(1, r.Width);
        int height = Math.Max(1, r.Height);
        return (r with { Width = width, Height = height }).MoveInside(Bounds);
    }

    private PointD Clamp(PointD p) =>
        new(Math.Clamp(p.X, Bounds.Left, Bounds.Right), Math.Clamp(p.Y, Bounds.Top, Bounds.Bottom));

    private static int Round(double v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
}
