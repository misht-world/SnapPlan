using SnapPlan.Core.Model;

namespace SnapPlan.Core.Commands;

/// <summary>A reversible change to a <see cref="Scene"/>.</summary>
public interface ISceneCommand
{
    void Do(Scene scene);

    void Undo(Scene scene);

    /// <summary>
    /// Combines this (already executed) command with the <paramref name="next"/> one into a single undo step,
    /// e.g. a burst of arrow-key nudges. Returns null when they must stay separate.
    /// </summary>
    ISceneCommand? MergeWith(ISceneCommand next) => null;
}
