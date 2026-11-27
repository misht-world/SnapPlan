using System.Windows.Input;
using System.Windows.Media;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.App.Editor.Tools;

/// <summary>
/// A drawing or editing tool of the editor. Pointer positions are in scene pixels. Tools never mutate the
/// scene directly: they show previews through <see cref="EditorSession"/> and commit commands.
/// </summary>
internal interface ITool
{
    /// <summary>The kind of mark this tool draws (its style is used and remembered), or null for Select.</summary>
    ShapeKind? Kind { get; }

    /// <summary>True while a drag or construction is in progress.</summary>
    bool IsBusy { get; }

    Cursor CursorAt(PointD p);

    /// <param name="clickCount">2 for a double click.</param>
    void PointerDown(PointD p, ModifierKeys modifiers, int clickCount);

    void PointerMove(PointD p, ModifierKeys modifiers);

    void PointerUp(PointD p, ModifierKeys modifiers);

    /// <summary>Enter: finishes a construction in progress (e.g. closes an outline). False when there was none.</summary>
    bool Commit();

    /// <summary>Aborts the current action. Returns false when there was nothing to cancel.</summary>
    bool Cancel();

    /// <summary>Draws tool feedback (e.g. a selection window) in view coordinates.</summary>
    void RenderOverlay(DrawingContext dc, ViewTransform view);
}
