using System.Windows.Input;
using System.Windows.Media;
using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.App.Editor.Tools;

/// <summary>
/// Draws a shape spanned by one drag (ellipse, arrow). <paramref name="create"/> builds it from the style, the two
/// points and whether Shift is held. With <paramref name="twoClicks"/> (the arrow), a click without a drag fixes the
/// first point and the next click the second, with a live preview in between; otherwise a plain click draws nothing.
/// </summary>
internal sealed class DragShapeTool(
    EditorSession session,
    ViewTransform view,
    ShapeKind kind,
    Func<ShapeStyle, PointD, PointD, bool, Shape> create,
    bool twoClicks = false) : ITool
{
    public ShapeKind? Kind => kind;

    private const double MinDragDip = 3;

    private PointD _start;
    private bool _down;
    private bool _waitingForSecond; // two-click mode: first point fixed, the pointer moves freely

    public bool IsBusy => _down || _waitingForSecond;

    public Cursor CursorAt(PointD p) => Cursors.Cross;

    public void PointerDown(PointD p, ModifierKeys modifiers, int clickCount)
    {
        if (_waitingForSecond)
        {
            // Second click: finish at this point (unless it is on the first one).
            _waitingForSecond = false;
            PointerMove(p, modifiers);
            Finish();
            return;
        }
        _start = p;
        _down = true;
        session.Draft = null;
    }

    public void PointerMove(PointD p, ModifierKeys modifiers)
    {
        if (!_down && !_waitingForSecond)
            return;
        if (session.Draft is null && PointD.Distance(p, _start) < MinDragDip * view.SceneUnitsPerDip)
            return;

        var shape = create(session.StyleFor(kind), _start, p, modifiers.HasFlag(ModifierKeys.Shift));
        session.Draft = session.Draft is { } existing ? shape.WithId(existing.Id) : shape;
        session.Invalidate();
    }

    public void PointerUp(PointD p, ModifierKeys modifiers)
    {
        if (!_down)
            return;
        PointerMove(p, modifiers);
        _down = false;
        if (session.Draft is null && twoClicks)
        {
            _waitingForSecond = true; // a click: the first point is set, the second click finishes
            return;
        }
        Finish();
    }

    private void Finish()
    {
        if (session.Draft is { } draft)
        {
            session.Draft = null;
            session.Execute(new AddShapesCommand([draft]));
            session.Created(draft.Id);
        }
    }

    public bool Commit() => false;

    public bool Cancel()
    {
        if (!IsBusy)
            return false;
        _down = false;
        _waitingForSecond = false;
        session.Draft = null;
        session.Invalidate();
        return true;
    }

    public void RenderOverlay(DrawingContext dc, ViewTransform view)
    {
    }
}
