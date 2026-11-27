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

    /// <summary>Draws the scene's base screenshot into <paramref name="destination"/>.</summary>
    void DrawBaseImage(RectD destination);

    void PushClip(RectD rect);

    void PopClip();
}
