using System.Globalization;
using System.Windows;
using System.Windows.Media;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Selection;

namespace SnapPlan.App.Overlay;

/// <summary>
/// Draws the dimming outside the selection, the frame and the size label, and a full-screen crosshair at the
/// pointer (light line with a dark outline, visible on any background; the system cursor is hidden), with the
/// pointer's pixel coordinates next to it until a frame is being drawn.
/// </summary>
internal sealed class SelectionLayer : FrameworkElement
{
    private const double LabelGap = 6;         // DIP
    private const double LabelMargin = 4;      // DIP

    private static readonly Brush DimBrush = Freeze(new SolidColorBrush(Color.FromArgb(128, 0, 0, 0)));
    private static readonly Brush LabelBackground = Freeze(new SolidColorBrush(Color.FromArgb(200, 32, 32, 32)));
    private static readonly Pen FramePen = Freeze(new Pen(Brushes.White, 1));
    private static readonly Pen FrameShadowPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(160, 0, 0, 0)), 1));
    private static readonly Pen CrossPen = Freeze(new Pen(Brushes.White, 1));
    private static readonly Pen CrossShadowPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)), 3));
    private static readonly Typeface LabelFont = new("Segoe UI");
    private const double CoordinatesOffset = 14; // DIP from the pointer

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

    /// <summary>Pointer position in DIPs of this layer, or null when the pointer is elsewhere.</summary>
    public Point? Pointer
    {
        get => _pointer;
        set
        {
            if (_pointer == value)
                return;
            _pointer = value;
            InvalidateVisual();
        }
    }

    private Point? _pointer;

    /// <summary>Selection in DIPs of this layer, or null.</summary>
    public Rect? SelectionDip => _editor?.Selection is { } s ? ToDip(s) : null;

    protected override void OnRender(DrawingContext dc)
    {
        var full = new Rect(0, 0, ActualWidth, ActualHeight);
        if (SelectionDip is not { } r)
        {
            dc.DrawRectangle(DimBrush, null, full);
            DrawCrosshair(dc, withCoordinates: true);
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

        DrawSizeLabel(dc, r, _editor!.Selection!.Value);
        DrawCrosshair(dc, withCoordinates: false);
    }

    private void DrawCrosshair(DrawingContext dc, bool withCoordinates)
    {
        if (_pointer is not { } p)
            return;
        // On the centre of the pointer's physical pixel, so the 1-px line sits exactly on it.
        double x = (Math.Floor(p.X * _scale) + 0.5) / _scale, y = (Math.Floor(p.Y * _scale) + 0.5) / _scale;
        var h0 = new Point(0, y);
        var h1 = new Point(ActualWidth, y);
        var v0 = new Point(x, 0);
        var v1 = new Point(x, ActualHeight);
        dc.DrawLine(CrossShadowPen, h0, h1);
        dc.DrawLine(CrossShadowPen, v0, v1);
        dc.DrawLine(CrossPen, h0, h1);
        dc.DrawLine(CrossPen, v0, v1);

        if (!withCoordinates)
            return;
        var text = new FormattedText(
            $"{Math.Floor(p.X * _scale)}, {Math.Floor(p.Y * _scale)}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            LabelFont, 12, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        double w = text.Width + 2 * LabelMargin, hgt = text.Height + LabelMargin;
        // Below-right of the pointer; flipped to the other side near the screen edges.
        double lx = x + CoordinatesOffset + w <= ActualWidth ? x + CoordinatesOffset : x - CoordinatesOffset - w;
        double ly = y + CoordinatesOffset + hgt <= ActualHeight ? y + CoordinatesOffset : y - CoordinatesOffset - hgt;
        dc.DrawRoundedRectangle(LabelBackground, null, new Rect(lx, ly, w, hgt), 3, 3);
        dc.DrawText(text, new Point(lx + LabelMargin, ly + LabelMargin / 2));
    }

    private void DrawSizeLabel(DrawingContext dc, Rect r, PixelRect px)
    {
        var text = new FormattedText(
            $"{px.Width} × {px.Height}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            LabelFont, 12, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);

        double w = text.Width + 2 * LabelMargin, h = text.Height + LabelMargin;
        double x = Math.Clamp(r.Left, 0, Math.Max(0, ActualWidth - w));
        // Above the frame when there is room, otherwise just inside it.
        double y = r.Top - h - LabelGap >= 0 ? r.Top - h - LabelGap : r.Top + LabelGap;
        var box = new Rect(x, y, w, h);
        dc.DrawRoundedRectangle(LabelBackground, null, box, 3, 3);
        dc.DrawText(text, new Point(x + LabelMargin, y + LabelMargin / 2));
    }

    private Rect ToDip(PixelRect r) => new(r.X / _scale, r.Y / _scale, r.Width / _scale, r.Height / _scale);

    private static T Freeze<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }
}
