using SnapPlan.Core.Model;

namespace SnapPlan.Core.Settings;

/// <summary>
/// What the editor remembers between captures (SPEC §4, §4а, §4б): the style for new shapes (width in DIP,
/// so it is monitor-independent), the halo switch and colour, fade amount and grayscale, canvas background.
/// The fade switch itself is not remembered: every capture starts unfaded.
/// </summary>
public sealed record EditorPreferences(
    CanvasBackground Background,
    Color32 Color,
    double WidthDip,
    bool Dashed,
    HaloSettings Halo,
    double FadeIntensity,
    bool FadeGrayscale)
{
    public static EditorPreferences Default { get; } = new(
        CanvasBackground.White, ShapeStyle.DefaultColor, ShapeStyle.DefaultWidthDip, Dashed: false,
        HaloSettings.Default, FadeSettings.DefaultIntensity, FadeGrayscale: false);

    /// <summary>Line widths offered in the style panel, in DIP (SPEC §4).</summary>
    public static IReadOnlyList<double> Widths { get; } = [1, 2, 3, 5];

    public ShapeStyle StyleFor(double dpiScale) => new(Color, WidthDip * dpiScale, Dashed);

    public FadeSettings InitialFade => new(Enabled: false, FadeIntensity, FadeGrayscale);

    /// <summary>Remembers a style chosen in a scene with the given DPI (the per-shape halo override is not remembered).</summary>
    public EditorPreferences WithStyle(ShapeStyle style, double dpiScale) =>
        this with { Color = style.Color, WidthDip = Math.Round(style.Width / dpiScale, 2), Dashed = style.Dashed };

    public EditorPreferences WithFade(FadeSettings fade) => this with { FadeIntensity = fade.Intensity, FadeGrayscale = fade.Grayscale };
}
