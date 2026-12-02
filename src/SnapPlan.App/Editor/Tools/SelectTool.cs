using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.App.Editor.Tools;

/// <summary>
/// Select, move and resize. Click selects (Shift toggles); drag on a shape moves the selection; a single
/// selected shape shows handles. Dragging on empty space draws a selection window, AutoCAD style:
/// left→right selects shapes fully inside, right→left selects shapes it touches.
/// Holding Ctrl when the move drag is dropped leaves the originals and drops copies instead (one undo step).
/// </summary>
internal sealed class SelectTool(EditorSession session, ViewTransform view) : ITool
{
    public const double HitToleranceDip = 5;
    public const double HandleToleranceDip = 6;
    private const double MoveThresholdDip = 3;

    private static readonly Brush WindowFill = Frozen(new SolidColorBrush(Color.FromArgb(40, 47, 111, 222)));
    private static readonly Brush CrossingFill = Frozen(new SolidColorBrush(Color.FromArgb(40, 22, 163, 74)));
    private static readonly Pen WindowPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(47, 111, 222)), 1));
    private static readonly Pen CrossingPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(22, 163, 74)), 1) { DashStyle = DashStyles.Dash });

    private enum Mode { Idle, Marquee, Move, Resize }

    private Mode _mode;
    private PointD _start;
    private PointD _current;
    private bool _moved;
    private bool _additive;
    private int _handle;
    private List<Shape> _originals = [];
    private Shape? _resizeBase; // the shape whose handle is dragged (an outline with a just-inserted vertex, or the original)
    private List<Guid> _copyIds = [];

    public ShapeKind? Kind => null;

    public bool IsBusy => _mode != Mode.Idle;

    private double Tolerance => HitToleranceDip * view.SceneUnitsPerDip;

    public Cursor CursorAt(PointD p)
    {
        if (HandleAt(p) is not null || InsertHandleAt(p) is not null)
            return Cursors.SizeAll;
        return session.HitTest(p, Tolerance) is not null ? Cursors.SizeAll : Cursors.Arrow;
    }

    public void PointerDown(PointD p, ModifierKeys modifiers, int clickCount)
    {
        // Double click on an arrow's bend handle straightens it.
        if (clickCount == 2 && HandleAt(p) is (ArrowShape arrow, 1))
        {
            var straight = arrow.Straightened();
            session.Execute(new ReplaceShapesCommand([arrow], [straight]));
            session.NotifyArrowBent(straight);
            _mode = Mode.Idle;
            return;
        }

        // Double click on an outline vertex removes it (a triangle stays).
        if (clickCount == 2 && HandleAt(p) is (var withVertex, int vertex) && withVertex.RemoveVertex(vertex) is { } fewer)
        {
            session.Execute(new ReplaceShapesCommand([withVertex], [fewer]));
            _mode = Mode.Idle;
            return;
        }

        // Double click on a text, leader or dimension edits its text.
        if (clickCount == 2 && session.HitTest(p, Tolerance) is { } textual && textual is TextShape or LeaderShape or DimensionShape)
        {
            _mode = Mode.Idle;
            session.TextEditing?.Edit(textual);
            return;
        }

        _start = _current = p;
        _moved = false;
        bool shift = modifiers.HasFlag(ModifierKeys.Shift);

        if (HandleAt(p) is (var shape, int index))
        {
            _mode = Mode.Resize;
            _handle = index;
            _originals = [shape];
            _resizeBase = shape;
            return;
        }

        // A "+" in the middle of an outline edge: a new vertex there, dragged right away (a click just adds it).
        if (InsertHandleAt(p) is (var outline, int edge) && outline.InsertVertex(edge, outline.InsertHandles[edge]) is { } inserted)
        {
            _mode = Mode.Resize;
            _handle = edge + 1;
            _originals = [outline];
            _resizeBase = inserted;
            session.Preview[outline.Id] = inserted;
            _moved = true;
            session.Invalidate();
            return;
        }

        var hit = session.HitTest(p, Tolerance);
        if (hit is not null)
        {
            if (shift)
            {
                session.Toggle(hit.Id);
                _mode = Mode.Idle;
                return;
            }
            if (!session.IsSelected(hit.Id))
                session.Select([hit.Id]);
            _mode = Mode.Move;
            _originals = session.SelectedShapes.ToList();
            _copyIds = _originals.Select(_ => Guid.NewGuid()).ToList(); // stable ids: the copy's sketch wobble doesn't flicker
            return;
        }

        _additive = shift;
        if (!shift)
            session.ClearSelection();
        _mode = Mode.Marquee;
    }

    public void PointerMove(PointD p, ModifierKeys modifiers)
    {
        _current = p;
        switch (_mode)
        {
            case Mode.Resize:
                session.Preview[_originals[0].Id] = (_resizeBase ?? _originals[0]).MoveHandle(_handle, p, modifiers.HasFlag(ModifierKeys.Shift));
                _moved = true;
                break;
            case Mode.Move:
                if (!_moved && PointD.Distance(p, _start) < MoveThresholdDip * view.SceneUnitsPerDip)
                    return;
                _moved = true;
                var d = p - _start;
                session.Preview.Clear();
                session.Ghosts.Clear();
                if (modifiers.HasFlag(ModifierKeys.Control))
                {
                    for (int i = 0; i < _originals.Count; i++)
                        session.Ghosts.Add(_originals[i].Translate(d.X, d.Y).WithId(_copyIds[i]));
                }
                else
                {
                    foreach (var s in _originals)
                        session.Preview[s.Id] = s.Translate(d.X, d.Y);
                }
                break;
            case Mode.Marquee:
                break;
            default:
                return;
        }
        session.Invalidate();
    }

    public void PointerUp(PointD p, ModifierKeys modifiers)
    {
        if (_mode == Mode.Idle)
            return;
        PointerMove(p, modifiers);

        switch (_mode)
        {
            case Mode.Move when _moved && session.Ghosts.Count > 0:
                var copies = session.Ghosts.ToList();
                session.Ghosts.Clear();
                session.Execute(new AddShapesCommand(copies));
                session.Select(copies.Select(c => c.Id));
                break;
            case Mode.Move or Mode.Resize when _moved:
                var after = _originals.Select(s => session.Preview[s.Id]).ToList();
                session.Preview.Clear();
                session.Execute(new ReplaceShapesCommand(_originals, after));
                if (_mode == Mode.Resize && _handle == 1 && after[0] is ArrowShape bent)
                    session.NotifyArrowBent(bent);
                break;
            case Mode.Marquee:
                SelectInWindow();
                break;
        }

        session.Preview.Clear();
        session.Ghosts.Clear();
        _mode = Mode.Idle;
        session.Invalidate();
    }

    public bool Commit() => false;

    public bool Cancel()
    {
        if (_mode == Mode.Idle)
            return false;
        _mode = Mode.Idle;
        session.Preview.Clear();
        session.Ghosts.Clear();
        session.Invalidate();
        return true;
    }

    public void RenderOverlay(DrawingContext dc, ViewTransform v)
    {
        if (_mode != Mode.Marquee)
            return;
        var rect = new Rect(v.ToView(_start), v.ToView(_current));
        bool crossing = _current.X < _start.X;
        dc.DrawRectangle(crossing ? CrossingFill : WindowFill, crossing ? CrossingPen : WindowPen, rect);
    }

    private void SelectInWindow()
    {
        var window = RectD.FromCorners(_start, _current);
        if (window.Width * view.Scale < MoveThresholdDip && window.Height * view.Scale < MoveThresholdDip)
            return; // A plain click on empty space: selection already cleared.
        bool crossing = _current.X < _start.X;
        var ids = session.Scene.Shapes
            .Where(s => crossing ? window.IntersectsWith(s.VisualBounds) : window.Contains(s.VisualBounds))
            .Select(s => s.Id);
        session.Select(ids, add: _additive);
    }

    /// <summary>The "+" (add-vertex) handle of the single selected outline under <paramref name="p"/>, if any.</summary>
    private (Shape Shape, int Edge)? InsertHandleAt(PointD p)
    {
        if (session.Selection.Count != 1)
            return null;
        var shape = session.SelectedShapes[0];
        double tolerance = HandleToleranceDip * view.SceneUnitsPerDip;
        var handles = shape.InsertHandles;
        for (int i = 0; i < handles.Count; i++)
        {
            if (Math.Abs(handles[i].X - p.X) <= tolerance && Math.Abs(handles[i].Y - p.Y) <= tolerance)
                return (shape, i);
        }
        return null;
    }

    /// <summary>The handle of the single selected shape under <paramref name="p"/>, if any.</summary>
    private (Shape Shape, int Index)? HandleAt(PointD p)
    {
        if (session.Selection.Count != 1)
            return null;
        var shape = session.SelectedShapes[0];
        double tolerance = HandleToleranceDip * view.SceneUnitsPerDip;
        var handles = shape.Handles;
        for (int i = 0; i < handles.Count; i++)
        {
            if (Math.Abs(handles[i].X - p.X) <= tolerance && Math.Abs(handles[i].Y - p.Y) <= tolerance)
                return (shape, i);
        }
        return null;
    }

    private static T Frozen<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }
}
