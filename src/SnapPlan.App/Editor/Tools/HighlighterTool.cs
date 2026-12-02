using System.Windows.Input;
using System.Windows.Media;
using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.App.Editor.Tools;

/// <summary>
/// Highlighter (M, SPEC §3.8): drag to paint a translucent stroke by hand; with Shift held it is a straight line
/// from where the drag started. A click leaves a round dot.
/// </summary>
internal sealed class HighlighterTool(EditorSession session, ViewTransform view) : ITool
{
    /// <summary>Pointer moves shorter than this are not recorded.</summary>
    private const double MinStepDip = 1;

    /// <summary>The recorded path is thinned to within this distance (invisible under a 12+ DIP stroke).</summary>
    private const double SimplifyDip = 0.75;

    private readonly List<PointD> _points = [];
    private PointD _current;
    private bool _straight;

    public ShapeKind? Kind => ShapeKind.Highlighter;

    public bool IsBusy => _points.Count > 0;

    public Cursor CursorAt(PointD p) => Cursors.Cross;

    public void PointerDown(PointD p, ModifierKeys modifiers, int clickCount)
    {
        _points.Clear();
        _points.Add(p);
        _current = p;
        UpdateDraft(modifiers);
    }

    public void PointerMove(PointD p, ModifierKeys modifiers)
    {
        if (_points.Count == 0)
            return;
        _current = p;
        if (PointD.Distance(p, _points[^1]) >= MinStepDip * view.SceneUnitsPerDip)
            _points.Add(p);
        UpdateDraft(modifiers);
    }

    public void PointerUp(PointD p, ModifierKeys modifiers)
    {
        if (_points.Count == 0)
            return;
        PointerMove(p, modifiers);
        var shape = Build(SimplifyDip * view.SceneUnitsPerDip);
        Reset();
        session.Execute(new AddShapesCommand([shape]));
        session.Created(shape.Id);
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

    private void UpdateDraft(ModifierKeys modifiers)
    {
        _straight = modifiers.HasFlag(ModifierKeys.Shift);
        session.Draft = Build(tolerance: 0);
        session.Invalidate();
    }

    private HighlighterShape Build(double tolerance)
    {
        var style = session.StyleFor(ShapeKind.Highlighter);
        IReadOnlyList<PointD> points = _straight && PointD.Distance(_points[0], _current) > 0 ? [_points[0], _current] : _points.ToList();
        return HighlighterShape.Create(style, points, tolerance);
    }

    private void Reset()
    {
        _points.Clear();
        _straight = false;
        session.Draft = null;
        session.Invalidate();
    }
}
