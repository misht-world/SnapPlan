using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.Core.Rendering;

/// <summary>
/// Paints the canvas background presets (SPEC §4б). Grids are anchored to the screenshot's top-left corner;
/// the screenshot is drawn on top afterwards, so they only show in the expanded area.
/// </summary>
public static class CanvasBackgroundPainter
{
    /// <summary>Grid step in pixels.</summary>
    public const double GridStep = 20;

    public static readonly Color32 White = Color32.FromHex("#FFFFFF");
    public static readonly Color32 LightGray = Color32.FromHex("#ECEDEF");
    public static readonly Color32 DarkGround = Color32.FromHex("#2B3036");
    public static readonly Color32 DotColor = Color32.FromHex("#C3C8CF");
    public static readonly Color32 LineColor = Color32.FromHex("#E2E5EA");
    public static readonly Color32 DarkLineColor = Color32.FromHex("#3B424B");

    private const double DotRadius = 1.2;

    public static void Paint(IRenderer renderer, CanvasBackground background, RectD area)
    {
        switch (background)
        {
            case CanvasBackground.White:
                renderer.FillRectangle(area, White);
                break;
            case CanvasBackground.LightGray:
                renderer.FillRectangle(area, LightGray);
                break;
            case CanvasBackground.DotGrid:
                renderer.FillRectangle(area, White);
                renderer.FillPath(Dots(area), DotColor);
                break;
            case CanvasBackground.LineGrid:
                renderer.FillRectangle(area, White);
                renderer.StrokePath(Lines(area), new Pen(LineColor, 1));
                break;
            case CanvasBackground.Dark:
                renderer.FillRectangle(area, DarkGround);
                renderer.StrokePath(Lines(area), new Pen(DarkLineColor, 1));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(background), background, null);
        }
    }

    /// <summary>Grid coordinates (multiples of <see cref="GridStep"/>) within [from, to].</summary>
    public static IEnumerable<double> GridCoordinates(double from, double to)
    {
        for (double v = Math.Ceiling(from / GridStep) * GridStep; v <= to; v += GridStep)
            yield return v;
    }

    /// <summary>One line per grid coordinate, offset by half a pixel so 1 px lines stay crisp.</summary>
    public static PathGeometry Lines(RectD area)
    {
        var figures = new List<PathFigure>();
        foreach (double x in GridCoordinates(area.Left, area.Right))
            figures.Add(new PathFigure(new PointD(x + 0.5, area.Top), [new LineSegment(new PointD(x + 0.5, area.Bottom))], Closed: false));
        foreach (double y in GridCoordinates(area.Top, area.Bottom))
            figures.Add(new PathFigure(new PointD(area.Left, y + 0.5), [new LineSegment(new PointD(area.Right, y + 0.5))], Closed: false));
        return new PathGeometry(figures);
    }

    /// <summary>A small dot (two half-circle arcs) at every grid intersection.</summary>
    public static PathGeometry Dots(RectD area)
    {
        var figures = new List<PathFigure>();
        foreach (double x in GridCoordinates(area.Left, area.Right))
        {
            foreach (double y in GridCoordinates(area.Top, area.Bottom))
            {
                var left = new PointD(x - DotRadius, y);
                var right = new PointD(x + DotRadius, y);
                figures.Add(new PathFigure(left,
                [
                    new ArcSegment(right, DotRadius, DotRadius, 0, LargeArc: false, Clockwise: true),
                    new ArcSegment(left, DotRadius, DotRadius, 0, LargeArc: false, Clockwise: true),
                ], Closed: true));
            }
        }
        return new PathGeometry(figures);
    }
}
