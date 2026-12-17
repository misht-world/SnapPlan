using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using SnapPlan.App.Editor.Tools;
using SnapPlan.App.Rendering;
using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;
using SnapPlan.Core.Rendering;
using Pen = System.Windows.Media.Pen;

namespace SnapPlan.App.Editor;

/// <summary>
/// The drawing surface of the editor: pasteboard, canvas (through <see cref="SceneRenderer"/>), selection
/// chrome and tool feedback. Routes pointer input to the active tool, and handles zoom and panning.
/// </summary>
internal sealed class CanvasView : FrameworkElement
{
    private const double HandleSizeDip = 7;
    private const double WheelPanDip = 48;

    private static readonly Pen SelectionPen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(47, 111, 222)), 1) { DashStyle = new DashStyle([4, 3], 0) });
    private static readonly Pen HandlePen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(47, 111, 222)), 1.2));
    private static readonly Pen CanvasEdgePen = Frozen(new Pen(new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)), 1));

    // Crop / extend handles: pills in the middle of each canvas side (SPEC §4б).
    private const double FrameHandleLengthDip = 26;
    private const double FrameHandleThicknessDip = 6;
    private const double FrameHandleReachDip = 5;
    private static readonly Pen FrameHandlePen = Frozen(new Pen(new SolidColorBrush(Color.FromRgb(0x6B, 0x72, 0x80)), 1));

    private FrameSide? _frameDrag;
    private PixelRect _frameStart;
    private PixelRect? _framePreview;

    private const double AutoPanZoneDip = 16;
    private const double AutoPanMaxStepDip = 24;

    private readonly EditorSession _session;
    private readonly DispatcherTimer _autoPan = new() { Interval = TimeSpan.FromMilliseconds(30) };
    private Point? _panFrom;

    // Drag responsiveness diagnostics (frames drawn while a tool drags), logged when the drag ends.
    private long _dragStarted;
    private int _dragFrames;

    public CanvasView(EditorSession session, ViewTransform view)
    {
        _session = session;
        View = view;
        Focusable = false;
        ClipToBounds = true;
        _session.Invalidated += InvalidateVisual;
        _autoPan.Tick += (_, _) => AutoPanTick();
        View.Changed += () =>
        {
            RenderOptions.SetBitmapScalingMode(this, View.Zoom >= 1 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
            InvalidateVisual();
        };
    }

    public ViewTransform View { get; }

    public ITool? Tool { get; set; }

    /// <summary>True while the Space key is held: left drag pans.</summary>
    public bool SpacePan { get; set; }

    public Brush Pasteboard { get; set; } = Brushes.LightGray;

    /// <summary>Right button pressed on the canvas: the window finishes a construction or repeats the last tool.</summary>
    public event Action? RightClicked;

    /// <summary>Whether to auto-pan toward a direction while dragging near the edge (false while the window can still grow).</summary>
    public Func<Vector, bool>? CanAutoPan { get; set; }

    /// <summary>Canvas area as currently drawn (with previews), in scene pixels.</summary>
    public PixelRect CurrentCanvas => _framePreview ?? _session.Scene.CanvasBoundsFor(_session.VisibleShapes.Concat(_session.Ghosts));

    protected override void OnRender(DrawingContext dc)
    {
        if (Tool is { IsBusy: true })
            _dragFrames++;
        // Crisp pixels at 100 %+ unless the screenshot is turned by an angle that is not a multiple of 90°.
        var scaling = View.Zoom >= 1 && _session.Scene.Rotation % 90 == 0 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality;
        if (RenderOptions.GetBitmapScalingMode(this) != scaling)
            RenderOptions.SetBitmapScalingMode(this, scaling);
        dc.DrawRectangle(Pasteboard, null, new Rect(0, 0, ActualWidth, ActualHeight));

        var shapes = _session.VisibleShapes.ToList();
        var canvas = _framePreview ?? _session.Scene.CanvasBoundsFor(shapes.Concat(_session.Ghosts));

        dc.PushTransform(new MatrixTransform(View.Matrix));
        var renderer = new WpfRenderer(dc, _session.Image);
        SceneRenderer.Render(_session.Scene, renderer, canvas, shapes);
        if (_session.Ghosts.Count > 0)
        {
            dc.PushOpacity(GhostOpacity);
            SceneRenderer.RenderShapes(_session.Scene, renderer, _session.Ghosts);
            dc.Pop();
        }
        dc.Pop();

        var edge = View.ToView(RectD.FromPixels(canvas));
        edge.Inflate(0.5, 0.5);
        dc.DrawRectangle(null, CanvasEdgePen, edge);

        DrawSelection(dc, shapes);
        Tool?.RenderOverlay(dc, View);
        if (Tool is not { IsBusy: true })
            DrawFrameHandles(dc, canvas);
    }

    private void DrawFrameHandles(DrawingContext dc, PixelRect canvas)
    {
        foreach (var side in Enum.GetValues<FrameSide>())
            dc.DrawRoundedRectangle(Brushes.White, FrameHandlePen, FrameHandleRect(canvas, side), 3, 3);
    }

    /// <summary>The pill of a side's handle, in view coordinates, centred on the side.</summary>
    private Rect FrameHandleRect(PixelRect canvas, FrameSide side)
    {
        var c = View.ToView(CanvasFrame.Handle(canvas, side));
        bool vertical = side is FrameSide.Left or FrameSide.Right;
        double w = vertical ? FrameHandleThicknessDip : FrameHandleLengthDip;
        double h = vertical ? FrameHandleLengthDip : FrameHandleThicknessDip;
        return new Rect(c.X - w / 2, c.Y - h / 2, w, h);
    }

    private FrameSide? FrameHandleAt(Point pos)
    {
        if (Tool is { IsBusy: true })
            return null;
        var canvas = CurrentCanvas;
        foreach (var side in Enum.GetValues<FrameSide>())
        {
            var r = FrameHandleRect(canvas, side);
            r.Inflate(FrameHandleReachDip, FrameHandleReachDip);
            if (r.Contains(pos))
                return side;
        }
        return null;
    }

    private void DrawSelection(DrawingContext dc, List<SnapPlan.Core.Model.Shape> shapes)
    {
        var selected = shapes.Where(s => _session.IsSelected(s.Id)).ToList();
        foreach (var s in selected)
        {
            var r = View.ToView(s.VisualBounds);
            r.Inflate(3, 3);
            dc.DrawRectangle(null, SelectionPen, r);
        }
        if (selected.Count != 1)
            return;
        var shape = selected[0];
        // "+" in the middle of each outline edge: drag (or click) to add a vertex.
        foreach (var plus in shape.InsertHandles)
        {
            var c = View.ToView(plus);
            double r = HandleSizeDip / 2 + 0.5;
            dc.DrawEllipse(Brushes.White, HandlePen, c, r, r);
            dc.DrawLine(HandlePen, new Point(c.X - r + 2, c.Y), new Point(c.X + r - 2, c.Y));
            dc.DrawLine(HandlePen, new Point(c.X, c.Y - r + 2), new Point(c.X, c.Y + r - 2));
        }
        var handles = shape.Handles;
        for (int i = 0; i < handles.Count; i++)
        {
            var c = View.ToView(handles[i]);
            if (shape is SnapPlan.Core.Model.ArrowShape && i == 1)
                dc.DrawEllipse(Brushes.White, HandlePen, c, HandleSizeDip / 2 + 0.5, HandleSizeDip / 2 + 0.5); // bend handle
            else
                dc.DrawRectangle(Brushes.White, HandlePen, new Rect(c.X - HandleSizeDip / 2, c.Y - HandleSizeDip / 2, HandleSizeDip, HandleSizeDip));
        }
    }

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        var pos = e.GetPosition(this);
        if (e.ChangedButton == MouseButton.Middle || (e.ChangedButton == MouseButton.Left && SpacePan))
        {
            _panFrom = pos;
            Cursor = Cursors.ScrollAll;
            CaptureMouse();
            e.Handled = true;
            return;
        }
        if (e.ChangedButton == MouseButton.Right)
        {
            RightClicked?.Invoke();
            e.Handled = true;
            return;
        }
        if (e.ChangedButton != MouseButton.Left || Tool is null)
            return;
        if (FrameHandleAt(pos) is { } side)
        {
            e.Handled = true;
            if (e.ClickCount == 2)
            {
                // Double click: back to the automatic canvas (screenshot plus marks).
                if (_session.Scene.Frame is not null)
                    _session.Execute(new SetFrameCommand(null));
                return;
            }
            _frameDrag = side;
            _frameStart = CurrentCanvas;
            CaptureMouse();
            return;
        }
        CaptureMouse();
        _dragStarted = System.Diagnostics.Stopwatch.GetTimestamp();
        _dragFrames = 0;
        Tool.PointerDown(View.ToScene(pos), Keyboard.Modifiers, e.ClickCount);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var pos = e.GetPosition(this);
        if (_panFrom is { } from)
        {
            View.Pan(pos - from);
            _panFrom = pos;
            return;
        }
        if (_frameDrag is { } dragged)
        {
            _framePreview = CanvasFrame.MoveSide(_frameStart, dragged, View.ToScene(pos));
            _session.Invalidate(); // repaint, and let the window grow when the canvas is extended
            return;
        }
        if (Tool is null)
            return;
        var p = View.ToScene(pos);
        if (!Tool.IsBusy && FrameHandleAt(pos) is { } hover)
        {
            Cursor = hover is FrameSide.Left or FrameSide.Right ? Cursors.SizeWE : Cursors.SizeNS;
            return;
        }
        if (Tool.IsBusy)
        {
            Tool.PointerMove(p, Keyboard.Modifiers);
            if (!_autoPan.IsEnabled && EdgeDirection(pos) != default)
                _autoPan.Start();
        }
        else
            Cursor = SpacePan ? Cursors.Hand : Tool.CursorAt(p);
    }

    /// <summary>Opacity of copies dragged off with Ctrl.</summary>
    private const double GhostOpacity = 0.5;

    /// <summary>A modifier key changed during a drag (e.g. Ctrl for copy): let the tool re-evaluate at the same pointer position.</summary>
    public void ModifiersChanged()
    {
        if (Tool is { IsBusy: true } tool && IsMouseCaptured)
            tool.PointerMove(View.ToScene(Mouse.GetPosition(this)), Keyboard.Modifiers);
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if (_panFrom is not null && (e.ChangedButton == MouseButton.Middle || e.ChangedButton == MouseButton.Left))
        {
            _panFrom = null;
            ReleaseOwnCapture();
            Cursor = SpacePan ? Cursors.Hand : null;
            return;
        }
        if (e.ChangedButton != MouseButton.Left)
            return;
        if (_frameDrag is not null)
        {
            var frame = _framePreview;
            _frameDrag = null;
            _framePreview = null;
            ReleaseOwnCapture();
            if (frame is { } f && f != _frameStart)
                _session.Execute(new SetFrameCommand(f)); // one undo step per drag
            else
                _session.Invalidate();
            return;
        }
        if (Tool is not { IsBusy: true } tool)
        {
            // A click the tool finished on press (Shift+click toggle, double click): just let the mouse go.
            ReleaseOwnCapture();
            return;
        }
        tool.PointerUp(View.ToScene(e.GetPosition(this)), Keyboard.Modifiers);
        ReleaseOwnCapture();
        var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(_dragStarted);
        if (elapsed.TotalMilliseconds > 200 && _dragFrames > 1)
            SnapPlan.App.Infrastructure.Log.Info($"Drag: {_dragFrames} frames in {elapsed.TotalMilliseconds:F0} ms " +
                $"({_dragFrames / elapsed.TotalSeconds:F0} fps), view {ActualWidth:F0}x{ActualHeight:F0} DIP");
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _panFrom = null;
        if (!_releasingCapture && _frameDrag is not null)
        {
            _frameDrag = null;
            _framePreview = null;
            _session.Invalidate();
        }
        // Only a capture taken away from us (Alt+Tab, a dialog) aborts the tool. Releasing it ourselves after a
        // click must not: click-by-click tools (contour, cloud) stay busy between clicks.
        if (!_releasingCapture && Tool is { IsBusy: true } tool)
            tool.Cancel();
    }

    private bool _releasingCapture;

    private void ReleaseOwnCapture()
    {
        if (!IsMouseCaptured)
            return;
        _releasingCapture = true;
        try
        {
            ReleaseMouseCapture();
        }
        finally
        {
            _releasingCapture = false;
        }
    }

    /// <summary>
    /// While a tool drags near (or past) the view edge and the window cannot grow that way, scroll the canvas
    /// so the shape can keep growing; the tool sees the pointer move in scene space.
    /// </summary>
    private void AutoPanTick()
    {
        var pos = Mouse.GetPosition(this);
        var direction = EdgeDirection(pos);
        if (Tool is not { IsBusy: true } tool || direction == default)
        {
            _autoPan.Stop();
            return;
        }
        // Per axis: pan only where the window has already reached the screen edge.
        var step = new Vector(
            direction.X != 0 && CanAutoPan?.Invoke(new Vector(direction.X, 0)) != false ? direction.X : 0,
            direction.Y != 0 && CanAutoPan?.Invoke(new Vector(0, direction.Y)) != false ? direction.Y : 0);
        if (step == default)
            return;
        View.Pan(-step);
        tool.PointerMove(View.ToScene(pos), Keyboard.Modifiers);
    }

    /// <summary>Pan step toward the edge the pointer is at, growing with the distance into or past the edge zone.</summary>
    private Vector EdgeDirection(Point pos)
    {
        static double Step(double v, double size)
        {
            if (v < AutoPanZoneDip)
                return -Math.Min(AutoPanMaxStepDip, (AutoPanZoneDip - v) / 2 + 2);
            if (v > size - AutoPanZoneDip)
                return Math.Min(AutoPanMaxStepDip, (v - (size - AutoPanZoneDip)) / 2 + 2);
            return 0;
        }
        return new Vector(Step(pos.X, ActualWidth), Step(pos.Y, ActualHeight));
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        double ticks = e.Delta / 120.0;
        var modifiers = Keyboard.Modifiers;
        if (modifiers.HasFlag(ModifierKeys.Control))
            View.ZoomAt(View.Zoom * Math.Pow(1.15, ticks), e.GetPosition(this));
        else if (modifiers.HasFlag(ModifierKeys.Shift))
            View.Pan(new Vector(ticks * WheelPanDip, 0));
        else
            View.Pan(new Vector(0, ticks * WheelPanDip));
        e.Handled = true;
    }

    private static T Frozen<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }
}
