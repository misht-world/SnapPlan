using System.Globalization;
using System.Windows;
using System.Windows.Media;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Selection;

namespace SnapPlan.App.Overlay;

/// <summary>Draws the dimming outside the selection, the frame, its handles and the size label.</summary>
internal sealed class SelectionLayer : FrameworkElement
{
    public const double HandleSize = 7;        // DIP
    private const double LabelMargin = 4;      // DIP

    private static readonly Brush DimBrush = Freeze(new SolidColorBrush(Color.FromArgb(128, 0, 0, 0)));
    private static readonly Brush LabelBackground = Freeze(new SolidColorBrush(Color.FromArgb(200, 32, 32, 32)));
    private static readonly Pen FramePen = Freeze(new Pen(Brushes.White, 1));
    private static readonly Pen FrameShadowPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(160, 0, 0, 0)), 1));
    private static readonly Pen HandlePen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(40, 40, 40)), 1));
    private static readonly Typeface LabelFont = new("Segoe UI");

    private SelectionEditor? _editor;
    private double _scale = 1;

    public SelectionLayer()
    {
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
        IsHitTestVisible = false;
    }

    public void Bind(SelectionEditor editor, double scale)
    {
        _editor = editor;
        _scale = scale;
        InvalidateVisual();
    }

    /// <summary>Selection in DIPs of this layer, or null.</summary>
    public Rect? SelectionDip => _editor?.Selection is { } s ? ToDip(s) : null;

    protected override void OnRender(DrawingContext dc)
    {
        var full = new Rect(0, 0, ActualWidth, ActualHeight);
        if (SelectionDip is not { } r)
        {
            dc.DrawRectangle(DimBrush, null, full);
            return;
        }

        var dim = new GeometryGroup { FillRule = FillRule.EvenOdd };
        dim.Children.Add(new RectangleGeometry(full));
        dim.Children.Add(new RectangleGeometry(r));
        dc.DrawGeometry(DimBrush, null, dim);

        // Dark outline outside, white frame on the selection edge: readable on any background.
        var outer = r;
        outer.Inflate(1, 1);
        dc.DrawRectangle(null, FrameShadowPen, outer);
        dc.DrawRectangle(null, FramePen, r);

        foreach (var p in HandleCenters(r))
        {
            dc.DrawRectangle(Brushes.White, HandlePen,
                new Rect(p.X - HandleSize / 2, p.Y - HandleSize / 2, HandleSize, HandleSize));
        }

        DrawSizeLabel(dc, r, _editor!.Selection!.Value);
    }

    private void DrawSizeLabel(DrawingContext dc, Rect r, PixelRect px)
    {
        var text = new FormattedText(
            $"{px.Width} × {px.Height}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            LabelFont, 12, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);

        double w = text.Width + 2 * LabelMargin, h = text.Height + LabelMargin;
        double x = Math.Clamp(r.Left, 0, Math.Max(0, ActualWidth - w));
        // Above the frame when there is room, otherwise just inside it.
        double y = r.Top - h - HandleSize >= 0 ? r.Top - h - HandleSize : r.Top + HandleSize;
        var box = new Rect(x, y, w, h);
        dc.DrawRoundedRectangle(LabelBackground, null, box, 3, 3);
        dc.DrawText(text, new Point(x + LabelMargin, y + LabelMargin / 2));
    }

    private static IEnumerable<Point> HandleCenters(Rect r)
    {
        double cx = r.Left + r.Width / 2, cy = r.Top + r.Height / 2;
        yield return r.TopLeft;
        yield return new Point(cx, r.Top);
        yield return r.TopRight;
        yield return new Point(r.Right, cy);
        yield return r.BottomRight;
        yield return new Point(cx, r.Bottom);
        yield return r.BottomLeft;
        yield return new Point(r.Left, cy);
    }

    private Rect ToDip(PixelRect r) => new(r.X / _scale, r.Y / _scale, r.Width / _scale, r.Height / _scale);

    private static T Freeze<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }
}
