using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;
using SnapPlan.Core.Rendering;
using SnapPlan.Core.Tests.Rendering;

namespace SnapPlan.Core.Tests.Geometry;

public class SketchTests
{
    private static readonly PathGeometry Square = PathGeometry.Rectangle(new RectD(0, 0, 100, 60));

    private static IEnumerable<PointD> AllPoints(PathGeometry path) =>
        path.Figures.SelectMany(f => new[] { f.Start }.Concat(f.Segments.SelectMany(s => s switch
        {
            CubicBezierSegment c => new[] { c.Control1, c.Control2, c.To },
            _ => new[] { s.To },
        })));

    [Fact]
    public void Same_seed_gives_the_same_strokes()
    {
        var a = Sketch.Apply(Square, 42, 2, 1);
        var b = Sketch.Apply(Square, 42, 2, 1);
        Assert.Equal(AllPoints(a), AllPoints(b));
    }

    [Fact]
    public void Different_seeds_wobble_differently()
    {
        Assert.NotEqual(AllPoints(Sketch.Apply(Square, 1, 2, 1)), AllPoints(Sketch.Apply(Square, 2, 2, 1)));
    }

    [Fact]
    public void Each_straight_segment_gets_two_strokes_or_one_for_hatching()
    {
        Assert.Equal(8, Sketch.Apply(Square, 7, 2, 1).Figures.Count);          // 4 sides × 2 passes
        Assert.Equal(4, Sketch.Apply(Square, 7, 2, 1, strokes: 1).Figures.Count);
    }

    [Fact]
    public void Wobble_stays_close_to_the_original_outline()
    {
        double limit = 3 * Sketch.Amplitude(2, 1.5);
        var sketched = Sketch.Apply(Square, 99, 2, 1.5);
        Assert.All(AllPoints(sketched), p => Assert.True(Polygon.DistanceToEdges([new(0, 0), new(100, 0), new(100, 60), new(0, 60)], p) <= limit, $"{p} too far"));
    }

    [Fact]
    public void Curves_are_sampled_and_follow_the_arc()
    {
        var circle = new EllipseShape(Guid.NewGuid(), ShapeStyle.Default(1), new RectD(0, 0, 100, 100)).Parts[0].Path;
        var sketched = Sketch.Apply(circle, 5, 2, 1);
        Assert.Equal(4, sketched.Figures.Count); // two half-arcs × two passes
        foreach (var p in sketched.Figures.SelectMany(f => f.Segments).Select(s => s.To))
            Assert.InRange(PointD.Distance(p, new PointD(50, 50)), 50 - 3, 50 + 3);
    }

    [Fact]
    public void Random_is_reproducible_and_in_range()
    {
        var a = new SketchRandom(123);
        var b = new SketchRandom(123);
        for (int i = 0; i < 100; i++)
        {
            double x = a.Next();
            Assert.Equal(x, b.Next());
            Assert.InRange(x, 0, 1);
        }
    }
}

public class PathFlattenerTests
{
    [Fact]
    public void Clockwise_arc_from_left_to_right_bulges_up()
    {
        var pts = PathFlattener.Arc(new PointD(0, 0), new ArcSegment(new PointD(20, 0), 10, 10, 0, LargeArc: false, Clockwise: true), 8);
        Assert.Equal(new PointD(20, 0), pts[^1]);
        Assert.All(pts.SkipLast(1), p => Assert.True(p.Y < 0));
        Assert.All(pts, p => Assert.Equal(10, PointD.Distance(p, new PointD(10, 0)), 6));
    }

    [Fact]
    public void Counterclockwise_arc_bulges_down()
    {
        var pts = PathFlattener.Arc(new PointD(0, 0), new ArcSegment(new PointD(20, 0), 10, 10, 0, LargeArc: false, Clockwise: false), 8);
        Assert.All(pts.SkipLast(1), p => Assert.True(p.Y > 0));
    }

    [Fact]
    public void Cubic_ends_at_its_end_point()
    {
        var pts = PathFlattener.Cubic(new PointD(0, 0), new CubicBezierSegment(new PointD(0, 10), new PointD(10, 10), new PointD(10, 0)), 10);
        Assert.Equal(10, pts.Count);
        Assert.Equal(new PointD(10, 0), pts[^1]);
    }
}

public class SketchSceneTests
{
    private static readonly ShapeStyle Style = ShapeStyle.Default(1);

    [Fact]
    public void Sketch_is_an_undoable_scene_switch()
    {
        var scene = new Scene(100, 100, 1.0);
        var stack = new UndoStack(scene);
        stack.Execute(new SetSketchCommand(true));
        Assert.True(scene.Sketch);
        stack.Undo();
        Assert.False(scene.Sketch);
    }

    [Fact]
    public void Halo_follows_the_same_wobble_and_redraws_identically()
    {
        var scene = new Scene(300, 200, 1.0, sketch: true);
        var shape = RectangleShape.FromDrag(Style, new PointD(20, 20), new PointD(200, 150), square: false);
        new UndoStack(scene).Execute(new AddShapesCommand([shape]));

        var first = new RecordingRenderer();
        SceneRenderer.Render(scene, first, scene.CanvasBounds());
        var second = new RecordingRenderer();
        SceneRenderer.Render(scene, second, scene.CanvasBounds());

        Assert.Equal(2, first.Strokes.Count);                              // halo + line
        Assert.Same(first.Strokes[0].Path, first.Strokes[1].Path);         // the halo is under the same wobbly line
        Assert.Equal(8, first.Strokes[1].Path.Figures.Count);              // double strokes
        Assert.Equal(first.Strokes[1].Path.Figures.Select(f => f.Start), second.Strokes[1].Path.Figures.Select(f => f.Start));
    }

    [Fact]
    public void Seed_survives_moves_and_differs_for_duplicates()
    {
        var shape = RectangleShape.FromDrag(Style, new PointD(0, 0), new PointD(50, 50), square: false);
        Assert.Equal(shape.SketchSeed, shape.Translate(10, 10).SketchSeed);
        Assert.NotEqual(shape.SketchSeed, shape.WithId(Guid.NewGuid()).SketchSeed);
    }

    [Fact]
    public void Sketch_off_draws_exact_paths()
    {
        var scene = new Scene(300, 200, 1.0);
        var shape = RectangleShape.FromDrag(Style, new PointD(20, 20), new PointD(200, 150), square: false);
        new UndoStack(scene).Execute(new AddShapesCommand([shape]));
        var r = new RecordingRenderer();
        SceneRenderer.Render(scene, r, scene.CanvasBounds());
        var drawn = Assert.Single(r.Strokes[1].Path.Figures);
        Assert.Equal(new PointD(20, 20), drawn.Start);
        Assert.All(drawn.Segments, s => Assert.IsType<LineSegment>(s));
    }

    [Fact]
    public void Canvas_leaves_room_for_the_wobble()
    {
        var shape = RectangleShape.FromDrag(Style with { Halo = false }, new PointD(10, 10), new PointD(298, 100), square: false);
        var plain = new Scene(300, 200, 1.0);
        new UndoStack(plain).Execute(new AddShapesCommand([shape]));
        var sketched = new Scene(300, 200, 1.0, sketch: true);
        new UndoStack(sketched).Execute(new AddShapesCommand([shape]));
        Assert.Equal(300, plain.CanvasBounds().Width);
        Assert.True(sketched.CanvasBounds().Width > 300);
    }
}
