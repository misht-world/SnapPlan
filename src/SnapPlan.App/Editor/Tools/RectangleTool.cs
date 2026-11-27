using System.Windows.Input;
using System.Windows.Media;
using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.App.Editor.Tools;

/// <summary>Drag to draw a rectangle; Shift makes a square. The editor then switches to Select with it selected.</summary>
internal sealed class RectangleTool(EditorSession session, ViewTransform view) : ITool
{
    private const double MinDragDip = 3;

    private PointD _start;
    private bool _down;

    public bool IsBusy => _down;

    public Cursor CursorAt(PointD p) => Cursors.Cross;

    public void PointerDown(PointD p, ModifierKeys modifiers, int clickCount)
    {
        _start = p;
        _down = true;
        session.Draft = null;
    }

    public void PointerMove(PointD p, ModifierKeys modifiers)
    {
        if (!_down)
            return;
        if (session.Draft is null && PointD.Distance(p, _start) < MinDragDip * view.SceneUnitsPerDip)
            return;

        var shape = RectangleShape.FromDrag(session.CurrentStyle, _start, p, modifiers.HasFlag(ModifierKeys.Shift));
        session.Draft = session.Draft is RectangleShape existing ? shape with { Id = existing.Id } : shape;
        session.Invalidate();
    }

    public void PointerUp(PointD p, ModifierKeys modifiers)
    {
        if (!_down)
            return;
        PointerMove(p, modifiers);
        _down = false;
        if (session.Draft is { } draft)
        {
            session.Draft = null;
            session.Execute(new AddShapesCommand([draft]));
            session.Created(draft.Id);
        }
    }

    public bool Cancel()
    {
        if (!_down)
            return false;
        _down = false;
        session.Draft = null;
        session.Invalidate();
        return true;
    }

    public void RenderOverlay(DrawingContext dc, ViewTransform view)
    {
    }
}
