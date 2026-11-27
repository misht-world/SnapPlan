namespace SnapPlan.Core.Rendering;

/// <summary>
/// A piece of a shape for the renderer. A shape is drawn as its parts, each with the shape's colour and width;
/// the halo pass strokes every part's path wider in the halo colour (SPEC §4).
/// </summary>
public abstract record ShapePart(PathGeometry Path);

/// <summary>A stroked path. <paramref name="CanDash"/> is false for parts that stay solid in dashed style (arrowheads).</summary>
public sealed record StrokePart(PathGeometry Path, bool CanDash = true) : ShapePart(Path);

/// <summary>A filled area (e.g. a solid arrowhead), also outlined with the stroke width so it matches the lines.</summary>
public sealed record FillPart(PathGeometry Path) : ShapePart(Path);
