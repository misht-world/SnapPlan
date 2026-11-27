using SnapPlan.Core.Geometry;

namespace SnapPlan.Core.Layout;

/// <summary>Where the editor window opens and at what zoom (SPEC §4в). All rectangles in physical screen pixels.</summary>
/// <param name="Client">Client area of the editor window (below the title bar).</param>
/// <param name="Zoom">Image pixels → screen pixels; 1 when the image fits.</param>
/// <param name="ImageOffset">Top-left of the image inside the client area.</param>
public sealed record EditorPlacement(PixelRect Client, double Zoom, PointD ImageOffset);

public static class EditorLayout
{
    // Sizes in DIP (SPEC §4в).
    public const double TitleBar = 32;
    public const double TopMargin = 56;     // room for the floating toolbar
    public const double BottomMargin = 48;  // room for the corner chips
    public const double SideMargin = 24;
    public const double MinClientWidth = 640;
    public const double MinClientHeight = 400;

    /// <summary>
    /// Places the window so the image sits exactly over <paramref name="selection"/> at 100 %, shifted into
    /// <paramref name="workArea"/> when needed, or fitted (zoomed out) when it cannot fit at 100 %.
    /// </summary>
    public static EditorPlacement Place(PixelRect selection, PixelRect workArea, double dpiScale)
    {
        double title = TitleBar * dpiScale, top = TopMargin * dpiScale, bottom = BottomMargin * dpiScale, side = SideMargin * dpiScale;
        double availableWidth = workArea.Width;
        double availableHeight = workArea.Height - title;

        double zoom = Math.Min(1.0, Math.Min(
            (availableWidth - 2 * side) / selection.Width,
            (availableHeight - top - bottom) / selection.Height));
        zoom = Math.Max(zoom, 0.01);

        double imageWidth = selection.Width * zoom, imageHeight = selection.Height * zoom;
        int clientWidth, clientHeight;
        if (zoom < 1)
        {
            // Too big for the screen at 100 %: take the whole work area (SPEC §4в).
            clientWidth = (int)availableWidth;
            clientHeight = (int)availableHeight;
        }
        else
        {
            clientWidth = (int)Math.Ceiling(Math.Min(availableWidth, Math.Max(MinClientWidth * dpiScale, imageWidth + 2 * side)));
            clientHeight = (int)Math.Ceiling(Math.Min(availableHeight, Math.Max(MinClientHeight * dpiScale, imageHeight + top + bottom)));
        }

        // Image centred horizontally; vertically centred in the band between the toolbar and the chips.
        double offsetX = Math.Round((clientWidth - imageWidth) / 2);
        double offsetY = Math.Round(top + (clientHeight - top - bottom - imageHeight) / 2);

        // Put the image over the original selection, then keep the whole window (title bar included) on screen.
        double x = selection.X - offsetX;
        double y = selection.Y - offsetY;
        x = Math.Clamp(x, workArea.Left, workArea.Right - clientWidth);
        y = Math.Clamp(y, workArea.Top + title, workArea.Bottom - clientHeight);

        return new EditorPlacement(
            new PixelRect((int)Math.Round(x), (int)Math.Round(y), clientWidth, clientHeight),
            zoom,
            new PointD(offsetX, offsetY));
    }
}
