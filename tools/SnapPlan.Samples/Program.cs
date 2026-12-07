using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SnapPlan.App.Export;
using SnapPlan.App.Rendering;
using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.Samples;

/// <summary>
/// Renders the README pictures with the same code path as Ctrl+C: the real editor over a calm made-up plan with a
/// few marks (light and dark), and a gallery of every mark and line type (exact and sketched).
/// Usage: dotnet run --project tools/SnapPlan.Samples [output folder] (default docs/images).
/// </summary>
internal static class Program
{
    public const int PlanWidth = 760;
    public const int PlanHeight = 420;
    private const int GalleryWidth = 900;
    private const int GalleryHeight = 430;

    private static readonly Color32 Blue = Color32.FromHex("#2563EB");
    private static readonly Color32 Green = Color32.FromHex("#16A34A");
    private static readonly Color32 Orange = Color32.FromHex("#EA7A10");

    [STAThread]
    private static void Main(string[] args)
    {
        string output = args.Length > 0 ? args[0] : Path.Combine("docs", "images");
        Directory.CreateDirectory(output);

        // The real editor window (toolbar, style panel, chips), rendered offscreen in both themes.
        var plan = PlanBackground();
        EditorSnapshot.Render(Path.Combine(output, "editor-light.png"), dark: false, plan, PlanShapes(), select: s => s is PolygonShape);
        EditorSnapshot.Render(Path.Combine(output, "editor-dark.png"), dark: true, plan, PlanShapes(), select: s => s is DimensionShape);

        var blank = Blank(GalleryWidth, GalleryHeight);
        Save(Gallery(sketch: false), blank, Path.Combine(output, "marks.png"));
        Save(Gallery(sketch: true), blank, Path.Combine(output, "sketch.png"));
        Console.WriteLine($"Written to {Path.GetFullPath(output)}");
    }

    /// <summary>Four marks on the plan: a cloud, a leader, a dimension and an arrow.</summary>
    public static Shape[] PlanShapes()
    {
        var measurer = WpfTextMeasurer.Instance;
        var red = ShapeStyle.Default(1) with { Width = 2.5, FontSize = 16 };
        return
        [
            new PolygonShape(Guid.NewGuid(), red with { Line = LinePattern.Cloud }, [new(300, 150), new(470, 146), new(474, 290), new(304, 294)]),
            new LeaderShape(Guid.NewGuid(), red, new PointD(474, 220), new PointD(560, 170), "Boundary shifted 2.4 m", default).Relayout(measurer),
            DimensionShape.Create(red with { Color = Blue, DimensionEnd = DimensionEnd.OpenArrow }, new PointD(40, 380), new PointD(260, 380), new PointD(150, 400),
                DimensionAxis.Horizontal, "22.0", default).Relayout(measurer),
            ((ArrowShape)ArrowShape.FromDrag(red with { Color = Blue }, new PointD(150, 60), new PointD(296, 210), constrain: false)
                .MoveHandle(1, new PointD(180, 190), constrain: false)),
        ];
    }

    /// <summary>One of each mark, then the five line types.</summary>
    private static Scene Gallery(bool sketch)
    {
        var measurer = WpfTextMeasurer.Instance;
        var red = ShapeStyle.Default(1) with { Width = 2.5, FontSize = 16 };
        var blue = red with { Color = Blue };
        Shape[] shapes =
        [
            // Row 1: arrow, leader, cloud, hatched outline.
            ((ArrowShape)ArrowShape.FromDrag(blue, new PointD(40, 140), new PointD(190, 50), constrain: false)
                .MoveHandle(1, new PointD(90, 60), constrain: false)),
            new LeaderShape(Guid.NewGuid(), red, new PointD(240, 140), new PointD(290, 70), "Note", default).Relayout(measurer),
            RectangleShape.FromDrag(red with { Line = LinePattern.Cloud }, new PointD(440, 50), new PointD(620, 140), false),
            new PolygonShape(Guid.NewGuid(), red with { Color = Green, Width = 2, Fill = FillKind.Hatch },
                [new(680, 50), new(860, 60), new(845, 140), new(690, 135)]),

            // Row 2: filled rectangle, ellipse, text, dimension.
            RectangleShape.FromThreePoints(red with { Color = Orange, Width = 2, Fill = FillKind.Solid, FillOpacity = 0.3 }, new PointD(50, 262), new PointD(170, 222), new PointD(40, 200), false),
            EllipseShape.FromDrag(blue with { Width = 2, Line = LinePattern.Cloud }, new PointD(240, 195), new PointD(390, 265), false),
            HighlighterShape.Create(ShapeStyle.Default(1) with { Color = HighlighterShape.DefaultColor, Width = 20, Halo = false }, [new PointD(450, 228), new PointD(600, 228)], 0.5),
            TextShape.Create(red with { Plate = false }, new PointD(455, 216), "Highlighted text", measurer),
            DimensionShape.Create(blue, new PointD(680, 260), new PointD(860, 260), new PointD(770, 220), DimensionAxis.Horizontal, "1200", default).Relayout(measurer),
        ];

        // Row 3: line types, as plain lines.
        var lines = Enum.GetValues<LinePattern>().Where(l => l != LinePattern.Cloud) // the cloud edge is shown on the ellipse
            .Select((line, i) => ArrowShape.FromDrag(red with { Line = line, Head = ArrowHead.None }, new PointD(40 + i * 168, 360), new PointD(180 + i * 168, 360), false))
            .ToArray();

        var scene = new Scene(GalleryWidth, GalleryHeight, 1.0, CanvasBackground.White, new FadeSettings(false, 0.35, false), sketch);
        new UndoStack(scene).Execute(new AddShapesCommand([.. shapes, .. lines]));
        return scene;
    }

    private static void Save(Scene scene, BitmapSource background, string path)
    {
        var image = SceneExporter.Render(scene, background);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var file = File.Create(path);
        encoder.Save(file);
        Console.WriteLine($"{path}: {image.PixelWidth}x{image.PixelHeight}");
    }

    private static BitmapSource Blank(int width, int height) => Render(width, height, dc =>
        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height)));

    /// <summary>A calm made-up plan: a road, three parcels, one building (no labels, no real data).</summary>
    public static BitmapSource PlanBackground() => Render(PlanWidth, PlanHeight, dc =>
    {
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xEE, 0xEC, 0xE6)), null, new Rect(0, 0, PlanWidth, PlanHeight));
        var road = new SolidColorBrush(Color.FromRgb(0xFB, 0xFA, 0xF7));
        dc.DrawRectangle(road, null, new Rect(0, 96, PlanWidth, 26));

        var parcelFill = new SolidColorBrush(Color.FromRgb(0xF8, 0xF6, 0xF1));
        var parcelLine = new Pen(new SolidColorBrush(Color.FromRgb(0xA8, 0xA3, 0x98)), 1);
        foreach (var r in new[] { new Rect(40, 140, 220, 240), new Rect(290, 140, 200, 240), new Rect(520, 140, 200, 240), new Rect(40, 16, 680, 64) })
            dc.DrawRectangle(parcelFill, parcelLine, r);

        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xDC, 0xD7, 0xCB)), new Pen(new SolidColorBrush(Color.FromRgb(0x8E, 0x89, 0x7D)), 1), new Rect(330, 190, 110, 70));
    });

    private static BitmapSource Render(int width, int height, Action<DrawingContext> draw)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
            draw(dc);
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var opaque = new FormatConvertedBitmap(bitmap, PixelFormats.Bgr32, null, 0);
        opaque.Freeze();
        return opaque;
    }
}
