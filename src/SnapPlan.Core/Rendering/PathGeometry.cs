using SnapPlan.Core.Geometry;

namespace SnapPlan.Core.Rendering;

/// <summary>A segment of a <see cref="PathFigure"/>, continuing from the previous point.</summary>
public abstract record PathSegment(PointD To);

public sealed record LineSegment(PointD To) : PathSegment(To);

public sealed record CubicBezierSegment(PointD Control1, PointD Control2, PointD To) : PathSegment(To);

/// <summary>Elliptical arc, SVG semantics. <paramref name="Clockwise"/> is on screen (y down).</summary>
public sealed record ArcSegment(PointD To, double RadiusX, double RadiusY, double RotationDegrees, bool LargeArc, bool Clockwise)
    : PathSegment(To);

public sealed record PathFigure(PointD Start, IReadOnlyList<PathSegment> Segments, bool Closed);

/// <summary>Ready-made geometry handed to an <see cref="IRenderer"/>: renderers never compute shapes themselves.</summary>
public sealed record PathGeometry(IReadOnlyList<PathFigure> Figures)
{
    public static PathGeometry Polygon(params PointD[] points) =>
        new([new PathFigure(points[0], points.Skip(1).Select(p => (PathSegment)new LineSegment(p)).ToList(), Closed: true)]);

    public static PathGeometry Rectangle(RectD r) => Polygon(r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft);

    public static PathGeometry Polyline(params PointD[] points) =>
        new([new PathFigure(points[0], points.Skip(1).Select(p => (PathSegment)new LineSegment(p)).ToList(), Closed: false)]);
}
