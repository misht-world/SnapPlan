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

/// <summary>
/// Rotates the picture (SPEC §4г): the screenshot turns about its centre, every mark turns with it (text stays
/// horizontal), and the north sign keeps its place relative to the picture area's top-right corner while pointing to
/// the turned north. Also sets "crop edges". A hand-set frame is dropped. Commands with the same non-null
/// <see cref="MergeKey"/> (one slider drag) merge into one undo step.
/// </summary>
public sealed class SetRotationCommand : ISceneCommand
{
    private Snapshot? _previous;

    public SetRotationCommand(double degrees, bool cropEdges, string? mergeKey = null)
    {
        Degrees = Normalize(degrees);
        CropEdges = cropEdges;
        MergeKey = mergeKey;
    }

    private SetRotationCommand(double degrees, bool cropEdges, string? mergeKey, Snapshot? previous)
        : this(degrees, cropEdges, mergeKey) => _previous = previous;

    public double Degrees { get; }

    public bool CropEdges { get; }

    public string? MergeKey { get; }

    /// <summary>An angle in (-180, 180].</summary>
    public static double Normalize(double degrees)
    {
        double a = degrees % 360;
        if (a <= -180) a += 360;
        if (a > 180) a -= 360;
        return a;
    }

    public void Do(Scene scene)
    {
        _previous ??= new Snapshot(scene.Rotation, scene.CropEdges, scene.Frame, scene.Shapes.ToList());
        var previous = _previous;
        double turn = Turning.ToRadians(Degrees - previous.Rotation);
        var center = scene.ImageCenter;
        var oldCorner = TopRight(scene.ImageAreaFor(previous.Rotation, previous.CropEdges));
        var newCorner = TopRight(scene.ImageAreaFor(Degrees, CropEdges));
        foreach (var shape in previous.Shapes)
        {
            var turned = shape.Turn(center, turn);
            if (turned is NorthArrowShape north && shape is NorthArrowShape before)
                turned = north with { Position = newCorner + (before.Position - oldCorner) };
            if (scene.IndexOf(shape.Id) >= 0)
                scene.Replace(turned);
        }
        scene.Rotation = Degrees;
        scene.CropEdges = CropEdges;
        scene.Frame = null;
    }

    public void Undo(Scene scene)
    {
        var previous = _previous!;
        foreach (var shape in previous.Shapes)
        {
            if (scene.IndexOf(shape.Id) >= 0)
                scene.Replace(shape);
        }
        scene.Rotation = previous.Rotation;
        scene.CropEdges = previous.CropEdges;
        scene.Frame = previous.Frame;
    }

    public ISceneCommand? MergeWith(ISceneCommand next) =>
        next is SetRotationCommand r && MergeKey is not null && r.MergeKey == MergeKey
            ? new SetRotationCommand(r.Degrees, r.CropEdges, MergeKey, _previous)
            : null;

    private static PointD TopRight(RectD r) => new(r.Right, r.Top);

    private sealed record Snapshot(double Rotation, bool CropEdges, PixelRect? Frame, IReadOnlyList<Shape> Shapes);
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
