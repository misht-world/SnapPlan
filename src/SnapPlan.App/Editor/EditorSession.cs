using System.Windows.Media.Imaging;
using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;
using SnapPlan.Core.Rendering;

namespace SnapPlan.App.Editor;

/// <summary>Opens the in-place text editor (implemented by the editor window's text controller).</summary>
internal interface ITextEditing
{
    void BeginText(PointD position);

    void BeginLeader(PointD anchor, PointD at);

    /// <summary>Starts typing the text of a new dimension whose lines are already placed.</summary>
    void BeginDimension(DimensionShape dimension);

    void Edit(Shape shape);
}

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
        scene.Changed += () =>
        {
            _selection.RemoveWhere(id => scene.Find(id) is null);
            Invalidate();
        };
    }

    public Scene Scene { get; }

    public BitmapSource Image { get; }

    public UndoStack History { get; }

    /// <summary>Style for new shapes, per kind (SPEC §4: each kind remembers its own).</summary>
    public Dictionary<ShapeKind, ShapeStyle> Styles { get; } = [];

    public ShapeStyle StyleFor(ShapeKind kind) =>
        Styles.TryGetValue(kind, out var style) ? style : ShapeStyle.Default(Scene.DpiScale);

    /// <summary>Bend of the last arrow the user shaped (see ArrowShape.Bend); new arrows repeat it.</summary>
    public PointD ArrowBend { get; set; } = Core.Settings.EditorPreferences.StraightBend;

    /// <summary>An arrow's bend was changed by hand (dragging its middle handle or straightening it).</summary>
    public event Action<ArrowShape>? ArrowBent;

    public void NotifyArrowBent(ArrowShape arrow)
    {
        ArrowBend = arrow.Bend;
        ArrowBent?.Invoke(arrow);
    }

    public ITextMeasurer Measurer { get; init; } = Rendering.WpfTextMeasurer.Instance;

    /// <summary>Set by the window: in-place text editing for the text and leader tools.</summary>
    public ITextEditing? TextEditing { get; set; }

    /// <summary>Shapes not drawn right now (the one whose text is being edited).</summary>
    public HashSet<Guid> Hidden { get; } = [];

    public IReadOnlyCollection<Guid> Selection => _selection;

    /// <summary>Edited versions of existing shapes while a drag is in progress.</summary>
    public Dictionary<Guid, Shape> Preview { get; } = [];

    /// <summary>Copies being dragged off with Ctrl (SPEC §6): drawn semi-transparent, not yet in the scene.</summary>
    public List<Shape> Ghosts { get; } = [];

    /// <summary>A shape being drawn, not yet in the scene.</summary>
    public Shape? Draft { get; set; }

    public bool HasMarks => Scene.HasMarks;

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
            {
                if (!Hidden.Contains(s.Id))
                    yield return Preview.TryGetValue(s.Id, out var p) ? p : s;
            }
            if (Draft is not null)
                yield return Draft;
        }
    }

    /// <summary>Re-measures text after its text or text style changed; other shapes unchanged.</summary>
    public Shape Relayout(Shape shape) => shape switch
    {
        TextShape t => t.Relayout(Measurer),
        LeaderShape l => l.Relayout(Measurer),
        DimensionShape d => d.Relayout(Measurer),
        NorthArrowShape n => n.Relayout(Measurer),
        _ => shape,
    };

    public IReadOnlyList<Shape> SelectedShapes => Scene.Shapes.Where(s => _selection.Contains(s.Id)).ToList();

    public bool IsSelected(Guid id) => _selection.Contains(id);

    /// <summary>Topmost shape under <paramref name="p"/>.</summary>
    public Shape? HitTest(PointD p, double tolerance) =>
        Scene.InDrawOrder(Scene.Shapes).LastOrDefault(s => s.HitTest(p, tolerance));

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
