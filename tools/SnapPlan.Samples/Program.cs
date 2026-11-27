using System.Globalization;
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
/// Renders the README pictures: a synthetic "cadastral plan" screenshot with SnapPlan marks, exported by the same
/// code path as Ctrl+C. Usage: dotnet run --project tools/SnapPlan.Samples [output folder] (default docs/images).
/// </summary>
internal static partial class Program
{
    public const int Width = 900;
    public const int Height = 520;

    [STAThread]
    private static void Main(string[] args)
    {
        string output = args.Length > 0 ? args[0] : Path.Combine("docs", "images");
        Directory.CreateDirectory(output);
        var background = PlanBackground();

        Save(BuildScene(sketch: false, CanvasBackground.DotGrid, fade: true), background, Path.Combine(output, "marks.png"));
        Save(BuildScene(sketch: true, CanvasBackground.LineGrid, fade: false), background, Path.Combine(output, "sketch.png"));

        // The real editor window (toolbar, style panel, chips), rendered offscreen in both themes.
        EditorSnapshot.Render(Path.Combine(output, "editor-light.png"), dark: false, background, BuildShapes(), select: s => s is LeaderShape);
        EditorSnapshot.Render(Path.Combine(output, "editor-dark.png"), dark: true, background, BuildShapes(), select: s => s is ArrowShape, sketch: true);
        Console.WriteLine($"Written to {Path.GetFullPath(output)}");
    }

    private static Scene BuildScene(bool sketch, CanvasBackground canvas, bool fade)
    {
        var scene = new Scene(Width, Height, 1.0, canvas, new FadeSettings(fade, 0.35, false), sketch);
        new UndoStack(scene).Execute(new AddShapesCommand(BuildShapes()));
        return scene;
    }

    public static Shape[] BuildShapes()
    {
        var measurer = WpfTextMeasurer.Instance;
        var red = ShapeStyle.Default(1) with { Width = 3 };
        var blue = red with { Color = Color32.FromHex("#2563EB") };
        var green = red with { Color = Color32.FromHex("#16A34A"), Width = 2, Fill = FillKind.Hatch };
        var orange = red with { Color = Color32.FromHex("#EA7A10"), Width = 2, Fill = FillKind.Solid, FillOpacity = 0.3 };

        Shape[] shapes =
        [
            // Revision cloud around the parcel in question.
            new CloudShape(Guid.NewGuid(), red, [new(240, 175), new(450, 168), new(458, 340), new(246, 346)], 20),
            // Hatched area and a faded-fill zone.
            new PolygonShape(Guid.NewGuid(), green, [new(560, 330), new(820, 322), new(828, 470), new(566, 478)]),
            new EllipseShape(Guid.NewGuid(), orange, new RectD(60, 360, 150, 100)),
            // Curved arrow pointing at the building.
            ((ArrowShape)ArrowShape.FromDrag(blue, new PointD(130, 120), new PointD(300, 228), constrain: false)
                .MoveHandle(1, new PointD(170, 230), constrain: false)),
            // Leader with a note that goes past the screenshot edge: the canvas grows with a dot grid.
            new LeaderShape(Guid.NewGuid(), red with { FontSize = 18 }, new PointD(452, 250), new PointD(780, 200),
                "Boundary shifted by 2.4 m\ncheck on site", default).Relayout(measurer),
            // A plain label.
            TextShape.Create(blue with { FontSize = 16 }, new PointD(600, 40), "Access road — 6 m", measurer),
        ];
        return shapes;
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

    /// <summary>A made-up plan: parcels, roads, buildings and parcel numbers (no real data).</summary>
    public static BitmapSource PlanBackground()
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xEC, 0xEA, 0xE3)), null, new Rect(0, 0, Width, Height));

            var roadEdge = new Pen(new SolidColorBrush(Color.FromRgb(0xD3, 0xCF, 0xC4)), 30);
            var road = new Pen(new SolidColorBrush(Color.FromRgb(0xFB, 0xFA, 0xF7)), 26);
            foreach (var pen in new[] { roadEdge, road })
            {
                dc.DrawLine(pen, new Point(-10, 140), new Point(Width + 10, 110));
                dc.DrawLine(pen, new Point(500, -10), new Point(525, Height + 10));
            }

            var parcelFill = new SolidColorBrush(Color.FromRgb(0xF7, 0xF5, 0xEF));
            var parcelLine = new Pen(new SolidColorBrush(Color.FromRgb(0x9C, 0x97, 0x8C)), 1);
            Point[][] parcels =
            [
                [new(20, 12), new(480, 10), new(484, 116), new(16, 124)],
                [new(20, 160), new(225, 158), new(230, 340), new(24, 346)],
                [new(250, 180), new(445, 174), new(452, 335), new(254, 340)],
                [new(24, 362), new(484, 352), new(490, 505), new(30, 510)],
                [new(545, 14), new(880, 10), new(884, 96), new(548, 100)],
                [new(548, 132), new(700, 128), new(706, 300), new(552, 306)],
                [new(716, 126), new(884, 122), new(886, 300), new(720, 304)],
                [new(552, 326), new(884, 318), new(888, 505), new(556, 510)],
            ];
            foreach (var p in parcels)
                dc.DrawGeometry(parcelFill, parcelLine, Polygon(p));

            var building = new SolidColorBrush(Color.FromRgb(0xDA, 0xD5, 0xC8));
            var buildingLine = new Pen(new SolidColorBrush(Color.FromRgb(0x8A, 0x85, 0x79)), 1);
            foreach (var r in new[] { new Rect(300, 210, 95, 70), new Rect(70, 30, 120, 60), new Rect(600, 170, 70, 60), new Rect(760, 160, 90, 80), new Rect(620, 30, 140, 45) })
                dc.DrawRectangle(building, buildingLine, r);

            var label = new SolidColorBrush(Color.FromRgb(0x8A, 0x85, 0x79));
            var typeface = new Typeface("Segoe UI");
            void Label(string text, double x, double y) =>
                dc.DrawText(new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 11, label, 1.0), new Point(x, y));
            Label("38:06:111401:52", 230, 70);
            Label("38:06:111401:61", 40, 240);
            Label("38:06:111401:63", 300, 300);
            Label("38:06:111401:70", 200, 440);
            Label("38:06:111401:9", 580, 60);
            Label(":118", 600, 260);
            Label("38:06:111401:120", 740, 270);
        }

        var bitmap = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var opaque = new FormatConvertedBitmap(bitmap, PixelFormats.Bgr32, null, 0);
        opaque.Freeze();
        return opaque;
    }

    private static StreamGeometry Polygon(Point[] points)
    {
        var g = new StreamGeometry();
        using (var ctx = g.Open())
        {
            ctx.BeginFigure(points[0], isFilled: true, isClosed: true);
            ctx.PolyLineTo(points[1..], isStroked: true, isSmoothJoin: false);
        }
        g.Freeze();
        return g;
    }
}
