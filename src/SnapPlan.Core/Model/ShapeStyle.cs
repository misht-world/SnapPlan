namespace SnapPlan.Core.Model;

/// <summary>Arrowhead kind (SPEC §3.1).</summary>
public enum ArrowHead
{
    Filled,
    Open,
    None,
}

/// <summary>
/// Style of a shape. <see cref="Width"/> is in physical pixels of the captured image.
/// The halo (SPEC §4) is part of the style like the colour: on/off and white/black per shape.
/// <see cref="Head"/> and <see cref="BothEnds"/> only matter for arrows.
/// </summary>
public sealed record ShapeStyle(
    Color32 Color,
    double Width,
    bool Dashed,
    bool Halo,
    Color32 HaloColor,
    ArrowHead Head = ArrowHead.Filled,
    bool BothEnds = false)
{
    /// <summary>Default annotation red (SPEC §4).</summary>
    public static readonly Color32 DefaultColor = Color32.FromHex("#D92D20");

    public static readonly Color32 HaloWhite = Color32.FromHex("#FFFFFF");
    public static readonly Color32 HaloBlack = Color32.FromHex("#000000");

    /// <summary>Default line width in DIP (SPEC §4).</summary>
    public const double DefaultWidthDip = 2;

    /// <summary>Halo width on each side of the stroke, in DIP (SPEC §4: w = 2 px, constant).</summary>
    public const double HaloWidthDip = 2;

    /// <summary>The default style for a capture made on a monitor with the given DPI scale: red, 2 px, solid, white halo.</summary>
    public static ShapeStyle Default(double dpiScale) => new(DefaultColor, DefaultWidthDip * dpiScale, Dashed: false, Halo: true, HaloWhite);

    /// <summary>Dash pattern in pixels (dash, gap), proportional to the width (SPEC §4); null when solid.</summary>
    public IReadOnlyList<double>? DashPattern => Dashed ? [4 * Width, 3 * Width] : null;
}
