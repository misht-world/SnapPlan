using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.Core.Tests.Commands;

public class UndoStackTests
{
    private static readonly ShapeStyle Style = new(ShapeStyle.DefaultColor, 2, false);

    private static RectangleShape Rect(double x) => new(Guid.NewGuid(), Style, new RectD(x, 0, 10, 10));

    private readonly Scene _scene = new(100, 100, 1.0);
    private readonly UndoStack _stack;
    private int _changes;

    public UndoStackTests()
    {
        _stack = new UndoStack(_scene);
        _scene.Changed += () => _changes++;
    }

    [Fact]
    public void Add_undo_redo()
    {
        var a = Rect(0);
        _stack.Execute(new AddShapesCommand([a]));
        Assert.Equal([a], _scene.Shapes);

        Assert.True(_stack.Undo());
        Assert.Empty(_scene.Shapes);
        Assert.True(_stack.CanRedo);

        Assert.True(_stack.Redo());
        Assert.Equal([a], _scene.Shapes);
        Assert.Equal(3, _changes);
    }

    [Fact]
    public void Undo_and_redo_on_empty_history_do_nothing()
    {
        Assert.False(_stack.Undo());
        Assert.False(_stack.Redo());
        Assert.Equal(0, _changes);
    }

    [Fact]
    public void Remove_restores_original_z_order()
    {
        Shape a = Rect(0), b = Rect(10), c = Rect(20), d = Rect(30);
        _stack.Execute(new AddShapesCommand([a, b, c, d]));
        _stack.Execute(new RemoveShapesCommand([d.Id, b.Id]));
        Assert.Equal([a, c], _scene.Shapes);

        _stack.Undo();
        Assert.Equal([a, b, c, d], _scene.Shapes);

        _stack.Redo();
        Assert.Equal([a, c], _scene.Shapes);
    }

    [Fact]
    public void Replace_swaps_instances_by_id()
    {
        var a = Rect(0);
        _stack.Execute(new AddShapesCommand([a]));
        var moved = a.Translate(5, 5);
        _stack.Execute(new ReplaceShapesCommand([a], [moved]));
        Assert.Equal([moved], _scene.Shapes);
        _stack.Undo();
        Assert.Equal([a], _scene.Shapes);
    }

    [Fact]
    public void New_command_clears_redo()
    {
        _stack.Execute(new AddShapesCommand([Rect(0)]));
        _stack.Undo();
        _stack.Execute(new AddShapesCommand([Rect(1)]));
        Assert.False(_stack.CanRedo);
    }

    [Fact]
    public void Nudges_with_same_key_merge_into_one_step()
    {
        var a = Rect(0);
        _stack.Execute(new AddShapesCommand([a]));
        var b = a.Translate(1, 0);
        var c = b.Translate(1, 0);
        _stack.Execute(new ReplaceShapesCommand([a], [b], "nudge"));
        _stack.Execute(new ReplaceShapesCommand([b], [c], "nudge"));
        Assert.Equal([c], _scene.Shapes);

        _stack.Undo();
        Assert.Equal([a], _scene.Shapes);
    }

    [Fact]
    public void Replacements_without_key_stay_separate()
    {
        var a = Rect(0);
        _stack.Execute(new AddShapesCommand([a]));
        var b = a.Translate(1, 0);
        var c = b.Translate(1, 0);
        _stack.Execute(new ReplaceShapesCommand([a], [b]));
        _stack.Execute(new ReplaceShapesCommand([b], [c]));
        _stack.Undo();
        Assert.Equal([b], _scene.Shapes);
    }

    [Fact]
    public void Merge_requires_same_shapes()
    {
        Shape a = Rect(0), x = Rect(50);
        _stack.Execute(new AddShapesCommand([a, x]));
        _stack.Execute(new ReplaceShapesCommand([a], [a.Translate(1, 0)], "nudge"));
        _stack.Execute(new ReplaceShapesCommand([x], [x.Translate(1, 0)], "nudge"));
        _stack.Undo();
        Assert.Equal(x, _scene.Shapes[1]);
        Assert.NotEqual(a, _scene.Shapes[0]);
    }

    [Fact]
    public void Replace_rejects_mismatched_lists()
    {
        Assert.Throws<ArgumentException>(() => new ReplaceShapesCommand([Rect(0)], [Rect(0)]));
    }

    [Fact]
    public void Background_change_is_undoable()
    {
        _stack.Execute(new SetBackgroundCommand(CanvasBackground.Dark));
        Assert.Equal(CanvasBackground.Dark, _scene.Background);
        _stack.Undo();
        Assert.Equal(CanvasBackground.White, _scene.Background);
    }

    [Fact]
    public void Halo_change_is_undoable()
    {
        _stack.Execute(new SetHaloCommand(new HaloSettings(false, HaloSettings.Black)));
        Assert.False(_scene.Halo.Enabled);
        _stack.Undo();
        Assert.Equal(HaloSettings.Default, _scene.Halo);
    }

    [Fact]
    public void Fade_slider_drag_merges_into_one_step()
    {
        _stack.Execute(new SetFadeCommand(new FadeSettings(true, 0.4, false)));
        _stack.Execute(new SetFadeCommand(new FadeSettings(true, 0.5, false), "fade-slider"));
        _stack.Execute(new SetFadeCommand(new FadeSettings(true, 0.6, false), "fade-slider"));
        Assert.Equal(0.6, _scene.Fade.Intensity);

        _stack.Undo();
        Assert.Equal(new FadeSettings(true, 0.4, false), _scene.Fade);
        _stack.Undo();
        Assert.False(_scene.Fade.Enabled);
    }

    [Fact]
    public void Fade_intensity_is_clamped()
    {
        _stack.Execute(new SetFadeCommand(new FadeSettings(true, 2, false)));
        Assert.Equal(FadeSettings.MaxIntensity, _scene.Fade.Intensity);
    }
}
