using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;
using SnapPlan.Core.Rendering;
using SnapPlan.Core.Settings;

namespace SnapPlan.Core.Tests.Model;

public class CloudEdgeTests
{
    private static readonly ShapeStyle Cloudy = ShapeStyle.Default(1) with { Line = LinePattern.Cloud };

    [Fact]
    public void Rectangle_with_cloud_line_draws_the_same_arcs_as_a_cloud()
    {
        var rect = RectangleShape.FromDrag(Cloudy, new(0, 0), new(100, 60), false);
        var cloud = CloudShape.Rectangle(Cloudy, new(0, 0), new(100, 60), Cloudy.CloudArc);
        Assert.Equal(cloud.Parts.Single().Path.Figures[0].Segments, rect.Parts.Single().Path.Figures[0].Segments);
        Assert.Equal(cloud.Bounds, rect.Bounds);
        Assert.True(rect.Bounds.Width > 100); // arcs bulge outward
    }

    [Fact]
    public void Ellipse_cloud_has_even_arcs_about_the_arc_length_apart()
    {
        var ellipse = EllipseShape.FromDrag(Cloudy, new(0, 0), new(200, 100), false);
        var vertices = CloudEdge.EllipseVertices(ellipse.Rect, 20);
        var gaps = vertices.Select((v, i) => PointD.Distance(v, vertices[(i + 1) % vertices.Count])).ToList();
        Assert.InRange(gaps.Average(), 17, 23);
        Assert.True(gaps.Max() - gaps.Min() < 1.5); // evenly spaced along the perimeter
        var arcs = ellipse.Parts.Single().Path.Figures.Single().Segments;
        Assert.All(arcs, s => Assert.IsType<ArcSegment>(s));
        Assert.Equal(vertices.Count, arcs.Count);
    }

    [Fact]
    public void Cloud_edge_keeps_fill_and_hit_testing_on_the_scalloped_outline()
    {
        var rect = RectangleShape.FromDrag(Cloudy with { Fill = FillKind.Solid }, new(0, 0), new(100, 60), false);
        Assert.True(rect.HitTest(new(50, 30), 1));
        Assert.True(rect.FillRegion!.Count > 4);
        var outline = RectangleShape.FromDrag(Cloudy, new(0, 0), new(100, 60), false);
        Assert.False(outline.HitTest(new(50, 30), 1));
    }

    [Fact]
    public void Open_outline_while_drawing_stays_a_plain_line()
    {
        var open = new PolygonShape(Guid.NewGuid(), Cloudy, [new(0, 0), new(50, 0), new(50, 50)], Closed: false);
        Assert.IsType<LineSegment>(open.Parts.Single().Path.Figures[0].Segments[0]);
    }

    [Fact]
    public void Arc_length_follows_the_monitor_dpi()
    {
        Assert.Equal(30, ShapeStyle.Default(1.5).CloudArc);
        Assert.Equal(30, EditorPreferences.Default.StyleFor(ShapeKind.Rectangle, 1.5).CloudArc);
    }
}

public class HighlighterTests
{
    [Fact]
    public void Simplify_keeps_ends_and_corners_and_drops_noise()
    {
        PointD[] points = [new(0, 0), new(10, 0.2), new(20, -0.1), new(30, 0), new(30, 10), new(30, 20)];
        var simple = HighlighterShape.Simplify(points, 0.5);
        Assert.Equal([new(0, 0), new(30, 0), new(30, 20)], simple);
    }

    [Fact]
    public void Highlighter_is_drawn_under_everything()
    {
        var style = ShapeStyle.Default(1);
        var rect = RectangleShape.FromDrag(style, new(0, 0), new(10, 10), false);
        var text = TextShape.Create(style, new(0, 0), "a", new FakeMeasurer());
        var marker = HighlighterShape.Create(style, [new(0, 0), new(50, 0)], 0.5);
        Assert.Equal([marker, rect, text], Scene.InDrawOrder([rect, text, marker]));
    }

    [Fact]
    public void Highlighter_has_no_halo_and_hits_within_its_width()
    {
        var marker = HighlighterShape.Create(ShapeStyle.Default(1) with { Width = 20 }, [new(0, 0), new(100, 0)], 0.5);
        Assert.False(Scene.HasHalo(marker));
        Assert.True(marker.HitTest(new(50, 9), 0));
        Assert.False(marker.HitTest(new(50, 15), 2));
        Assert.Equal(102, marker.InkColor.A);
    }

    [Fact]
    public void Default_highlighter_style_is_yellow_wide_and_haloless()
    {
        var style = EditorPreferences.Default.StyleFor(ShapeKind.Highlighter, 1.5);
        Assert.Equal(HighlighterShape.DefaultColor, style.Color);
        Assert.Equal(30, style.Width);
        Assert.False(style.Halo);
        Assert.Equal(ShapeStyle.DefaultColor, EditorPreferences.Default.StyleFor(ShapeKind.Arrow, 1).Color);
    }

    [Fact]
    public void Highlighter_widths_survive_the_settings_file()
    {
        var p = EditorPreferences.Default.WithStyle(ShapeKind.Highlighter, ShapeStyle.Default(1) with { Width = 28 }, 1);
        Assert.Equal(28, new AppSettings().WithPreferences(p).ToPreferences().StyleDipFor(ShapeKind.Highlighter).WidthDip);
    }
}

public class CanvasFrameTests
{
    private static readonly PixelRect Frame = new(0, 0, 200, 100);

    [Fact]
    public void Sides_move_inward_to_crop_and_outward_to_extend()
    {
        Assert.Equal(new PixelRect(30, 0, 170, 100), CanvasFrame.MoveSide(Frame, FrameSide.Left, new(30.4, 50)));
        Assert.Equal(new PixelRect(0, -40, 200, 140), CanvasFrame.MoveSide(Frame, FrameSide.Top, new(100, -40)));
        Assert.Equal(new PixelRect(0, 0, 260, 100), CanvasFrame.MoveSide(Frame, FrameSide.Right, new(259.6, 0)));
        Assert.Equal(new PixelRect(0, 0, 200, 60), CanvasFrame.MoveSide(Frame, FrameSide.Bottom, new(0, 60)));
    }

    [Fact]
    public void Frame_never_collapses()
    {
        Assert.Equal(CanvasFrame.MinSize, CanvasFrame.MoveSide(Frame, FrameSide.Left, new(500, 0)).Width);
        Assert.Equal(CanvasFrame.MinSize, CanvasFrame.MoveSide(Frame, FrameSide.Bottom, new(0, -500)).Height);
    }

    [Fact]
    public void Handles_sit_in_the_middle_of_each_side()
    {
        Assert.Equal(new PointD(0, 50), CanvasFrame.Handle(Frame, FrameSide.Left));
        Assert.Equal(new PointD(100, 100), CanvasFrame.Handle(Frame, FrameSide.Bottom));
    }

    [Fact]
    public void A_set_frame_replaces_the_automatic_canvas_and_undoes()
    {
        var scene = new Scene(200, 100, 1);
        var history = new UndoStack(scene);
        var style = ShapeStyle.Default(1);
        history.Execute(new AddShapesCommand([RectangleShape.FromDrag(style, new(150, 50), new(300, 90), false)]));
        Assert.True(scene.CanvasBounds().Width > 300); // grows with the mark

        history.Execute(new SetFrameCommand(new PixelRect(20, 10, 100, 60)));
        Assert.Equal(new PixelRect(20, 10, 100, 60), scene.CanvasBounds());

        history.Undo();
        Assert.Null(scene.Frame);
        Assert.True(scene.CanvasBounds().Width > 300);
    }
}
