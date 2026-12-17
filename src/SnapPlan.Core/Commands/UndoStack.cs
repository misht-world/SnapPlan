using SnapPlan.Core.Model;

namespace SnapPlan.Core.Commands;

/// <summary>Executes commands on one scene and keeps undo/redo history.</summary>
public sealed class UndoStack(Scene scene)
{
    private readonly List<ISceneCommand> _undo = [];
    private readonly List<ISceneCommand> _redo = [];

    public Scene Scene { get; } = scene;

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public void Execute(ISceneCommand command)
    {
        command.Do(Scene);
        _redo.Clear();

        if (_undo.Count > 0 && _undo[^1].MergeWith(command) is { } merged)
            _undo[^1] = merged;
        else
            _undo.Add(command);

        Scene.NotifyChanged();
    }

    /// <summary>Applies a command without an undo step (scene set-up, e.g. the remembered north sign of a new editor).</summary>
    public void Apply(ISceneCommand command)
    {
        command.Do(Scene);
        Scene.NotifyChanged();
    }

    public bool Undo()
    {
        if (_undo.Count == 0)
            return false;
        var command = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        command.Undo(Scene);
        _redo.Add(command);
        Scene.NotifyChanged();
        return true;
    }

    public bool Redo()
    {
        if (_redo.Count == 0)
            return false;
        var command = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        command.Do(Scene);
        _undo.Add(command);
        Scene.NotifyChanged();
        return true;
    }
}
