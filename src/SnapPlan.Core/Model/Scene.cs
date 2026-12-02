using SnapPlan.Core.Geometry;

namespace SnapPlan.Core.Model;

/// <summary>
/// The document of one editor: the base screenshot (by size), its source DPI, the shapes (back to front)
/// and scene-wide properties. Mutated only by commands (namespace SnapPlan.Core.Commands), so every change is undoable.
/// </summary>
public sealed class Scene(
    int imageWidth,
    int imageHeight,
    double dpiScale,
    CanvasBackground background = CanvasBackground.White,
    FadeSettings? fade = null,
    bool sketch = false)
{
    /// <summary>Gap between the outermost shape and the canvas edge when the canvas grows (SPEC §4б).</summary>
    public const double CanvasMargin = 10;

    private readonly List<Shape> _shapes = [];

    public int ImageWidth { get; } = imageWidth;

    public int ImageHeight { get; } = imageHeight;

    /// <summary>DPI scale of the monitor the screenshot came from; converts DIP style values to pixels.</summary>
    public double DpiScale { get; } = dpiScale;

    public RectD ImageBounds => new(0, 0, ImageWidth, ImageHeight);

    public IReadOnlyList<Shape> Shapes => _shapes;

    public CanvasBackground Background { get; internal set; } = background;

    public FadeSettings Fade { get; internal set; } = (fade ?? FadeSettings.Default).Normalized();

    /// <summary>Hand-drawn look for every line (SPEC §4, "Набросок"): a scene-wide switch, undoable.</summary>
    public bool Sketch { get; internal set; } = sketch;

    /// <summary>
    /// The canvas set by hand with the crop / extend handles (SPEC §4б), or null for the automatic canvas
    /// (screenshot plus marks). A fixed frame does not grow with the marks; what lies outside is clipped.
    /// </summary>
    public PixelRect? Frame { get; internal set; }

    /// <summary>Halo width on each side of a stroke, in pixels of this scene.</summary>
    public double HaloWidth => ShapeStyle.HaloWidthDip * DpiScale;

    /// <summary>ANSI31 hatch spacing in pixels of this scene (SPEC §3.4: 8 px on screen, constant).</summary>
    public double HatchStep => 8 * DpiScale;

    /// <summary>Whether <paramref name="shape"/> gets a halo (a per-shape style choice).</summary>
    public static bool HasHalo(Shape shape) => shape.Style.Halo && shape is not HighlighterShape;

    /// <summary>Everything drawn for a shape, including its halo.</summary>
    public RectD OuterBounds(Shape shape)
    {
        var bounds = HasHalo(shape) ? shape.VisualBounds.Inflate(HaloWidth) : shape.VisualBounds;
        // Sketched lines wobble and overshoot a little past the exact outline.
        return Sketch ? bounds.Inflate(2 * Geometry.Sketch.Amplitude(shape.Style.Width, DpiScale)) : bounds;
    }

    /// <summary>Raised after any change made through a command.</summary>
    public event Action? Changed;

    public Shape? Find(Guid id) => _shapes.FirstOrDefault(s => s.Id == id);

    /// <summary>
    /// Drawing order: highlighter strokes under everything, text labels, leaders and dimensions on top of the other
    /// marks, so they are never covered (SPEC §3); within each layer the order they were added in.
    /// </summary>
    public static IEnumerable<Shape> InDrawOrder(IEnumerable<Shape> shapes)
    {
        var list = shapes as IReadOnlyList<Shape> ?? shapes.ToList();
        return list.Where(s => s is HighlighterShape)
            .Concat(list.Where(s => s is not HighlighterShape && !IsOnTop(s)))
            .Concat(list.Where(IsOnTop));
    }

    private static bool IsOnTop(Shape shape) => shape is TextShape or LeaderShape or DimensionShape;

    public int IndexOf(Guid id) => _shapes.FindIndex(s => s.Id == id);

    /// <summary>
    /// The exported area: the screenshot, grown on each side where shapes (with their halo) go past it,
    /// with <see cref="CanvasMargin"/> to spare. Whole pixels.
    /// </summary>
    public PixelRect CanvasBounds() => CanvasBoundsFor(_shapes);

    /// <summary>Canvas bounds as if the scene held <paramref name="shapes"/> (used for live previews).</summary>
    public PixelRect CanvasBoundsFor(IEnumerable<Shape> shapes) => Frame ?? AutoCanvasFor(shapes);

    /// <summary>The automatic canvas: the screenshot, grown where shapes go past it.</summary>
    public PixelRect AutoCanvasFor(IEnumerable<Shape> shapes)
    {
        double left = 0, top = 0, right = ImageWidth, bottom = ImageHeight;
        foreach (var shape in shapes)
        {
            var b = OuterBounds(shape);
            if (b.Left < 0) left = Math.Min(left, b.Left - CanvasMargin);
            if (b.Top < 0) top = Math.Min(top, b.Top - CanvasMargin);
            if (b.Right > ImageWidth) right = Math.Max(right, b.Right + CanvasMargin);
            if (b.Bottom > ImageHeight) bottom = Math.Max(bottom, b.Bottom + CanvasMargin);
        }
        int l = (int)Math.Floor(left), t = (int)Math.Floor(top);
        return new PixelRect(l, t, (int)Math.Ceiling(right) - l, (int)Math.Ceiling(bottom) - t);
    }

    internal void Insert(int index, Shape shape)
    {
        if (IndexOf(shape.Id) >= 0)
            throw new InvalidOperationException($"Shape {shape.Id} is already in the scene.");
        _shapes.Insert(index, shape);
    }

    internal Shape RemoveAt(int index)
    {
        var shape = _shapes[index];
        _shapes.RemoveAt(index);
        return shape;
    }

    internal void Replace(Shape shape)
    {
        int index = IndexOf(shape.Id);
        if (index < 0)
            throw new InvalidOperationException($"Shape {shape.Id} is not in the scene.");
        _shapes[index] = shape;
    }

    internal void NotifyChanged() => Changed?.Invoke();
}
