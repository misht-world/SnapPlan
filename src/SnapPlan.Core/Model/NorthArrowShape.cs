using SnapPlan.Core.Geometry;
using SnapPlan.Core.Rendering;

namespace SnapPlan.Core.Model;

/// <summary>
/// The north sign (SPEC §4г, "Show north"): an arrow with a horizontal "N" beyond its tip, centred on
/// <see cref="Position"/>. <see cref="Angle"/> is how far north is turned from straight up (radians, clockwise on
/// screen): the screenshot is taken as north-up, so the angle follows the picture's rotation. Sized by the font size.
/// </summary>
public sealed record NorthArrowShape(Guid Id, ShapeStyle Style, PointD Position, double Angle, SizeD LetterSize) : Shape(Id, Style)
{
    public const string Letter = "N";

    /// <summary>Arrow length relative to the font size.</summary>
    public const double LengthRatio = 2.6;

    public static NorthArrowShape Create(ShapeStyle style, PointD position, double angle, ITextMeasurer measurer) =>
        new NorthArrowShape(Guid.NewGuid(), style, position, angle, default).Relayout(measurer);

    /// <summary>Unit vector toward north.</summary>
    public PointD Direction => new(Math.Sin(Angle), -Math.Cos(Angle));

    public double Length => Style.FontSize * LengthRatio;

    public PointD Tip => Position + Direction * (Length / 2);

    public PointD Tail => Position - Direction * (Length / 2);

    public double HeadLength => Math.Min(8 + 4 * Style.Width, Length / 2);

    /// <summary>Centre of the letter, a little beyond the tip.</summary>
    public PointD LetterCenter => Tip + Direction * (0.25 * Style.FontSize + Math.Max(LetterSize.Width, LetterSize.Height) / 2);

    public PointD LetterOrigin => new(LetterCenter.X - LetterSize.Width / 2, LetterCenter.Y - LetterSize.Height / 2);

    public RectD LetterFrame => TextFrame.Frame(LetterOrigin, LetterSize, Style);

    public override RectD Bounds => Polygon.Bounds([Tail, Tip]).Inflate(HeadLength * 0.4).Union(LetterFrame);

    public override IReadOnlyList<ShapePart> Parts
    {
        get
        {
            var d = Direction;
            var n = new PointD(-d.Y, d.X);
            double head = HeadLength;
            var baseCenter = Tip - d * head;
            var parts = new List<ShapePart>
            {
                new StrokePart(PathGeometry.Polyline(Tail, Tip - d * (head * 0.8)), CanDash: false),
                new FillPart(PathGeometry.Polygon(Tip, baseCenter + n * (head * 0.4), baseCenter - n * (head * 0.4))),
            };
            parts.AddRange(TextFrame.Parts(LetterOrigin, Letter, LetterSize, Style));
            return parts;
        }
    }

    public override IReadOnlyList<PointD> Handles => [];

    public override bool HitTest(PointD p, double tolerance) =>
        PointD.DistanceToSegment(p, Tail, Tip) <= tolerance + Math.Max(Style.Width, HeadLength * 0.4)
        || LetterFrame.Inflate(tolerance).Contains(p);

    public override Shape Translate(double dx, double dy) => this with { Position = Position + new PointD(dx, dy) };

    public override Shape MoveHandle(int index, PointD to, bool constrain) => this;

    /// <summary>Points to the turned north; the sign itself is placed by the rotation (it stays in its corner).</summary>
    public override Shape Turn(PointD center, double radians) => this with { Angle = Angle + radians };

    public NorthArrowShape Relayout(ITextMeasurer measurer) => this with { LetterSize = TextFrame.Measure(Letter, Style, measurer) };
}
