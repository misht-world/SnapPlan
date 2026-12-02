namespace SnapPlan.Core.Model;

/// <summary>The kinds of marks; each remembers its own style (SPEC §4).</summary>
public enum ShapeKind
{
    Arrow,
    Leader,
    Text,
    Cloud,
    Contour,
    Rectangle,
    Ellipse,
    Dimension,
    Highlighter,
}

public static class ShapeKinds
{
    public static ShapeKind Of(Shape shape) => shape switch
    {
        ArrowShape => ShapeKind.Arrow,
        LeaderShape => ShapeKind.Leader,
        TextShape => ShapeKind.Text,
        CloudShape => ShapeKind.Cloud,
        PolygonShape => ShapeKind.Contour,
        RectangleShape => ShapeKind.Rectangle,
        EllipseShape => ShapeKind.Ellipse,
        DimensionShape => ShapeKind.Dimension,
        HighlighterShape => ShapeKind.Highlighter,
        _ => throw new ArgumentOutOfRangeException(nameof(shape), shape.GetType().Name, null),
    };
}
