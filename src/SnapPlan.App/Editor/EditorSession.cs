using System.Windows.Media.Imaging;
using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.App.Editor;

/// <summary>
/// State of one editor: the scene and its history, the screenshot, the selection, the style for new
/// shapes and the live previews tools show while dragging (committed later as one command).
/// </summary>
internal sealed class EditorSession
{
    private readonly HashSet<Guid> _selection = [];

    public EditorSession(Scene scene, BitmapSource image)
    {
        Scene = scene;
        Image = image;
        History = new UndoStack(scene);
        CurrentStyle = ShapeStyle.Default(scene.DpiScale);
        scene.Changed += () =>
        {
            _selection.RemoveWhere(id => scene.Find(id) is null);
            Invalidate();
        };
    }

    public Scene Scene { get; }

    public BitmapSource Image { get; }

    public UndoStack History { get; }

    public ShapeStyle CurrentStyle { get; set; }

    public IReadOnlyCollection<Guid> Selection => _selection;

    /// <summary>Edited versions of existing shapes while a drag is in progress.</summary>
    public Dictionary<Guid, Shape> Preview { get; } = [];

    /// <summary>A shape being drawn, not yet in the scene.</summary>
    public Shape? Draft { get; set; }

    public bool HasMarks => Scene.Shapes.Count > 0;

    /// <summary>Something visible changed (scene, selection, preview).</summary>
    public event Action? Invalidated;

    /// <summary>A drawing tool finished a new shape (already in the scene and selected).</summary>
    public event Action<Guid>? ShapeCreated;

    /// <summary>Called by drawing tools after adding a shape: selects it and announces it.</summary>
    public void Created(Guid id)
    {
        Select([id]);
        ShapeCreated?.Invoke(id);
    }

    public void Invalidate() => Invalidated?.Invoke();

    public void Execute(ISceneCommand command) => History.Execute(command);

    /// <summary>Shapes as they should be drawn right now: previews applied, draft on top.</summary>
    public IEnumerable<Shape> VisibleShapes
    {
        get
        {
            foreach (var s in Scene.Shapes)
                yield return Preview.TryGetValue(s.Id, out var p) ? p : s;
            if (Draft is not null)
                yield return Draft;
        }
    }

    public IReadOnlyList<Shape> SelectedShapes => Scene.Shapes.Where(s => _selection.Contains(s.Id)).ToList();

    public bool IsSelected(Guid id) => _selection.Contains(id);

    /// <summary>Topmost shape under <paramref name="p"/>.</summary>
    public Shape? HitTest(PointD p, double tolerance) =>
        Scene.Shapes.LastOrDefault(s => s.HitTest(p, tolerance));

    public void Select(IEnumerable<Guid> ids, bool add = false)
    {
        if (!add)
            _selection.Clear();
        _selection.UnionWith(ids);
        Invalidate();
    }

    public void Toggle(Guid id)
    {
        if (!_selection.Remove(id))
            _selection.Add(id);
        Invalidate();
    }

    public void ClearSelection()
    {
        if (_selection.Count == 0)
            return;
        _selection.Clear();
        Invalidate();
    }
}
