using SnapPlan.Core.Geometry;
using SnapPlan.Core.Selection;

namespace SnapPlan.Core.Tests.Selection;

public class SelectionEditorTests
{
    private static readonly PixelRect Monitor = new(0, 0, 1000, 800);

    private static PixelRect? Drag(SelectionEditor e, double x1, double y1, double x2, double y2)
    {
        e.PointerDown(new PointD(x1, y1));
        e.PointerMove(new PointD((x1 + x2) / 2, (y1 + y2) / 2));
        e.PointerMove(new PointD(x2, y2));
        return e.PointerUp(new PointD(x2, y2));
    }

    [Fact]
    public void Drag_creates_selection()
    {
        var e = new SelectionEditor(Monitor);
        Assert.Equal(new PixelRect(100, 100, 200, 150), Drag(e, 100, 100, 300, 250));
        Assert.Equal(new PixelRect(100, 100, 200, 150), e.Selection);
        Assert.False(e.IsDragging);
    }

    [Fact]
    public void Drag_backwards_creates_normalized_selection()
    {
        Assert.Equal(new PixelRect(100, 100, 200, 150), Drag(new SelectionEditor(Monitor), 300, 250, 100, 100));
    }

    [Fact]
    public void Click_without_drag_returns_nothing()
    {
        var e = new SelectionEditor(Monitor);
        e.PointerDown(new PointD(100, 100));
        e.PointerMove(new PointD(102, 103));
        Assert.Null(e.PointerUp(new PointD(103, 101)));
        Assert.Null(e.Selection);
    }

    [Fact]
    public void Creation_is_clamped_to_monitor()
    {
        Assert.Equal(new PixelRect(900, 0, 100, 700), Drag(new SelectionEditor(Monitor), 900, 700, 1500, -300));
    }

    [Fact]
    public void PointerMove_reports_changes_only_after_threshold()
    {
        var e = new SelectionEditor(Monitor);
        e.PointerDown(new PointD(100, 100));
        Assert.False(e.PointerMove(new PointD(103, 100)));
        Assert.True(e.PointerMove(new PointD(110, 100)));
    }

    [Fact]
    public void New_press_discards_previous_frame()
    {
        var e = new SelectionEditor(Monitor);
        Drag(e, 100, 100, 300, 250);
        e.PointerDown(new PointD(500, 500));
        Assert.Null(e.Selection);
    }

    [Fact]
    public void Clear_resets_everything()
    {
        var e = new SelectionEditor(Monitor);
        e.PointerDown(new PointD(1, 1));
        e.PointerMove(new PointD(50, 50));
        e.Clear();
        Assert.Null(e.Selection);
        Assert.False(e.IsDragging);
    }
}
