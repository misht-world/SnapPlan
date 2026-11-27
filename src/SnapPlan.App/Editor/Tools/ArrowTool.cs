using System.Windows.Input;
using System.Windows.Media;
using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.App.Editor.Tools;

/// <summary>Drag from start to end to draw a straight arrow; Shift snaps the angle to 15°. Bend it later by its mid handle.</summary>
internal sealed class ArrowTool(EditorSession session, ViewTransform view) : ITool
{
    private const double MinDragDip = 4;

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

        var arrow = ArrowShape.FromDrag(session.CurrentStyle, _start, p, modifiers.HasFlag(ModifierKeys.Shift));
        session.Draft = session.Draft is ArrowShape existing ? arrow with { Id = existing.Id } : arrow;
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
            session.Select([draft.Id]);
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
