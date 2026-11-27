namespace SnapPlan.Core.Geometry;

/// <summary>An axis-aligned rectangle with double precision. Width and Height are never negative.</summary>
public readonly record struct RectD
{
    public RectD(double x, double y, double width, double height)
    {
        X = width >= 0 ? x : x + width;
        Y = height >= 0 ? y : y + height;
        Width = Math.Abs(width);
        Height = Math.Abs(height);
    }

    public double X { get; }
    public double Y { get; }
    public double Width { get; }
    public double Height { get; }

    public double Left => X;
    public double Top => Y;
    public double Right => X + Width;
    public double Bottom => Y + Height;

    public PointD TopLeft => new(Left, Top);
    public PointD TopRight => new(Right, Top);
    public PointD BottomRight => new(Right, Bottom);
    public PointD BottomLeft => new(Left, Bottom);
    public PointD Center => new(X + Width / 2, Y + Height / 2);

    public static RectD FromCorners(PointD a, PointD b) => new(a.X, a.Y, b.X - a.X, b.Y - a.Y);

    public static RectD FromPixels(PixelRect r) => new(r.X, r.Y, r.Width, r.Height);

    public bool Contains(PointD p) => p.X >= Left && p.X <= Right && p.Y >= Top && p.Y <= Bottom;

    public bool Contains(RectD r) => r.Left >= Left && r.Right <= Right && r.Top >= Top && r.Bottom <= Bottom;

    public bool IntersectsWith(RectD r) => r.Left <= Right && r.Right >= Left && r.Top <= Bottom && r.Bottom >= Top;

    public RectD Inflate(double amount) => Inflate(amount, amount);

    public RectD Inflate(double dx, double dy) => new(X - dx, Y - dy, Width + 2 * dx, Height + 2 * dy);

    public RectD Offset(double dx, double dy) => new(X + dx, Y + dy, Width, Height);

    public RectD Union(RectD other)
    {
        double left = Math.Min(Left, other.Left), top = Math.Min(Top, other.Top);
        return new RectD(left, top, Math.Max(Right, other.Right) - left, Math.Max(Bottom, other.Bottom) - top);
    }

    public override string ToString() => $"{X:0.##},{Y:0.##} {Width:0.##}x{Height:0.##}";
}
