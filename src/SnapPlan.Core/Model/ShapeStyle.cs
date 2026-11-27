namespace SnapPlan.Core.Model;

/// <summary>Per-shape halo override (SPEC §4): follow the scene switch, or force it on/off.</summary>
public enum HaloMode
{
    Auto,
    On,
    Off,
}

/// <summary>Stroke style of a shape. <see cref="Width"/> is in physical pixels of the captured image.</summary>
public sealed record ShapeStyle(Color32 Color, double Width, bool Dashed, HaloMode Halo = HaloMode.Auto)
{
    /// <summary>Default annotation red (SPEC §4).</summary>
    public static readonly Color32 DefaultColor = Color32.FromHex("#D92D20");

    /// <summary>Default line width in DIP (SPEC §4).</summary>
    public const double DefaultWidthDip = 2;

    /// <summary>The default style for a capture made on a monitor with the given DPI scale.</summary>
    public static ShapeStyle Default(double dpiScale) => new(DefaultColor, DefaultWidthDip * dpiScale, Dashed: false);

    /// <summary>Dash pattern in pixels (dash, gap), proportional to the width (SPEC §4); null when solid.</summary>
    public IReadOnlyList<double>? DashPattern => Dashed ? [4 * Width, 3 * Width] : null;
}
