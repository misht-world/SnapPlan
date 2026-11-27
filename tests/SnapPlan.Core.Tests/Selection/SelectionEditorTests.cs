using SnapPlan.Core.Geometry;
using SnapPlan.Core.Selection;

namespace SnapPlan.Core.Tests.Selection;

public class SelectionEditorTests
{
    private const double Tol = 4;
    private static readonly PixelRect Monitor = new(0, 0, 1000, 800);

    private static SelectionEditor Drag(SelectionEditor e, double x1, double y1, double x2, double y2)
    {
        e.PointerDown(new PointD(x1, y1), Tol);
        e.PointerMove(new PointD((x1 + x2) / 2, (y1 + y2) / 2));
        e.PointerMove(new PointD(x2, y2));
        e.PointerUp(new PointD(x2, y2));
        return e;
    }

    private static SelectionEditor WithSelection(PixelRect r) => Drag(new SelectionEditor(Monitor), r.Left, r.Top, r.Right, r.Bottom);

    [Fact]
    public void Drag_creates_selection()
    {
        var e = Drag(new SelectionEditor(Monitor), 100, 100, 300, 250);
        Assert.Equal(new PixelRect(100, 100, 200, 150), e.Selection);
        Assert.False(e.IsDragging);
    }

    [Fact]
    public void Drag_backwards_creates_normalized_selection()
    {
        var e = Drag(new SelectionEditor(Monitor), 300, 250, 100, 100);
        Assert.Equal(new PixelRect(100, 100, 200, 150), e.Selection);
    }

    [Fact]
    public void Click_without_drag_does_nothing()
    {
        var e = new SelectionEditor(Monitor);
        e.PointerDown(new PointD(100, 100), Tol);
        e.PointerMove(new PointD(101, 102));
        e.PointerUp(new PointD(102, 101));
        Assert.Null(e.Selection);
    }

    [Fact]
    public void Click_outside_existing_selection_keeps_it()
    {
        var e = WithSelection(new PixelRect(100, 100, 200, 150));
        e.PointerDown(new PointD(600, 600), Tol);
        e.PointerUp(new PointD(601, 600));
        Assert.Equal(new PixelRect(100, 100, 200, 150), e.Selection);
    }

    [Fact]
    public void Drag_outside_existing_selection_replaces_it()
    {
        var e = WithSelection(new PixelRect(100, 100, 200, 150));
        Drag(e, 500, 500, 600, 550);
        Assert.Equal(new PixelRect(500, 500, 100, 50), e.Selection);
    }

    [Fact]
    public void Creation_is_clamped_to_monitor()
    {
        var e = Drag(new SelectionEditor(Monitor), 900, 700, 1500, -300);
        Assert.Equal(new PixelRect(900, 0, 100, 700), e.Selection);
    }

    [Fact]
    public void Drag_inside_moves_selection()
    {
        var e = WithSelection(new PixelRect(100, 100, 200, 150));
        Drag(e, 200, 150, 250, 130);
        Assert.Equal(new PixelRect(150, 80, 200, 150), e.Selection);
    }

    [Fact]
    public void Move_stops_at_monitor_edge_without_resizing()
    {
        var e = WithSelection(new PixelRect(100, 100, 200, 150));
        Drag(e, 200, 150, 2000, -500);
        Assert.Equal(new PixelRect(800, 0, 200, 150), e.Selection);
    }

    [Theory]
    [InlineData(100, 100, SelectionHandle.TopLeft)]
    [InlineData(200, 98, SelectionHandle.Top)]
    [InlineData(303, 97, SelectionHandle.TopRight)]
    [InlineData(301, 200, SelectionHandle.Right)]
    [InlineData(300, 250, SelectionHandle.BottomRight)]
    [InlineData(200, 252, SelectionHandle.Bottom)]
    [InlineData(99, 250, SelectionHandle.BottomLeft)]
    [InlineData(102, 200, SelectionHandle.Left)]
    [InlineData(200, 200, SelectionHandle.Move)]
    [InlineData(50, 50, SelectionHandle.None)]
    [InlineData(200, 260, SelectionHandle.None)]
    public void HitTest_finds_handles(double x, double y, SelectionHandle expected)
    {
        var e = WithSelection(new PixelRect(100, 100, 200, 150));
        Assert.Equal(expected, e.HitTest(new PointD(x, y), Tol));
    }

    [Fact]
    public void HitTest_without_selection_is_none()
    {
        Assert.Equal(SelectionHandle.None, new SelectionEditor(Monitor).HitTest(new PointD(1, 1), Tol));
    }

    [Theory]
    [InlineData(SelectionHandle.TopLeft, 100, 100, 50, 60, 50, 60, 250, 190)]
    [InlineData(SelectionHandle.Right, 300, 200, 400, 999, 100, 100, 300, 150)]
    [InlineData(SelectionHandle.Bottom, 200, 250, 0, 300, 100, 100, 200, 200)]
    [InlineData(SelectionHandle.BottomRight, 300, 250, 320, 270, 100, 100, 220, 170)]
    public void Handles_resize(SelectionHandle _, double fromX, double fromY, double toX, double toY,
        int x, int y, int w, int h)
    {
        var e = WithSelection(new PixelRect(100, 100, 200, 150));
        Drag(e, fromX, fromY, toX, toY);
        Assert.Equal(new PixelRect(x, y, w, h), e.Selection);
    }

    [Fact]
    public void Dragging_edge_past_opposite_flips_frame()
    {
        var e = WithSelection(new PixelRect(100, 100, 200, 150));
        Drag(e, 300, 200, 40, 200); // right edge dragged left of the left edge
        Assert.Equal(new PixelRect(40, 100, 60, 150), e.Selection);
    }

    [Fact]
    public void Resize_never_collapses_to_zero()
    {
        var e = WithSelection(new PixelRect(100, 100, 200, 150));
        Drag(e, 300, 200, 100, 200);
        Assert.Equal(1, e.Selection!.Value.Width);
    }

    [Fact]
    public void Resize_is_clamped_to_monitor()
    {
        var e = WithSelection(new PixelRect(100, 100, 200, 150));
        Drag(e, 300, 250, 5000, 5000);
        Assert.Equal(new PixelRect(100, 100, 900, 700), e.Selection);
    }

    [Fact]
    public void Nudge_moves_and_clamps()
    {
        var e = WithSelection(new PixelRect(100, 100, 200, 150));
        Assert.True(e.Nudge(10, -1));
        Assert.Equal(new PixelRect(110, 99, 200, 150), e.Selection);
        Assert.True(e.Nudge(-1000, 0));
        Assert.Equal(new PixelRect(0, 99, 200, 150), e.Selection);
        Assert.False(e.Nudge(-1, 0));
    }

    [Fact]
    public void Nudge_without_selection_does_nothing()
    {
        Assert.False(new SelectionEditor(Monitor).Nudge(1, 1));
    }

    [Fact]
    public void CancelDrag_restores_previous_frame()
    {
        var e = WithSelection(new PixelRect(100, 100, 200, 150));
        e.PointerDown(new PointD(200, 200), Tol);
        e.PointerMove(new PointD(400, 400));
        e.CancelDrag();
        Assert.Equal(new PixelRect(100, 100, 200, 150), e.Selection);
        Assert.False(e.IsDragging);
    }

    [Fact]
    public void ActiveHandle_reports_drag_kind()
    {
        var e = WithSelection(new PixelRect(100, 100, 200, 150));
        e.PointerDown(new PointD(300, 250), Tol);
        Assert.Equal(SelectionHandle.BottomRight, e.ActiveHandle);
        e.PointerUp(new PointD(300, 250));
        Assert.Equal(SelectionHandle.None, e.ActiveHandle);
    }

    [Fact]
    public void Works_with_non_zero_monitor_origin()
    {
        var e = new SelectionEditor(new PixelRect(0, 0, 500, 500));
        Drag(e, 10, 10, 20, 20);
        Assert.Equal(new PixelRect(10, 10, 10, 10), e.Selection);
    }
}
