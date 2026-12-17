using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.Core.Rendering;

/// <summary>Stroke parameters. <see cref="Dashes"/> is an absolute (dash, gap, …) pattern in pixels, or null for solid.</summary>
public sealed record Pen(Color32 Color, double Width, IReadOnlyList<double>? Dashes = null);

/// <summary>
/// Minimal drawing surface. Coordinates are physical pixels of the captured image (scene space);
/// the renderer only maps them to its target. All geometry is computed by Core.
/// </summary>
public interface IRenderer
{
    void FillRectangle(RectD rect, Color32 color);

    void FillPath(PathGeometry path, Color32 color);

    void StrokePath(PathGeometry path, Pen pen);

    /// <summary>
    /// Draws the scene's base screenshot into <paramref name="destination"/>; in shades of gray when
    /// <paramref name="grayscale"/> (a pixel operation, so it belongs to the renderer).
    /// </summary>
    /// <paramref name="rotationDegrees"/> turns it clockwise about the centre of <paramref name="destination"/>.
    void DrawBaseImage(RectD destination, bool grayscale, double rotationDegrees);

    /// <summary>
    /// Draws (possibly multi-line) text with its top-left at <paramref name="origin"/>. With a
    /// <paramref name="haloColor"/>, first strokes the glyph outlines <paramref name="haloWidth"/> wide on each side.
    /// Measurement must match <see cref="ITextMeasurer"/>. Lines are aligned by <paramref name="align"/> inside a block
    /// <paramref name="width"/> wide (the measured width).
    /// </summary>
    void DrawText(string text, PointD origin, string fontFamily, double fontSize, Color32 color, Color32? haloColor, double haloWidth, TextAlign align, double width);

    void PushClip(RectD rect);

    void PopClip();
}

/// <summary>Measures a text block the way the renderer draws it (implemented in the App, where fonts live).</summary>
public interface ITextMeasurer
{
    SizeD Measure(string text, string fontFamily, double fontSize);
}
