using SnapPlan.Core.Geometry;
using SnapPlan.Core.Layout;

namespace SnapPlan.Core.Tests.Layout;

public class EditorLayoutTests
{
    private static readonly PixelRect Work = new(0, 0, 1920, 1040);

    [Fact]
    public void Image_lands_exactly_over_the_selection()
    {
        var sel = new PixelRect(500, 300, 800, 400);
        var p = EditorLayout.Place(sel, Work, 1.0);

        Assert.Equal(1.0, p.Zoom);
        Assert.Equal(800 + 48, p.Client.Width);
        Assert.Equal(400 + 56 + 48, p.Client.Height);
        Assert.Equal(sel.X, p.Client.X + p.ImageOffset.X);
        Assert.Equal(sel.Y, p.Client.Y + p.ImageOffset.Y);
    }

    [Fact]
    public void Small_selection_gets_minimum_window_with_image_centred()
    {
        var sel = new PixelRect(900, 500, 120, 40);
        var p = EditorLayout.Place(sel, Work, 1.0);

        Assert.Equal(640, p.Client.Width);
        Assert.Equal(400, p.Client.Height);
        Assert.Equal((640 - 120) / 2.0, p.ImageOffset.X);
        Assert.Equal(sel.X, p.Client.X + p.ImageOffset.X);
        Assert.Equal(sel.Y, p.Client.Y + p.ImageOffset.Y);
    }

    [Fact]
    public void Selection_at_top_edge_shifts_window_down_below_title_bar()
    {
        var p = EditorLayout.Place(new PixelRect(300, 0, 400, 200), Work, 1.0);
        Assert.Equal(32, p.Client.Y);
        Assert.Equal(1.0, p.Zoom);
    }

    [Fact]
    public void Selection_at_bottom_right_shifts_window_into_work_area()
    {
        var p = EditorLayout.Place(new PixelRect(1700, 950, 220, 90), Work, 1.0);
        Assert.True(p.Client.Right <= Work.Right);
        Assert.True(p.Client.Bottom <= Work.Bottom);
    }

    [Fact]
    public void Full_screen_capture_is_zoomed_to_fit_work_area()
    {
        var p = EditorLayout.Place(new PixelRect(0, 0, 1920, 1080), Work, 1.0);

        Assert.True(p.Zoom < 1);
        Assert.Equal(Work.Width, p.Client.Width);
        Assert.Equal(Work.Height - 32, p.Client.Height);
        Assert.True(1080 * p.Zoom <= p.Client.Height - 56 - 48 + 0.5);
        Assert.True(1920 * p.Zoom <= p.Client.Width - 48 + 0.5);
    }

    [Fact]
    public void Margins_scale_with_dpi()
    {
        var p = EditorLayout.Place(new PixelRect(600, 400, 900, 500), new PixelRect(0, 0, 2880, 1560), 1.5);
        Assert.Equal(900 + 72, p.Client.Width);
        Assert.Equal(500 + 84 + 72, p.Client.Height);
    }

    [Fact]
    public void Works_on_a_secondary_monitor_with_negative_origin()
    {
        var work = new PixelRect(-1920, 0, 1920, 1040);
        var sel = new PixelRect(-1500, 200, 400, 300);
        var p = EditorLayout.Place(sel, work, 1.0);
        Assert.Equal(sel.X, p.Client.X + p.ImageOffset.X);
        Assert.True(p.Client.Left >= work.Left && p.Client.Right <= work.Right);
    }
}
