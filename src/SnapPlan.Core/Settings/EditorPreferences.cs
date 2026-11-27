using SnapPlan.Core.Model;

namespace SnapPlan.Core.Settings;

/// <summary>
/// What the editor remembers between captures (SPEC §4, §4а, §4б): the style for new shapes (sizes in DIP,
/// so they are monitor-independent; halo, arrowheads, fonts, plate, leader end and fill included),
/// fade amount and grayscale, canvas background. The fade switch itself is not remembered: every capture starts unfaded.
/// </summary>
public sealed record EditorPreferences(
    CanvasBackground Background,
    Color32 Color,
    double WidthDip,
    bool Dashed,
    bool Halo,
    Color32 HaloColor,
    double FadeIntensity,
    bool FadeGrayscale,
    ArrowHead Head = ArrowHead.Filled,
    bool BothEnds = false,
    string FontFamily = ShapeStyle.DefaultFont,
    double FontSizeDip = ShapeStyle.DefaultFontSizeDip,
    bool Plate = true,
    LeaderEnd LeaderEnd = LeaderEnd.Dot,
    FillKind Fill = FillKind.None,
    double FillOpacity = ShapeStyle.DefaultFillOpacity,
    bool Sketch = false)
{
    public static EditorPreferences Default { get; } = new(
        CanvasBackground.White, ShapeStyle.DefaultColor, ShapeStyle.DefaultWidthDip, Dashed: false,
        Halo: true, ShapeStyle.HaloWhite, FadeSettings.DefaultIntensity, FadeGrayscale: false);

    /// <summary>Line widths offered in the style panel, in DIP (SPEC §4).</summary>
    public static IReadOnlyList<double> Widths { get; } = [1, 2, 3, 5];

    /// <summary>Font sizes offered in the style panel, in DIP (SPEC §4: 10–48, default 14).</summary>
    public static IReadOnlyList<double> FontSizes { get; } = [10, 12, 14, 16, 18, 24, 32, 48];

    public ShapeStyle StyleFor(double dpiScale) =>
        new(Color, WidthDip * dpiScale, Dashed, Halo, HaloColor, Head, BothEnds, FontFamily, FontSizeDip * dpiScale, Plate, LeaderEnd, Fill, FillOpacity);

    public FadeSettings InitialFade => new(Enabled: false, FadeIntensity, FadeGrayscale);

    /// <summary>Remembers a style chosen in a scene with the given DPI.</summary>
    public EditorPreferences WithStyle(ShapeStyle style, double dpiScale) => this with
    {
        Color = style.Color,
        WidthDip = Math.Round(style.Width / dpiScale, 2),
        Dashed = style.Dashed,
        Halo = style.Halo,
        HaloColor = style.HaloColor,
        Head = style.Head,
        BothEnds = style.BothEnds,
        FontFamily = style.FontFamily,
        FontSizeDip = Math.Round(style.FontSize / dpiScale, 2),
        Plate = style.Plate,
        LeaderEnd = style.LeaderEnd,
        Fill = style.Fill,
        FillOpacity = style.FillOpacity,
    };

    public EditorPreferences WithFade(FadeSettings fade) => this with { FadeIntensity = fade.Intensity, FadeGrayscale = fade.Grayscale };
}
