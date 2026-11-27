namespace SnapPlan.Core.Geometry;

/// <summary>An integer, axis-aligned rectangle in physical pixels. Right and Bottom are exclusive.</summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Left => X;
    public int Top => Y;
    public int Right => X + Width;
    public int Bottom => Y + Height;

    public bool IsEmpty => Width <= 0 || Height <= 0;

    /// <summary>Rectangle spanned by two corners given in any order.</summary>
    public static PixelRect FromCorners(int x1, int y1, int x2, int y2) =>
        new(Math.Min(x1, x2), Math.Min(y1, y2), Math.Abs(x2 - x1), Math.Abs(y2 - y1));

    public bool Contains(PointD p) => p.X >= Left && p.X < Right && p.Y >= Top && p.Y < Bottom;

    public PixelRect Offset(int dx, int dy) => this with { X = X + dx, Y = Y + dy };

    /// <summary>Moves (without resizing) so the rectangle lies inside <paramref name="bounds"/> when it fits.</summary>
    public PixelRect MoveInside(PixelRect bounds) => this with
    {
        X = Math.Clamp(X, bounds.Left, Math.Max(bounds.Left, bounds.Right - Width)),
        Y = Math.Clamp(Y, bounds.Top, Math.Max(bounds.Top, bounds.Bottom - Height)),
    };

    public override string ToString() => $"{X},{Y} {Width}x{Height}";
}
