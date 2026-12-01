using System.Windows.Input;
using System.Windows.Media;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.App.Editor.Tools;

/// <summary>
/// Dimension (D, SPEC §3.7), like AutoCAD's DIMALIGNED: click the first point, click the second (or drag from the
/// first to the second), move to place the dimension line and click; typing the text starts at once.
/// Shift while placing the line: horizontal or vertical, picked by where the pointer is (like DIMLINEAR).
/// Esc cancels.
/// </summary>
internal sealed class DimensionTool(EditorSession session, ViewTransform view) : ITool
{
    private const double MinDistanceDip = 4;

    private PointD? _p1;
    private PointD? _p2;
    private bool _pressed;

    public ShapeKind? Kind => ShapeKind.Dimension;

    public bool IsBusy => _p1 is not null;

    public Cursor CursorAt(PointD p) => Cursors.Cross;

    private double MinDistance => MinDistanceDip * view.SceneUnitsPerDip;

    public void PointerDown(PointD p, ModifierKeys modifiers, int clickCount)
    {
        _pressed = true;
        if (_p1 is not { } p1)
        {
            _p1 = p;
            return;
        }
        if (_p2 is null)
        {
            if (PointD.Distance(p, p1) >= MinDistance)
                _p2 = p;
            UpdateDraft(p, modifiers);
            return;
        }
        Finish(p, modifiers);
    }

    public void PointerMove(PointD p, ModifierKeys modifiers)
    {
        if (_p1 is null)
            return;
        UpdateDraft(p, modifiers);
    }

    public void PointerUp(PointD p, ModifierKeys modifiers)
    {
        // Dragging from the first point sets the second one on release.
        if (_pressed && _p1 is { } p1 && _p2 is null && PointD.Distance(p, p1) >= MinDistance)
            _p2 = p;
        _pressed = false;
        UpdateDraft(p, modifiers);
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

    private void UpdateDraft(PointD p, ModifierKeys modifiers)
    {
        session.Draft = Build(p, modifiers);
        session.Invalidate();
    }

    /// <summary>The dimension as it would be with the pointer at <paramref name="p"/>, or null while too short.</summary>
    private DimensionShape? Build(PointD p, ModifierKeys modifiers)
    {
        if (_p1 is not { } p1)
            return null;
        var style = session.StyleFor(ShapeKind.Dimension);
        var empty = new SizeD(0, 0);
        if (_p2 is not { } p2)
        {
            // Still picking the second point: a dimension lying on the measured line.
            return PointD.Distance(p, p1) < MinDistance ? null : DimensionShape.Create(style, p1, p, p, DimensionAxis.Aligned, "", empty);
        }
        var axis = modifiers.HasFlag(ModifierKeys.Shift) ? DimensionShape.OrthogonalAxis(p1, p2, p) : DimensionAxis.Aligned;
        return DimensionShape.Create(style, p1, p2, p, axis, "", empty);
    }

    private void Finish(PointD p, ModifierKeys modifiers)
    {
        var shape = Build(p, modifiers);
        Reset();
        if (shape is not null)
            session.TextEditing?.BeginDimension(shape);
    }

    private void Reset()
    {
        _p1 = null;
        _p2 = null;
        _pressed = false;
        session.Draft = null;
        session.Invalidate();
    }
}
