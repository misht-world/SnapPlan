using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.Core.Commands;

/// <summary>Adds shapes on top of the scene.</summary>
public sealed class AddShapesCommand(IReadOnlyList<Shape> shapes) : ISceneCommand
{
    public IReadOnlyList<Shape> Shapes { get; } = shapes;

    public void Do(Scene scene)
    {
        foreach (var shape in Shapes)
            scene.Insert(scene.Shapes.Count, shape);
    }

    public void Undo(Scene scene)
    {
        foreach (var shape in Shapes.Reverse())
            scene.RemoveAt(scene.IndexOf(shape.Id));
    }
}

/// <summary>Removes shapes, restoring them at their original z-positions on undo.</summary>
public sealed class RemoveShapesCommand(IReadOnlyCollection<Guid> ids) : ISceneCommand
{
    private readonly List<(int Index, Shape Shape)> _removed = [];

    public void Do(Scene scene)
    {
        _removed.Clear();
        // Remove from the top down so the recorded indices stay valid for re-insertion bottom up.
        var indices = ids.Select(scene.IndexOf).Where(i => i >= 0).OrderByDescending(i => i).ToList();
        foreach (int index in indices)
            _removed.Add((index, scene.RemoveAt(index)));
    }

    public void Undo(Scene scene)
    {
        foreach (var (index, shape) in Enumerable.Reverse(_removed))
            scene.Insert(index, shape);
    }
}

/// <summary>
/// Replaces shapes by id with edited versions (move, resize, restyle). Commands sharing a non-null
/// <see cref="MergeKey"/> on the same shapes merge into one undo step.
/// </summary>
public sealed class ReplaceShapesCommand : ISceneCommand
{
    public ReplaceShapesCommand(IReadOnlyList<Shape> before, IReadOnlyList<Shape> after, string? mergeKey = null)
    {
        if (before.Count != after.Count || before.Zip(after).Any(p => p.First.Id != p.Second.Id))
            throw new ArgumentException("Before and after must list the same shapes in the same order.");
        Before = before;
        After = after;
        MergeKey = mergeKey;
    }

    public IReadOnlyList<Shape> Before { get; }

    public IReadOnlyList<Shape> After { get; }

    public string? MergeKey { get; }

    public void Do(Scene scene)
    {
        foreach (var shape in After)
            scene.Replace(shape);
    }

    public void Undo(Scene scene)
    {
        foreach (var shape in Before)
            scene.Replace(shape);
    }

    public ISceneCommand? MergeWith(ISceneCommand next) =>
        next is ReplaceShapesCommand r
        && MergeKey is not null
        && r.MergeKey == MergeKey
        && r.Before.Select(s => s.Id).SequenceEqual(Before.Select(s => s.Id))
            ? new ReplaceShapesCommand(Before, r.After, MergeKey)
            : null;
}

/// <summary>Changes the canvas background preset.</summary>
public sealed class SetBackgroundCommand(CanvasBackground value) : ISceneCommand
{
    private CanvasBackground _previous;

    public void Do(Scene scene)
    {
        _previous = scene.Background;
        scene.Background = value;
    }

    public void Undo(Scene scene) => scene.Background = _previous;
}

/// <summary>
/// Changes the faded-screenshot settings. Commands with the same non-null <see cref="MergeKey"/>
/// (e.g. one slider drag) merge into a single undo step.
/// </summary>
public sealed class SetFadeCommand : ISceneCommand
{
    private FadeSettings? _previous;

    public SetFadeCommand(FadeSettings value, string? mergeKey = null)
    {
        Value = value.Normalized();
        MergeKey = mergeKey;
    }

    private SetFadeCommand(FadeSettings value, string? mergeKey, FadeSettings? previous)
        : this(value, mergeKey) => _previous = previous;

    public FadeSettings Value { get; }

    public string? MergeKey { get; }

    public void Do(Scene scene)
    {
        _previous ??= scene.Fade;
        scene.Fade = Value;
    }

    public void Undo(Scene scene) => scene.Fade = _previous!;

    public ISceneCommand? MergeWith(ISceneCommand next) =>
        next is SetFadeCommand f && MergeKey is not null && f.MergeKey == MergeKey
            ? new SetFadeCommand(f.Value, MergeKey, _previous)
            : null;
}

/// <summary>Sets the hand-made canvas frame (crop / extend), or null to go back to the automatic canvas.</summary>
public sealed class SetFrameCommand(PixelRect? value) : ISceneCommand
{
    private PixelRect? _previous;

    public PixelRect? Value { get; } = value;

    public void Do(Scene scene)
    {
        _previous = scene.Frame;
        scene.Frame = Value;
    }

    public void Undo(Scene scene) => scene.Frame = _previous;
}

/// <summary>Turns the sketch look on or off for the whole scene.</summary>
public sealed class SetSketchCommand(bool value) : ISceneCommand
{
    private bool _previous;

    public void Do(Scene scene)
    {
        _previous = scene.Sketch;
        scene.Sketch = value;
    }

    public void Undo(Scene scene) => scene.Sketch = _previous;
}
