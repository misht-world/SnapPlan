using System.Windows;
using System.Windows.Media;
using SnapPlan.Core.Geometry;

namespace SnapPlan.App.Editor;

/// <summary>
/// Maps scene pixels to view DIPs. <see cref="Zoom"/> is image pixels → device pixels, so 100 % shows
/// one screenshot pixel per screen pixel on any monitor (SPEC §2 п. 5).
/// </summary>
internal sealed class ViewTransform
{
    public const double MinZoom = 0.1;
    public const double MaxZoom = 8;

    private static readonly double[] Steps = [0.1, 0.25, 0.33, 0.5, 0.67, 0.75, 1, 1.5, 2, 3, 4, 6, 8];

    public double Zoom { get; private set; } = 1;

    /// <summary>Device pixels per DIP of the window's current monitor.</summary>
    public double DpiScale { get; set; } = 1;

    /// <summary>Position of the scene origin (screenshot top-left) in view DIPs.</summary>
    public Point Offset { get; private set; }

    /// <summary>View DIPs per scene pixel.</summary>
    public double Scale => Zoom / DpiScale;

    public Matrix Matrix => new(Scale, 0, 0, Scale, Offset.X, Offset.Y);

    public event Action? Changed;

    public Point ToView(PointD p) => new(Offset.X + p.X * Scale, Offset.Y + p.Y * Scale);

    public Rect ToView(RectD r) => new(ToView(r.TopLeft), ToView(r.BottomRight));

    public PointD ToScene(Point v) => new((v.X - Offset.X) / Scale, (v.Y - Offset.Y) / Scale);

    /// <summary>Scene pixels covered by one view DIP (for hit tolerances given in DIP).</summary>
    public double SceneUnitsPerDip => 1 / Scale;

    public void Set(double zoom, Point offset)
    {
        Zoom = Math.Clamp(zoom, MinZoom, MaxZoom);
        Offset = Snap(offset);
        Changed?.Invoke();
    }

    public void Pan(Vector delta) => Set(Zoom, Offset + delta);

    /// <summary>Zooms keeping the scene point under <paramref name="anchor"/> (view DIPs) in place.</summary>
    public void ZoomAt(double zoom, Point anchor)
    {
        var scenePoint = ToScene(anchor);
        double newZoom = Math.Clamp(zoom, MinZoom, MaxZoom);
        double newScale = newZoom / DpiScale;
        Set(newZoom, new Point(anchor.X - scenePoint.X * newScale, anchor.Y - scenePoint.Y * newScale));
    }

    public double NextStep(int direction)
    {
        const double eps = 1e-6;
        return direction > 0
            ? Steps.FirstOrDefault(s => s > Zoom + eps, MaxZoom)
            : Steps.LastOrDefault(s => s < Zoom - eps, MinZoom);
    }

    /// <summary>Keeps the origin on whole device pixels so 100 % stays pixel-exact.</summary>
    private Point Snap(Point p) => new(Math.Round(p.X * DpiScale) / DpiScale, Math.Round(p.Y * DpiScale) / DpiScale);
}
