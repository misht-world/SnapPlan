using System.Windows.Media;

namespace SnapPlan.App.Editor;

/// <summary>Stroke icons from the design mock-ups (24×24 path data, SVG syntax).</summary>
internal static class Icons
{
    public const string Select = "M6 3.5l11.5 8.2-5.2 1.1 2.9 5.6-2.3 1.2-2.9-5.6-4 3.3z";
    public const string Arrow = "M4.5 19C6 11 11 6.5 19 6M14.5 3.6 19.3 6l-3.4 4.1";
    public const string Leader = "M4 18.4a1.6 1.6 0 1 0 0 3.2a1.6 1.6 0 1 0 0-3.2M5.3 18.7 12 11h8M12 7h8";
    public const string Fill = "M4 8 11 4l9 4-3.5 6 3.5 6H5l2.5-6z";
    public const string Text = "M5 6.5V5h14v1.5M12 5v14M9.5 19h5";
    public const string Rectangle = "M4 6.5h16v11H4z";
    public const string Ellipse = "M3.5 12a8.5 6 0 1 0 17 0a8.5 6 0 1 0-17 0";
    public const string Halo = "M12 4.5a7.5 7.5 0 1 0 0 15a7.5 7.5 0 1 0 0-15M12 8.5a3.5 3.5 0 1 0 0 7a3.5 3.5 0 1 0 0-7";
    public const string Sketch = "M3.5 9.5c2.5-3 4.5 2.5 7 0s4.5-3 7 0 2.5 1.5 3 1M3.5 15c2.5-3 4.5 2.5 7 0s4.5-3 7 0 2.5 1.5 3 1";
    public const string Fade = "M4 4h16v16H4zM4 14l10-10M4 20 20 4M10 20l10-10";
    public const string Undo = "M9 6 5 10l4 4M5 10h9.5a4.5 4.5 0 0 1 0 9H12";
    public const string Rotate = "M19 12a7 7 0 1 1-2.05-4.95M19 3.5V8h-4.5";
    public const string RotateLeft = "M5 12a7 7 0 1 0 2.05-4.95M5 3.5V8h4.5";
    public const string Redo = "M15 6l4 4-4 4M19 10H9.5a4.5 4.5 0 0 0 0 9H12";
    public const string Copy = "M8 8h11v12H8zM5 16V4h11";
    public const string HeadFilled = "M3 12h11M13 7l7 5-7 5z";
    public const string HeadOpen = "M3 12h16M14 7l6 5-6 5";
    public const string HeadNone = "M3 12h18";
    public const string BothEnds = "M9 7 4 12l5 5M15 7l5 5-5 5M4 12h16";
    public const string Dashed = "M3 12h4M10 12h4M17 12h4";
    public const string LineSolid = "M3 12h18";
    public const string LineDotted = "M3.5 12a1 1 0 1 0 2 0a1 1 0 1 0-2 0M8.5 12a1 1 0 1 0 2 0a1 1 0 1 0-2 0M13.5 12a1 1 0 1 0 2 0a1 1 0 1 0-2 0M18.5 12a1 1 0 1 0 2 0a1 1 0 1 0-2 0";
    public const string LineDashArrows = "M2 12h7M7 10l2 2-2 2M13 12h7M18 10l2 2-2 2";
    public const string LineChevrons = "M4 9l3 3-3 3M10 9l3 3-3 3M16 9l3 3-3 3";
    public const string LineCloud = "M3 14a3 3 0 0 1 6 0a3 3 0 0 1 6 0a3 3 0 0 1 6 0";
    public const string Highlighter = "M14.5 4.5l5 5-8 8h-5v-5zM4 20.5h9";
    public const string LeaderDot = "M3.5 12a2.5 2.5 0 1 0 5 0a2.5 2.5 0 1 0-5 0M8.5 12H20";
    public const string LeaderArrow = "M3 12l7-4v8zM10 12h10";
    public const string Dimension = "M4 6v12M20 6v12M3 15.5h5.5M15.5 15.5H21M2.5 17.5l3-4M18.5 17.5l3-4M10.5 15.5h3";
    public const string DimTick = "M4 12h16M3 14.5l3-5M18 14.5l3-5";
    public const string DimArrow = "M3 12l5-3v6zM21 12l-5-3v6zM8 12h8";
    public const string DimOpenArrow = "M7 8l-4 4 4 4M17 8l4 4-4 4M3 12h18";
    public const string DimDot = "M3 12a2 2 0 1 0 4 0a2 2 0 1 0-4 0M17 12a2 2 0 1 0 4 0a2 2 0 1 0-4 0M7 12h10";
    public const string Save = "M5 4h11l3 3v13H5zM8 4v5h7V4M8 20v-6h8v6";
    public const string FillSolid = "M4 4h16v16H4zM8 8h8v8H8zM10 10h4v4h-4z";
    public const string FillHatch = "M4 4h16v16H4zM4 14l10-10M4 20 20 4M10 20l10-10";
    public const string Plate = "M3 6h18v12H3zM7 10h10M7 14h6";
    public const string AlignLeft = "M4 6h16M4 10h10M4 14h16M4 18h10";
    public const string AlignCenter = "M4 6h16M7 10h10M4 14h16M7 18h10";
    public const string AlignRight = "M4 6h16M10 10h10M4 14h16M10 18h10";
    public const string Plus = "M12 5v14M5 12h14";
    public const string Delete = "M5 7h14M10 7V5h4v2M7 7l1 12h8l1-12";

    public static Geometry Parse(string data)
    {
        var g = Geometry.Parse(data);
        g.Freeze();
        return g;
    }
}
