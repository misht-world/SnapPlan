namespace SnapPlan.Core.Model;

/// <summary>Arrowhead kind (SPEC §3.1).</summary>
public enum ArrowHead
{
    Filled,
    Open,
    None,
}

/// <summary>What sits at the anchor of a leader (SPEC §3.2).</summary>
public enum LeaderEnd
{
    Dot,
    Arrow,
}

/// <summary>
/// How a line is drawn (SPEC §4): solid, dashed, dotted, dash-arrows "–> –>", chevrons "&gt;&gt;&gt;", or a revision-cloud
/// edge (closed shapes only: rectangles, ellipses, outlines; elsewhere it is drawn solid).
/// </summary>
public enum LinePattern
{
    Solid,
    Dashed,
    Dotted,
    DashArrows,
    Chevrons,
    Cloud,
}

/// <summary>What closes the ends of a dimension line (SPEC §3.7).</summary>
public enum DimensionEnd
{
    /// <summary>45° tick (architectural), the default.</summary>
    Tick,
    Arrow,
    Dot,

    /// <summary>Open "V" with a right angle at the tip, like the open arrowhead of arrows.</summary>
    OpenArrow,
}

/// <summary>
/// Alignment of a text label (SPEC §3.5): its lines inside the block, and which point of the block sits where it was
/// placed (left edge, centre, right edge).
/// </summary>
public enum TextAlign
{
    Left,
    Center,
    Right,
}

/// <summary>Fill of closed shapes (SPEC §3.4): none, semi-transparent solid, or ANSI31 hatch.</summary>
public enum FillKind
{
    None,
    Solid,
    Hatch,
}

/// <summary>
/// Style of a shape. Sizes (<see cref="Width"/>, <see cref="FontSize"/>) are physical pixels of the captured image.
/// The halo (SPEC §4) is part of the style like the colour. Options a shape does not use are simply ignored:
/// arrowheads matter for arrows, the leader end for leaders, the dimension end for dimensions, fonts and plate for text, fill for closed shapes.
/// </summary>
public sealed record ShapeStyle(
    Color32 Color,
    double Width,
    LinePattern Line,
    bool Halo,
    Color32 HaloColor,
    ArrowHead Head = ArrowHead.Filled,
    bool BothEnds = false,
    string FontFamily = ShapeStyle.DefaultFont,
    double FontSize = ShapeStyle.DefaultFontSizeDip,
    bool Plate = true,
    LeaderEnd LeaderEnd = LeaderEnd.Dot,
    FillKind Fill = FillKind.None,
    double FillOpacity = ShapeStyle.DefaultFillOpacity,
    DimensionEnd DimensionEnd = DimensionEnd.Tick,
    double CloudArc = SnapPlan.Core.Model.CloudEdge.ArcLengthDip,
    TextAlign Align = TextAlign.Left)
{
    /// <summary>Default annotation red (SPEC §4).</summary>
    public static readonly Color32 DefaultColor = Color32.FromHex("#D92D20");

    public static readonly Color32 HaloWhite = Color32.FromHex("#FFFFFF");
    public static readonly Color32 HaloBlack = Color32.FromHex("#000000");

    /// <summary>Text plate colour (SPEC §3.2: "с цветом фона, по умолчанию белый").</summary>
    public static readonly Color32 PlateColor = Color32.FromHex("#FFFFFF");

    /// <summary>Default line width in DIP (SPEC §4).</summary>
    public const double DefaultWidthDip = 2;

    /// <summary>Halo width on each side of the stroke, in DIP (SPEC §4: w = 2 px, constant).</summary>
    public const double HaloWidthDip = 2;

    public const string DefaultFont = "Segoe UI";
    public const double DefaultFontSizeDip = 14;
    public const double DefaultFillOpacity = 0.25;

    /// <summary>The default style for a capture made on a monitor with the given DPI scale: red, 2 px, solid, white halo.</summary>
    public static ShapeStyle Default(double dpiScale) =>
        new(DefaultColor, DefaultWidthDip * dpiScale, LinePattern.Solid, Halo: true, HaloWhite, FontSize: DefaultFontSizeDip * dpiScale,
            CloudArc: SnapPlan.Core.Model.CloudEdge.ArcLengthDip * dpiScale);

    /// <summary>True when a closed shape draws its edge as a revision cloud (arcs <see cref="CloudArc"/> pixels long).</summary>
    public bool CloudEdge => Line == LinePattern.Cloud;

    /// <summary>Dash pattern in pixels (dash, gap), proportional to the width (SPEC §4); null when solid.</summary>
    public IReadOnlyList<double>? DashPattern => Line == LinePattern.Dashed ? [4 * Width, 3 * Width] : null;
}
