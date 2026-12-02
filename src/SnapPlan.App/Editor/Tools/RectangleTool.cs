using System.Windows.Input;
using System.Windows.Media;
using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.App.Editor.Tools;

/// <summary>
/// Rectangle (R, SPEC §3.6), two ways:
/// <list type="bullet">
/// <item>press and drag: an axis-aligned rectangle, as before (Shift: square);</item>
/// <item>click, click, click: by three points — the first two give one side at any angle (Shift: 15° steps), the
/// third how wide it is (Shift: square). Esc cancels.</item>
/// </list>
/// </summary>
internal sealed class RectangleTool(EditorSession session, ViewTransform view) : ITool
{
    private const double MinDragDip = 3;

    private PointD _start;
    private bool _down;
    private bool _dragging;
    private PointD? _p1;
    private PointD? _p2;

    public ShapeKind? Kind => ShapeKind.Rectangle;

    public bool IsBusy => _down || _p1 is not null;

    public Cursor CursorAt(PointD p) => Cursors.Cross;

    private double MinDistance => MinDragDip * view.SceneUnitsPerDip;

    private ShapeStyle Style => session.StyleFor(ShapeKind.Rectangle);

    public void PointerDown(PointD p, ModifierKeys modifiers, int clickCount)
    {
        bool shift = modifiers.HasFlag(ModifierKeys.Shift);
        if (_p1 is not { } p1)
        {
            _start = p;
            _down = true;
            _dragging = false;
            return;
        }
        if (_p2 is null)
        {
            var second = shift ? Angles.Snap(p1, p) : p;
            if (PointD.Distance(second, p1) >= MinDistance)
                _p2 = second;
            Preview(p, modifiers);
            return;
        }
        Finish(RectangleShape.FromThreePoints(Style, p1, _p2.Value, p, shift));
    }

    public void PointerMove(PointD p, ModifierKeys modifiers)
    {
        if (_down && _p1 is null)
        {
            if (!_dragging && PointD.Distance(p, _start) < MinDistance)
                return;
            _dragging = true;
            Draft(RectangleShape.FromDrag(Style, _start, p, modifiers.HasFlag(ModifierKeys.Shift)));
            return;
        }
        if (_p1 is not null)
            Preview(p, modifiers);
    }

    public void PointerUp(PointD p, ModifierKeys modifiers)
    {
        if (!_down)
            return;
        _down = false;
        if (_dragging)
        {
            var shape = RectangleShape.FromDrag(Style, _start, p, modifiers.HasFlag(ModifierKeys.Shift));
            Finish(shape);
            return;
        }
        // A click without a drag starts the three-point rectangle.
        if (_p1 is null)
            _p1 = _start;
    }

    public bool Commit() => false;

    public bool Cancel()
    {
        if (!IsBusy)
            return false;
        Reset();
        return true;
    }

    public void RenderOverlay(DrawingContext dc, ViewTransform v)
    {
    }

    /// <summary>The rectangle as it would be with the pointer at <paramref name="p"/>: a line while picking the second point.</summary>
    private void Preview(PointD p, ModifierKeys modifiers)
    {
        if (_p1 is not { } p1)
            return;
        bool shift = modifiers.HasFlag(ModifierKeys.Shift);
        if (_p2 is { } p2)
            Draft(RectangleShape.FromThreePoints(Style, p1, p2, p, shift));
        else
        {
            var second = shift ? Angles.Snap(p1, p) : p;
            Draft(RectangleShape.FromThreePoints(Style, p1, second, second, square: false));
        }
    }

    private void Draft(Shape shape)
    {
        session.Draft = session.Draft is { } existing ? shape.WithId(existing.Id) : shape;
        session.Invalidate();
    }

    private void Finish(RectangleShape shape)
    {
        Reset();
        if (shape.Rect.Width * view.Scale < MinDragDip || shape.Rect.Height * view.Scale < MinDragDip)
            return; // too small to be meant
        session.Execute(new AddShapesCommand([shape]));
        session.Created(shape.Id);
    }

    private void Reset()
    {
        _down = false;
        _dragging = false;
        _p1 = null;
        _p2 = null;
        session.Draft = null;
        session.Invalidate();
    }
}
