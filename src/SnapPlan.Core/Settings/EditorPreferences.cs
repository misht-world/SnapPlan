using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.Core.Settings;

/// <summary>A remembered shape style with sizes in DIP (monitor-independent); <see cref="ToStyle"/> gives pixels.</summary>
public sealed record StyleDip(
    Color32 Color,
    double WidthDip,
    LinePattern Line,
    bool Halo,
    Color32 HaloColor,
    ArrowHead Head,
    bool BothEnds,
    string FontFamily,
    double FontSizeDip,
    bool Plate,
    LeaderEnd LeaderEnd,
    FillKind Fill,
    double FillOpacity,
    DimensionEnd DimensionEnd = DimensionEnd.Tick,
    TextAlign Align = TextAlign.Left)
{
    public static StyleDip Default { get; } = FromStyle(ShapeStyle.Default(1), 1);

    /// <summary>The style a kind starts with: the default, except the highlighter (yellow, 20 DIP, no halo).</summary>
    public static StyleDip DefaultFor(ShapeKind kind) => kind == ShapeKind.Highlighter
        ? Default with { Color = HighlighterShape.DefaultColor, WidthDip = HighlighterShape.DefaultWidthDip, Halo = false }
        : Default;

    public ShapeStyle ToStyle(double dpiScale) =>
        new(Color, WidthDip * dpiScale, Line, Halo, HaloColor, Head, BothEnds, FontFamily, FontSizeDip * dpiScale, Plate, LeaderEnd, Fill, FillOpacity, DimensionEnd, CloudEdge.ArcLengthDip * dpiScale, Align);

    public static StyleDip FromStyle(ShapeStyle s, double dpiScale) =>
        new(s.Color, Math.Round(s.Width / dpiScale, 2), s.Line, s.Halo, s.HaloColor, s.Head, s.BothEnds,
            s.FontFamily, Math.Round(s.FontSize / dpiScale, 2), s.Plate, s.LeaderEnd, s.Fill, s.FillOpacity, s.DimensionEnd, s.Align);
}

/// <summary>
/// What the editor remembers between captures (SPEC §4, §4а, §4б): a style per kind of mark (arrows, leaders, clouds…
/// each keep their own colour, line, halo, fill, fonts), the last arrow bend, fade amount and grayscale, sketch mode
/// and canvas background. The fade switch itself is not remembered: every capture starts unfaded.
/// </summary>
public sealed record EditorPreferences(
    CanvasBackground Background,
    IReadOnlyDictionary<ShapeKind, StyleDip> Styles,
    double FadeIntensity,
    bool FadeGrayscale,
    bool Sketch,
    PointD ArrowBend)
{
    /// <summary>A straight arrow: mid at the middle of the chord, no sideways offset.</summary>
    public static readonly PointD StraightBend = new(0.5, 0);

    public static EditorPreferences Default { get; } = new(
        CanvasBackground.White, new Dictionary<ShapeKind, StyleDip>(), FadeSettings.DefaultIntensity, FadeGrayscale: false, Sketch: false, StraightBend);

    /// <summary>Line widths offered in the style panel, in DIP (SPEC §4).</summary>
    public static IReadOnlyList<double> Widths { get; } = [1, 2, 3, 5];

    /// <summary>Font sizes offered in the style panel, in DIP (SPEC §4: 10–48, default 14).</summary>
    public static IReadOnlyList<double> FontSizes { get; } = [10, 12, 14, 16, 18, 24, 32, 48];

    public StyleDip StyleDipFor(ShapeKind kind) => Styles.TryGetValue(kind, out var s) ? s : StyleDip.DefaultFor(kind);

    public ShapeStyle StyleFor(ShapeKind kind, double dpiScale) => StyleDipFor(kind).ToStyle(dpiScale);

    /// <summary>Folder of the last "Save as" (null: the Pictures folder).</summary>
    public string? SaveFolder { get; init; }

    /// <summary>Rotation option "crop edges" (SPEC §4г). The angle itself is not remembered: every capture starts at 0°.</summary>
    public bool RotationCrop { get; init; }

    /// <summary>"Show north": new captures start with the north sign.</summary>
    public bool ShowNorth { get; init; }

    public FadeSettings InitialFade => new(Enabled: false, FadeIntensity, FadeGrayscale);

    /// <summary>Remembers the style of one kind, chosen in a scene with the given DPI.</summary>
    public EditorPreferences WithStyle(ShapeKind kind, ShapeStyle style, double dpiScale)
    {
        var styles = Styles.ToDictionary(p => p.Key, p => p.Value);
        styles[kind] = StyleDip.FromStyle(style, dpiScale);
        return this with { Styles = styles };
    }

    public EditorPreferences WithFade(FadeSettings fade) => this with { FadeIntensity = fade.Intensity, FadeGrayscale = fade.Grayscale };

    public bool Equals(EditorPreferences? other) =>
        other is not null
        && Background == other.Background
        && FadeIntensity.Equals(other.FadeIntensity)
        && FadeGrayscale == other.FadeGrayscale
        && Sketch == other.Sketch
        && ArrowBend == other.ArrowBend
        && SaveFolder == other.SaveFolder
        && RotationCrop == other.RotationCrop
        && ShowNorth == other.ShowNorth
        && Enum.GetValues<ShapeKind>().All(k => StyleDipFor(k) == other.StyleDipFor(k));

    public override int GetHashCode() => HashCode.Combine(Background, FadeIntensity, FadeGrayscale, Sketch, ArrowBend);
}
