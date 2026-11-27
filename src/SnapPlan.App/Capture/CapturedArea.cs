using System.Windows.Media.Imaging;
using SnapPlan.Core.Geometry;

namespace SnapPlan.App.Capture;

/// <summary>A selected screen area: its pixels (frozen Bgr32), where it was on screen, and its monitor.</summary>
internal sealed record CapturedArea(BitmapSource Image, PixelRect ScreenRect, MonitorInfo Monitor);
