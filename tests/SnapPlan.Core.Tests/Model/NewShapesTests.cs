using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;
using SnapPlan.Core.Rendering;
using SnapPlan.Core.Tests.Rendering;

namespace SnapPlan.Core.Tests.Model;

/// <summary>Monospace stand-in: 0.6 em per character, 1.2 em per line.</summary>
internal sealed class FakeMeasurer : ITextMeasurer
{
    public SizeD Measure(string text, string fontFamily, double fontSize)
    {
        var lines = text.Split('\n');
        return new SizeD(lines.Max(l => l.Length) * fontSize * 0.6, lines.Length * fontSize * 1.2);
    }
}

public class TextShapeTests
{
    private static readonly ShapeStyle Style = new(ShapeStyle.DefaultColor, 2, LinePattern.Solid, Halo: true, ShapeStyle.HaloWhite, FontSize: 10);

    [Fact]
    public void Measures_and_frames_with_padding()
    {
        var t = TextShape.Create(Style, new PointD(100, 50), "Hello\nworld", new FakeMeasurer());
        Assert.Equal(new SizeD(30, 24), t.Size);
        Assert.Equal(new RectD(97, 49, 36, 26), t.Frame); // padding 0.3·10 left/right, 0.1·10 top/bottom
    }

    [Fact]
    public void Parts_are_plate_then_text_and_plate_takes_no_halo()
    {
        var t = TextShape.Create(Style, new PointD(0, 0), "A", new FakeMeasurer());
        Assert.Collection(t.Parts,
            p => { var f = Assert.IsType<FillPart>(p); Assert.Equal(ShapeStyle.PlateColor, f.Color); Assert.False(f.TakesHalo); Assert.False(f.Outlined); },
            p => Assert.IsType<TextPart>(p));
        var noPlate = t with { Style = Style with { Plate = false } };
        Assert.IsType<TextPart>(Assert.Single(noPlate.Parts));
    }

    [Fact]
    public void Renderer_gets_text_halo_only_when_on()
    {
        var scene = new Scene(200, 100, 1.0);
        var on = TextShape.Create(Style with { Plate = false }, new PointD(10, 10), "on", new FakeMeasurer());
        var off = TextShape.Create(Style with { Plate = false, Halo = false }, new PointD(10, 40), "off", new FakeMeasurer());
        new UndoStack(scene).Execute(new AddShapesCommand([on, off]));
        var r = new RecordingRenderer();

        SceneRenderer.Render(scene, r, scene.CanvasBounds());

        Assert.Equal(ShapeStyle.HaloWhite, r.Texts[0].Halo);
        Assert.Null(r.Texts[1].Halo);
        Assert.Empty(r.Strokes); // no path-based halo for text
    }

    [Fact]
    public void Hit_inside_frame_moves_but_has_no_handles()
    {
        var t = TextShape.Create(Style, new PointD(0, 0), "Hi", new FakeMeasurer());
        Assert.True(t.HitTest(new PointD(5, 5), 2));
        Assert.False(t.HitTest(new PointD(50, 50), 2));
        Assert.Empty(t.Handles);
        Assert.Equal(new PointD(5, 6), ((TextShape)t.Translate(5, 6)).Position);
    }

    [Fact]
    public void Empty_text_keeps_one_line_height()
    {
        var t = TextShape.Create(Style, new PointD(0, 0), "", new FakeMeasurer());
        Assert.Equal(0, t.Size.Width);
        Assert.Equal(12, t.Size.Height);
    }
}

public class LeaderShapeTests
{
    private static readonly ShapeStyle Style = new(ShapeStyle.DefaultColor, 2, LinePattern.Solid, Halo: false, ShapeStyle.HaloWhite, FontSize: 10);

    private static LeaderShape Leader(PointD anchor, PointD position, ShapeStyle? style = null) =>
        new LeaderShape(Guid.NewGuid(), style ?? Style, anchor, position, "Note", default).Relayout(new FakeMeasurer());

    [Fact]
    public void Text_is_placed_on_the_far_side_of_the_drag_end()
    {
        var size = new SizeD(24, 12);
        Assert.Equal(new PointD(103, 44), LeaderShape.PlaceText(new PointD(0, 0), new PointD(100, 50), size, Style));
        Assert.Equal(new PointD(-127, 44), LeaderShape.PlaceText(new PointD(0, 0), new PointD(-100, 50), size, Style));
    }

    [Fact]
    public void Line_attaches_to_the_nearest_side_midpoint_or_corner()
    {
        var right = Leader(new PointD(0, 50), new PointD(100, 44));          // text to the right
        Assert.Equal(new PointD(97, 50), right.Attach);                       // middle of the left side
        var below = Leader(new PointD(0, 0), new PointD(100, 100));           // text down-right
        Assert.Equal(new PointD(97, 99), below.Attach); // top-left corner
    }

    [Fact]
    public void Attach_follows_when_anchor_moves()
    {
        var l = Leader(new PointD(0, 50), new PointD(100, 44));
        var moved = (LeaderShape)l.MoveHandle(0, new PointD(200, 50), constrain: false);
        Assert.Equal(new PointD(127, 50), moved.Attach); // now the right side
    }

    [Fact]
    public void Dot_end_by_default_arrow_on_request()
    {
        var dot = Leader(new PointD(0, 50), new PointD(100, 44));
        Assert.Collection(dot.Parts,
            p => Assert.IsType<StrokePart>(p),
            p => Assert.IsType<FillPart>(p),  // dot
            p => Assert.IsType<FillPart>(p),  // plate
            p => Assert.IsType<TextPart>(p));
        var arrow = Leader(new PointD(0, 50), new PointD(100, 44), Style with { LeaderEnd = LeaderEnd.Arrow });
        var head = arrow.Parts.OfType<FillPart>().First(f => f.Color is null);
        Assert.Equal(new PointD(0, 50), head.Path.Figures[0].Start); // tip at the anchor
    }

    [Fact]
    public void Text_handle_moves_only_the_text()
    {
        var l = Leader(new PointD(0, 50), new PointD(100, 44));
        var moved = (LeaderShape)l.MoveHandle(1, new PointD(197, 141), constrain: false);
        Assert.Equal(new PointD(0, 50), moved.Anchor);
        Assert.Equal(new PointD(200, 142), moved.Position);
    }

    [Fact]
    public void Hit_on_text_line_and_anchor()
    {
        var l = Leader(new PointD(0, 50), new PointD(100, 44));
        Assert.True(l.HitTest(new PointD(110, 50), 2));
        Assert.True(l.HitTest(new PointD(50, 51), 2));
        Assert.True(l.HitTest(new PointD(1, 50), 2));
        Assert.False(l.HitTest(new PointD(50, 70), 2));
    }
}

public class FilledShapesTests
{
    private static readonly ShapeStyle Style = new(ShapeStyle.DefaultColor, 2, LinePattern.Solid, Halo: false, ShapeStyle.HaloWhite);

    [Fact]
    public void Unfilled_rectangle_is_hit_only_on_the_outline()
    {
        var r = RectangleShape.FromDrag(Style, new PointD(0, 0), new PointD(100, 100), square: false);
        Assert.False(r.HitTest(new PointD(50, 50), 2));
        var filled = r with { Style = Style with { Fill = FillKind.Solid } };
        Assert.True(filled.HitTest(new PointD(50, 50), 2));
    }

    [Fact]
    public void Solid_fill_uses_the_colour_with_opacity_under_the_outline()
    {
        var scene = new Scene(200, 200, 1.0);
        var shape = PolygonShape.Rectangle(Style with { Fill = FillKind.Solid, FillOpacity = 0.25 }, new PointD(10, 10), new PointD(60, 60));
        new UndoStack(scene).Execute(new AddShapesCommand([shape]));
        var r = new RecordingRenderer();

        SceneRenderer.Render(scene, r, scene.CanvasBounds());

        int fill = r.Calls.FindIndex(c => c.StartsWith("fill"));
        int stroke = r.Calls.FindIndex(c => c.StartsWith("stroke"));
        Assert.True(fill >= 0 && fill < stroke);
        Assert.Contains("#40D92D20", r.Calls[fill]);
    }

    [Fact]
    public void Hatch_fill_strokes_thin_lines_spaced_by_the_scene_step()
    {
        var scene = new Scene(200, 200, 1.5);
        var shape = new EllipseShape(Guid.NewGuid(), Style with { Fill = FillKind.Hatch }, new RectD(10, 10, 120, 80));
        new UndoStack(scene).Execute(new AddShapesCommand([shape]));
        var r = new RecordingRenderer();

        SceneRenderer.Render(scene, r, scene.CanvasBounds());

        Assert.Equal(12, scene.HatchStep);
        var hatch = r.Strokes[0];
        Assert.Equal(1.5, hatch.Pen.Width);
        Assert.True(hatch.Path.Figures.Count > 5);
    }

    [Fact]
    public void Polygon_vertices_are_handles_and_open_draft_has_no_fill()
    {
        var p = new PolygonShape(Guid.NewGuid(), Style with { Fill = FillKind.Solid }, [new(0, 0), new(50, 0), new(50, 50)]);
        Assert.Equal(3, p.Handles.Count);
        Assert.True(p.IsFilled);
        Assert.False((p with { Closed = false }).IsFilled);
        var moved = (PolygonShape)p.MoveHandle(1, new PointD(80, 0), constrain: false);
        Assert.Equal(new PointD(80, 0), moved.Points[1]);
    }

    [Fact]
    public void Ellipse_is_hit_on_the_curve()
    {
        var e = EllipseShape.FromDrag(Style, new PointD(0, 0), new PointD(200, 100), circle: false);
        Assert.True(e.HitTest(new PointD(200, 50), 2));
        Assert.False(e.HitTest(new PointD(100, 50), 2));
        Assert.False(e.HitTest(new PointD(195, 5), 2)); // the box corner is not on the ellipse
    }

    [Fact]
    public void Circle_with_shift()
    {
        var e = EllipseShape.FromDrag(Style, new PointD(0, 0), new PointD(100, 40), circle: true);
        Assert.Equal(e.Rect.Width, e.Rect.Height);
    }

    [Fact]
    public void Cloud_edge_outline_is_hit_on_its_arcs_and_handles_are_vertices()
    {
        var c = PolygonShape.Rectangle(Style with { Line = LinePattern.Cloud, CloudArc = 20 }, new PointD(0, 0), new PointD(200, 100));
        Assert.Equal(4, c.Handles.Count);
        var apex = RevCloud.Arcs(c.Points, 20)[0].Apex;
        Assert.True(c.HitTest(apex, 2));
        Assert.False(c.HitTest(new PointD(100, 50), 2));
        Assert.True(c.Bounds.Top < 0); // arcs bulge above the top edge
    }
}

public class DrawOrderTests
{
    [Fact]
    public void Text_and_leaders_are_drawn_last_keeping_their_own_order()
    {
        var style = ShapeStyle.Default(1) with { Halo = false };
        var text = TextShape.Create(style, new PointD(0, 0), "T", new FakeMeasurer());
        var rect1 = RectangleShape.FromDrag(style, new PointD(0, 0), new PointD(10, 10), false);
        var leader = new LeaderShape(Guid.NewGuid(), style, new PointD(0, 0), new PointD(20, 20), "L", default).Relayout(new FakeMeasurer());
        var rect2 = RectangleShape.FromDrag(style, new PointD(5, 5), new PointD(15, 15), false);

        Assert.Equal([rect1, rect2, text, leader], Scene.InDrawOrder([text, rect1, leader, rect2]));
    }
}
