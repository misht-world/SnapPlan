using SnapPlan.Core.Geometry;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Model;

/// <summary>
/// A text label (SPEC §3.5): multi-line text placed at <see cref="Position"/> — the top of its left edge, centre or
/// right edge, by the style's <see cref="TextAlign"/> (so typing grows the block away from that point) — optionally on
/// a white plate. <see cref="Size"/> is the measured text block (by the App's <see cref="ITextMeasurer"/>), stored so Core
/// can do bounds and hit testing without fonts. Moved by dragging; sized by the font size in the style.
/// </summary>
public sealed record TextShape(Guid Id, ShapeStyle Style, PointD Position, string Text, SizeD Size) : Shape(Id, Style)
{
    public static TextShape Create(ShapeStyle style, PointD position, string text, ITextMeasurer measurer) =>
        new TextShape(Guid.NewGuid(), style, position, text, default).Relayout(measurer);

    /// <summary>Gap between the text and the plate edge.</summary>
    public double Padding => TextFrame.Padding(Style);

    /// <summary>Top-left of the text block (the letters, inside the plate padding).</summary>
    public PointD TextOrigin => Style.Align switch
    {
        TextAlign.Center => new PointD(Position.X - Size.Width / 2, Position.Y),
        TextAlign.Right => new PointD(Position.X - Size.Width, Position.Y),
        _ => Position,
    };

    public RectD Frame => TextFrame.Frame(TextOrigin, Size, Style);

    public override RectD Bounds => Frame;

    public override RectD VisualBounds => Frame;

    public override IReadOnlyList<ShapePart> Parts => TextFrame.Parts(TextOrigin, Text, Size, Style, Style.Align);

    public override IReadOnlyList<PointD> Handles => [];

    public override bool HitTest(PointD p, double tolerance) => Frame.Inflate(tolerance).Contains(p);

    /// <summary>The block moves with its centre and stays horizontal.</summary>
    public override Shape Turn(PointD center, double radians)
    {
        var c = Frame.Center;
        return this with { Position = Position + (Turning.RotateAbout(c, center, radians) - c) };
    }

    public override Shape Translate(double dx, double dy) => this with { Position = new PointD(Position.X + dx, Position.Y + dy) };

    public override Shape MoveHandle(int index, PointD to, bool constrain) => this;

    /// <summary>Re-measures after the text, font or size changed.</summary>
    public TextShape Relayout(ITextMeasurer measurer) => this with { Size = TextFrame.Measure(Text, Style, measurer) };
}

/// <summary>The text block shared by text labels and leaders: padding, frame (plate) and parts.</summary>
public static class TextFrame
{
    /// <summary>Plate padding relative to the font size, left/right.</summary>
    public const double PaddingRatio = 0.3;

    /// <summary>
    /// Top/bottom padding: smaller, because the measured line height already includes the font's own spacing
    /// (so a leader coming from above or below ends close to the letters).
    /// </summary>
    public const double VerticalPaddingRatio = 0.1;

    public static double Padding(ShapeStyle style) => style.FontSize * PaddingRatio;

    public static double VerticalPadding(ShapeStyle style) => style.FontSize * VerticalPaddingRatio;

    public static RectD Frame(PointD position, SizeD size, ShapeStyle style) =>
        new RectD(position.X, position.Y, size.Width, size.Height).Inflate(Padding(style), VerticalPadding(style));

    /// <summary>Measured size of <paramref name="text"/>; an empty text still has one line's height.</summary>
    public static SizeD Measure(string text, ShapeStyle style, ITextMeasurer measurer)
    {
        var size = measurer.Measure(text.Length == 0 ? " " : text, style.FontFamily, style.FontSize);
        return text.Length == 0 ? size with { Width = 0 } : size;
    }

    public static IReadOnlyList<ShapePart> Parts(PointD position, string text, SizeD size, ShapeStyle style, TextAlign align = TextAlign.Left)
    {
        var parts = new List<ShapePart>(2);
        if (style.Plate)
            parts.Add(new FillPart(PathGeometry.Rectangle(Frame(position, size, style)), ShapeStyle.PlateColor, Outlined: false) { TakesHalo = false });
        if (text.Length > 0)
            parts.Add(new TextPart(text, position, style.FontFamily, style.FontSize, align, size.Width));
        return parts;
    }
}
