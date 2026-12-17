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

    /// <summary>Rotation of the screenshot about its centre, in degrees, clockwise (SPEC §4г); (-180, 180].</summary>
    public double Rotation { get; internal set; }

    /// <summary>
    /// Rotated screenshot, "crop edges": the automatic canvas is the largest upright rectangle inside the turned
    /// screenshot (no background corners) instead of the box around it.
    /// </summary>
    public bool CropEdges { get; internal set; }

    public PointD ImageCenter => new(ImageWidth / 2.0, ImageHeight / 2.0);

    /// <summary>Corners of the screenshot as drawn (turned by <see cref="Rotation"/>).</summary>
    public PointD[] ImageCorners => Turning.Corners(ImageBounds, Turning.ToRadians(Rotation));

    /// <summary>
    /// The picture area the automatic canvas starts from: the screenshot, or when rotated the box around it — or with
    /// <see cref="CropEdges"/> the largest upright rectangle inside it.
    /// </summary>
    public RectD ImageArea => ImageAreaFor(Rotation, CropEdges);

    public RectD ImageAreaFor(double rotation, bool cropEdges)
    {
        if (rotation == 0)
            return ImageBounds;
        double radians = Turning.ToRadians(rotation);
        if (!cropEdges)
            return Polygon.Bounds(Turning.Corners(ImageBounds, radians));
        var size = Turning.InscribedSize(ImageWidth, ImageHeight, radians);
        var c = ImageCenter;
        return new RectD(c.X - size.Width / 2, c.Y - size.Height / 2, size.Width, size.Height);
    }

    /// <summary>Marks that count as the user's work (the north sign is a scene option, not a mark).</summary>
    public bool HasMarks => _shapes.Any(s => s is not NorthArrowShape);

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

    private static bool IsOnTop(Shape shape) => shape is TextShape or LeaderShape or DimensionShape or NorthArrowShape;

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
        var area = ImageArea;
        if (Rotation != 0 && CropEdges)
        {
            // Crop edges: exactly the picture inside the turned screenshot (rounded inward), whatever the marks do,
            // so no background corner ever shows; marks past it are clipped.
            int cl = (int)Math.Ceiling(area.Left - 1e-6), ct = (int)Math.Ceiling(area.Top - 1e-6);
            return new PixelRect(cl, ct, (int)Math.Floor(area.Right + 1e-6) - cl, (int)Math.Floor(area.Bottom + 1e-6) - ct);
        }
        double left = area.Left, top = area.Top, right = area.Right, bottom = area.Bottom;
        foreach (var shape in shapes)
        {
            var b = OuterBounds(shape);
            if (b.Left < area.Left) left = Math.Min(left, b.Left - CanvasMargin);
            if (b.Top < area.Top) top = Math.Min(top, b.Top - CanvasMargin);
            if (b.Right > area.Right) right = Math.Max(right, b.Right + CanvasMargin);
            if (b.Bottom > area.Bottom) bottom = Math.Max(bottom, b.Bottom + CanvasMargin);
        }
        // Whole pixels; a hair of rounding noise (a turned picture's corners) must not add a pixel.
        const double Noise = 1e-6;
        int l = (int)Math.Floor(left + Noise), t = (int)Math.Floor(top + Noise);
        return new PixelRect(l, t, (int)Math.Ceiling(right - Noise) - l, (int)Math.Ceiling(bottom - Noise) - t);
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
