using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.Core.Rendering;

/// <summary>
/// A piece of a shape for the renderer. A shape is drawn as its parts with the shape's colour and width;
/// the halo pass strokes every part with <see cref="TakesHalo"/> wider in the halo colour (SPEC §4).
/// </summary>
public abstract record ShapePart(PathGeometry Path)
{
    public bool TakesHalo { get; init; } = true;
}

/// <summary>
/// A stroked path. <paramref name="CanDash"/> is false for parts that stay solid whatever the line type
/// (arrowheads, ticks, extension lines); the others follow the style's <see cref="LinePattern"/>.
/// </summary>
public sealed record StrokePart(PathGeometry Path, bool CanDash = true) : ShapePart(Path);

/// <summary>
/// A filled area. By default in the shape colour and outlined with the stroke width so it matches the lines
/// (a solid arrowhead, a leader dot); a text plate uses its own <paramref name="Color"/> and no outline.
/// </summary>
public sealed record FillPart(PathGeometry Path, Color32? Color = null, bool Outlined = true) : ShapePart(Path);

/// <summary>
/// Text drawn by the renderer (fonts are the renderer's business). Its halo is built by the renderer from the
/// glyph outlines — the one exception to "Core gives the outline path" (CLAUDE.md).
/// </summary>
/// <paramref name="Width"/> is the measured block width; <paramref name="Align"/> places each line inside it.
public sealed record TextPart(string Text, PointD Origin, string FontFamily, double FontSize, TextAlign Align = TextAlign.Left, double Width = 0)
    : ShapePart(new PathGeometry([]));
