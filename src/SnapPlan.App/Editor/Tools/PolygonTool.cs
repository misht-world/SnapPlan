using System.Windows.Input;
using System.Windows.Media;
using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.App.Editor.Tools;

/// <summary>
/// Click-by-click outline for filled contours (F) and revision clouds (C), SPEC §3.3–3.4: each click adds a vertex;
/// double click, Enter or a click on the first vertex closes it; Esc cancels. Shift + drag (as the first action)
/// draws a rectangular one. <paramref name="create"/> turns the closed vertex list into the shape.
/// </summary>
internal sealed class PolygonTool(
    EditorSession session,
    ViewTransform view,
    ShapeKind kind,
    Func<ShapeStyle, IReadOnlyList<PointD>, Shape> create) : ITool
{
    public ShapeKind? Kind => kind;

    private const double CloseDistanceDip = 8;
    private const double MinDragDip = 3;

    private readonly List<PointD> _points = [];
    private PointD _cursor;
    private bool _rectDrag;
    private PointD _dragStart;

    public bool IsBusy => _points.Count > 0 || _rectDrag;

    public Cursor CursorAt(PointD p) => Cursors.Cross;

    public void PointerDown(PointD p, ModifierKeys modifiers, int clickCount)
    {
        if (_points.Count == 0 && modifiers.HasFlag(ModifierKeys.Shift))
        {
            _rectDrag = true;
            _dragStart = p;
            return;
        }
        if (clickCount >= 2 && _points.Count > 0)
        {
            // The first click of the double click already added the last vertex.
            Finish();
            return;
        }
        if (_points.Count >= 3 && PointD.Distance(p, _points[0]) <= CloseDistanceDip * view.SceneUnitsPerDip)
        {
            Finish();
            return;
        }
        _points.Add(p);
        _cursor = p;
        UpdateDraft();
    }

    public void PointerMove(PointD p, ModifierKeys modifiers)
    {
        _cursor = p;
        if (_rectDrag)
        {
            if (PointD.Distance(p, _dragStart) < MinDragDip * view.SceneUnitsPerDip)
                return;
            var r = RectD.FromCorners(_dragStart, p);
            session.Draft = create(session.StyleFor(kind), [r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft]);
            session.Invalidate();
            return;
        }
        if (_points.Count > 0)
            UpdateDraft();
    }

    public void PointerUp(PointD p, ModifierKeys modifiers)
    {
        if (!_rectDrag)
            return; // Click mode: vertices are added on press.
        _rectDrag = false;
        var r = RectD.FromCorners(_dragStart, p);
        session.Draft = null;
        if (r.Width * view.Scale < MinDragDip || r.Height * view.Scale < MinDragDip)
        {
            session.Invalidate();
            return;
        }
        Add(create(session.StyleFor(kind), [r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft]));
    }

    /// <summary>Enter closes the outline.</summary>
    public bool Commit()
    {
        if (_points.Count == 0)
            return false;
        Finish();
        return true;
    }

    public bool Cancel()
    {
        if (!IsBusy)
            return false;
        Reset();
        return true;
    }

    public void RenderOverlay(DrawingContext dc, ViewTransform v)
    {
        if (_points.Count < 3)
            return;
        // A ring on the first vertex: clicking it closes the outline.
        var first = v.ToView(_points[0]);
        var pen = new Pen(new SolidColorBrush(Color.FromRgb(47, 111, 222)), 1.5);
        pen.Freeze();
        dc.DrawEllipse(null, pen, first, CloseDistanceDip / 2 + 1, CloseDistanceDip / 2 + 1);
    }

    private void Finish()
    {
        // Drop a duplicate final vertex left by a double click.
        while (_points.Count >= 2 && PointD.Distance(_points[^1], _points[^2]) < 1)
            _points.RemoveAt(_points.Count - 1);
        if (_points.Count < 3)
        {
            Reset();
            return;
        }
        var shape = create(session.StyleFor(kind), _points.ToList());
        Reset();
        Add(shape);
    }

    private void Add(Shape shape)
    {
        session.Execute(new AddShapesCommand([shape]));
        session.Created(shape.Id);
    }

    private void Reset()
    {
        _points.Clear();
        _rectDrag = false;
        session.Draft = null;
        session.Invalidate();
    }

    /// <summary>While drawing, a plain open polyline through the clicks and the cursor.</summary>
    private void UpdateDraft()
    {
        session.Draft = new PolygonShape(Guid.Empty, session.StyleFor(kind) with { Fill = FillKind.None }, [.. _points, _cursor], Closed: false);
        session.Invalidate();
    }
}
