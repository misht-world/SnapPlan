using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;
using SnapPlan.Core.Rendering;
using CorePath = SnapPlan.Core.Rendering.PathGeometry;
using CorePen = SnapPlan.Core.Rendering.Pen;

namespace SnapPlan.App.Rendering;

/// <summary>
/// <see cref="IRenderer"/> over a WPF <see cref="DrawingContext"/>. Pure translation of primitives:
/// no geometry is computed here (keeps a future EMF renderer cheap).
/// </summary>
internal sealed class WpfRenderer(DrawingContext dc, BitmapSource baseImage) : IRenderer
{
    public void FillRectangle(RectD rect, Color32 color) => dc.DrawRectangle(Brush(color), null, ToRect(rect));

    public void FillPath(CorePath path, Color32 color) => dc.DrawGeometry(Brush(color), null, ToGeometry(path));

    public void StrokePath(CorePath path, CorePen pen)
    {
        var wpfPen = new System.Windows.Media.Pen(Brush(pen.Color), pen.Width)
        {
            LineJoin = PenLineJoin.Round,
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };
        if (pen.Dashes is { Count: > 0 } dashes)
        {
            // WPF dash lengths are in multiples of the pen width; flat caps keep the dash lengths exact.
            wpfPen.DashStyle = new DashStyle(dashes.Select(d => d / pen.Width), 0);
            wpfPen.DashCap = PenLineCap.Flat;
            wpfPen.StartLineCap = wpfPen.EndLineCap = PenLineCap.Flat;
        }
        wpfPen.Freeze();
        dc.DrawGeometry(null, wpfPen, ToGeometry(path));
    }

    public void DrawBaseImage(RectD destination, bool grayscale, double rotationDegrees)
    {
        var image = grayscale ? Grayscale(baseImage) : baseImage;
        if (rotationDegrees == 0)
        {
            dc.DrawImage(image, ToRect(destination));
            return;
        }
        var c = destination.Center;
        dc.PushTransform(new RotateTransform(rotationDegrees, c.X, c.Y));
        dc.DrawImage(image, ToRect(destination));
        dc.Pop();
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<BitmapSource, BitmapSource> GrayCache = new();

    /// <summary>Gray version of a screenshot, converted once and kept as long as the screenshot lives.</summary>
    private static BitmapSource Grayscale(BitmapSource source) => GrayCache.GetValue(source, s =>
    {
        var gray = new FormatConvertedBitmap(s, PixelFormats.Gray8, null, 0);
        gray.Freeze();
        return gray;
    });

    /// <summary>Text, with its halo built here from the glyph outlines (the agreed exception, CLAUDE.md).</summary>
    public void DrawText(string text, PointD origin, string fontFamily, double fontSize, Color32 color, Color32? haloColor, double haloWidth, TextAlign align, double width)
    {
        var formatted = WpfTextMeasurer.Format(text, fontFamily, fontSize, Brush(color));
        if (align != TextAlign.Left && width > 0)
        {
            // Lines aligned inside the measured block (a little wider so rounding never wraps a line).
            formatted.MaxTextWidth = width + 1;
            formatted.TextAlignment = align == TextAlign.Center ? TextAlignment.Center : TextAlignment.Right;
            if (align == TextAlign.Right)
                origin = new PointD(origin.X - 1, origin.Y);
            else
                origin = new PointD(origin.X - 0.5, origin.Y);
        }
        var at = new Point(origin.X, origin.Y);
        if (haloColor is { } halo && haloWidth > 0)
        {
            var pen = new System.Windows.Media.Pen(Brush(halo), 2 * haloWidth) { LineJoin = PenLineJoin.Round };
            pen.Freeze();
            dc.DrawGeometry(null, pen, formatted.BuildGeometry(at));
        }
        dc.DrawText(formatted, at);
    }

    public void PushClip(RectD rect) => dc.PushClip(new RectangleGeometry(ToRect(rect)));

    public void PopClip() => dc.Pop();

    public static Color ToColor(Color32 c) => Color.FromArgb(c.A, c.R, c.G, c.B);

    private static SolidColorBrush Brush(Color32 c)
    {
        var brush = new SolidColorBrush(ToColor(c));
        brush.Freeze();
        return brush;
    }

    private static Rect ToRect(RectD r) => new(r.X, r.Y, r.Width, r.Height);

    private static Point ToPoint(PointD p) => new(p.X, p.Y);

    private static StreamGeometry ToGeometry(CorePath path)
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            foreach (var figure in path.Figures)
            {
                ctx.BeginFigure(ToPoint(figure.Start), isFilled: true, isClosed: figure.Closed);
                foreach (var segment in figure.Segments)
                {
                    switch (segment)
                    {
                        case SnapPlan.Core.Rendering.LineSegment l:
                            ctx.LineTo(ToPoint(l.To), isStroked: true, isSmoothJoin: true);
                            break;
                        case CubicBezierSegment c:
                            ctx.BezierTo(ToPoint(c.Control1), ToPoint(c.Control2), ToPoint(c.To), true, true);
                            break;
                        case SnapPlan.Core.Rendering.ArcSegment a:
                            ctx.ArcTo(ToPoint(a.To), new Size(a.RadiusX, a.RadiusY), a.RotationDegrees, a.LargeArc,
                                a.Clockwise ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, true);
                            break;
                        default:
                            throw new NotSupportedException(segment.GetType().Name);
                    }
                }
            }
        }
        geometry.Freeze();
        return geometry;
    }
}
