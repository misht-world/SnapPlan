using System.Windows.Input;
using System.Windows.Media;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.App.Editor.Tools;

/// <summary>Text (T, SPEC §3.5): a click places the text and typing starts at once.</summary>
internal sealed class TextTool(EditorSession session) : ITool
{
    public ShapeKind? Kind => ShapeKind.Text;

    public bool IsBusy => false;

    public Cursor CursorAt(PointD p) => Cursors.IBeam;

    public void PointerDown(PointD p, ModifierKeys modifiers, int clickCount) => session.TextEditing?.BeginText(p);

    public void PointerMove(PointD p, ModifierKeys modifiers)
    {
    }

    public void PointerUp(PointD p, ModifierKeys modifiers)
    {
    }

    public bool Commit() => false;

    public bool Cancel() => false;

    public void RenderOverlay(DrawingContext dc, ViewTransform view)
    {
    }
}

/// <summary>
/// Leader (L, SPEC §3.2): press sets the anchor, drag sets where the text goes, release starts typing.
/// A click without a drag puts the text a little up and to the right.
/// </summary>
internal sealed class LeaderTool(EditorSession session, ViewTransform view) : ITool
{
    public ShapeKind? Kind => ShapeKind.Leader;

    private const double MinDragDip = 6;

    private PointD _anchor;
    private bool _down;

    public bool IsBusy => _down;

    public Cursor CursorAt(PointD p) => Cursors.Cross;

    public void PointerDown(PointD p, ModifierKeys modifiers, int clickCount)
    {
        _anchor = p;
        _down = true;
    }

    public void PointerMove(PointD p, ModifierKeys modifiers)
    {
        if (!_down)
            return;
        var style = session.StyleFor(ShapeKind.Leader);
        var size = TextFrame.Measure("", style, session.Measurer);
        session.Draft = new LeaderShape(Guid.Empty, style, _anchor, LeaderShape.PlaceText(_anchor, p, size, style), "", size);
        session.Invalidate();
    }

    public void PointerUp(PointD p, ModifierKeys modifiers)
    {
        if (!_down)
            return;
        _down = false;
        session.Draft = null;
        var at = PointD.Distance(p, _anchor) * view.Scale >= MinDragDip
            ? p
            : _anchor + new PointD(40, -30) * view.SceneUnitsPerDip;
        session.TextEditing?.BeginLeader(_anchor, at);
    }

    public bool Commit() => false;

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
