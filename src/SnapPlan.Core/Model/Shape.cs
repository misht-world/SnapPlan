using SnapPlan.Core.Geometry;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Model;

/// <summary>
/// An annotation. Shapes are immutable: every edit produces a new instance with the same <see cref="Id"/>,
/// and commands swap instances in the <see cref="Scene"/> (this keeps undo trivial).
/// </summary>
public abstract record Shape(Guid Id, ShapeStyle Style)
{
    /// <summary>Geometric bounds (stroke centre line).</summary>
    public abstract RectD Bounds { get; }

    /// <summary>Bounds of everything drawn, including the stroke width.</summary>
    public virtual RectD VisualBounds => Bounds.Inflate(Style.Width / 2);

    /// <summary>What to draw, in scene coordinates (lines and fills; the halo follows them).</summary>
    public abstract IReadOnlyList<ShapePart> Parts { get; }

    /// <summary>
    /// The area to fill when the style has a fill (closed shapes, SPEC §3.4, §3.6), as a polygon; null when the shape
    /// cannot be filled.
    /// </summary>
    public virtual IReadOnlyList<PointD>? FillRegion => null;

    /// <summary>True when the shape has a fill, so its inside is clickable too.</summary>
    public bool IsFilled => Style.Fill != FillKind.None && FillRegion is { Count: >= 3 };

    /// <summary>Edit handles, in a fixed per-shape order understood by <see cref="MoveHandle"/>.</summary>
    public abstract IReadOnlyList<PointD> Handles { get; }

    /// <summary>True when <paramref name="p"/> is within <paramref name="tolerance"/> of the visible shape.</summary>
    public abstract bool HitTest(PointD p, double tolerance);

    public abstract Shape Translate(double dx, double dy);

    /// <param name="constrain">Shift held: keep proportions (shape specific).</param>
    public abstract Shape MoveHandle(int index, PointD to, bool constrain);

    /// <summary>
    /// Seed of this shape's sketch wobble (SPEC §4): derived from the stored <see cref="Id"/>, so it never changes
    /// for the shape (moves, edits, undo) and a duplicate gets its own.
    /// </summary>
    public int SketchSeed
    {
        get
        {
            Span<byte> bytes = stackalloc byte[16];
            Id.TryWriteBytes(bytes);
            return BitConverter.ToInt32(bytes[..4]) ^ BitConverter.ToInt32(bytes[4..8]) ^ BitConverter.ToInt32(bytes[8..12]) ^ BitConverter.ToInt32(bytes[12..]);
        }
    }

    public Shape WithStyle(ShapeStyle style) => this with { Style = style };

    public Shape WithId(Guid id) => this with { Id = id };
}
