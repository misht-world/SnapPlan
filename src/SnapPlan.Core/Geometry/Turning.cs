namespace SnapPlan.Core.Geometry;

/// <summary>Rotation helpers (screen coordinates, y down: a positive angle turns clockwise on screen).</summary>
public static class Turning
{
    public static PointD Rotate(PointD v, double radians)
    {
        double cos = Math.Cos(radians), sin = Math.Sin(radians);
        return new PointD(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
    }

    public static PointD RotateAbout(PointD p, PointD center, double radians) => Rotate(p - center, radians) + center;

    public static double ToRadians(double degrees) => degrees * Math.PI / 180;

    /// <summary>Corners TL, TR, BR, BL of <paramref name="box"/> turned by <paramref name="radians"/> about its centre.</summary>
    public static PointD[] Corners(RectD box, double radians)
    {
        var c = box.Center;
        PointD[] corners = [box.TopLeft, box.TopRight, box.BottomRight, box.BottomLeft];
        return radians == 0 ? corners : corners.Select(p => RotateAbout(p, c, radians)).ToArray();
    }

    /// <summary>
    /// A turned box after dragging one of its 8 handles (<see cref="Model.BoxHandles"/> order) to <paramref name="to"/>:
    /// the handle moves in the box's own frame, so the box keeps its angle. Returns the new unturned box.
    /// </summary>
    public static RectD MoveHandle(RectD box, double radians, int index, PointD to, bool constrain)
    {
        if (radians == 0)
            return Model.BoxHandles.Move(box, index, to, constrain);
        var c = box.Center;
        var local = Model.BoxHandles.Move(box, index, RotateAbout(to, c, -radians), constrain);
        // The box moved in its turned frame: its centre on screen is the turned local centre.
        var center = RotateAbout(local.Center, c, radians);
        return new RectD(center.X - local.Width / 2, center.Y - local.Height / 2, local.Width, local.Height);
    }

    /// <summary>
    /// The largest axis-aligned rectangle (width, height) that fits inside a <paramref name="width"/>×<paramref name="height"/>
    /// rectangle turned by <paramref name="radians"/> — the "crop edges" canvas of a rotated screenshot.
    /// </summary>
    public static SizeD InscribedSize(double width, double height, double radians)
    {
        if (width <= 0 || height <= 0)
            return new SizeD(0, 0);
        bool wide = width >= height;
        double longSide = wide ? width : height, shortSide = wide ? height : width;
        double sin = Math.Abs(Math.Sin(radians)), cos = Math.Abs(Math.Cos(radians));
        if (sin < 1e-12)
            return new SizeD(width, height);
        if (cos < 1e-12)
            return new SizeD(height, width);
        if (shortSide <= 2 * sin * cos * longSide || Math.Abs(sin - cos) < 1e-10)
        {
            // Half-constrained: two corners of the rectangle touch the long sides.
            double x = 0.5 * shortSide;
            return wide ? new SizeD(x / sin, x / cos) : new SizeD(x / cos, x / sin);
        }
        double cos2 = cos * cos - sin * sin;
        return new SizeD((width * cos - height * sin) / cos2, (height * cos - width * sin) / cos2);
    }
}
