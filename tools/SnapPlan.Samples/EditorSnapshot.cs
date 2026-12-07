using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SnapPlan.App.Capture;
using SnapPlan.App.Editor;
using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;
using SnapPlan.Core.Settings;

namespace SnapPlan.Samples;

/// <summary>
/// Builds a real <see cref="EditorWindow"/> (never shown) and renders its content: the actual floating toolbar,
/// style panel and corner chips in the Fluent theme, framed with a drawn title bar. No screen capture, no input.
/// </summary>
internal static class EditorSnapshot
{
    private const double TitleBar = 32;
    private static Application? _app;

    public static void Render(string path, bool dark, BitmapSource background, Shape[] shapes, Func<Shape, bool> select, bool sketch = false)
    {
#pragma warning disable WPF0001 // ThemeMode (Fluent) is marked experimental
        if (_app is null)
        {
            _app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        }
        _app.ThemeMode = dark ? ThemeMode.Dark : ThemeMode.Light;
#pragma warning restore WPF0001

        var monitor = new MonitorInfo(IntPtr.Zero, new PixelRect(0, 0, 1920, 1080), new PixelRect(0, 0, 1920, 1040), 1.0, IsPrimary: true);
        var area = new CapturedArea(background, new PixelRect(400, 200, background.PixelWidth, background.PixelHeight), monitor);
        var preferences = EditorPreferences.Default with { Background = CanvasBackground.DotGrid, Sketch = sketch };
        var window = new EditorWindow(area, preferences, _ => { }, (_, _) => { });

        var view = Field<ViewTransform>(window, "_view");
        var session = Field<EditorSession>(window, "_session");
        var canvas = Field<CanvasView>(window, "_canvas");
        canvas.Pasteboard = new SolidColorBrush(dark ? Color.FromRgb(0x1B, 0x1B, 0x1B) : Color.FromRgb(0xE4, 0xE4, 0xE4));

        session.Execute(new AddShapesCommand(shapes));
        // Faded screenshot (the "Fade" button), so the marks stand out in the README pictures.
        session.Execute(new SetFadeCommand(new FadeSettings(Enabled: true, Intensity: 0.55, Grayscale: false)));
        var selected = shapes.First(select);

        // Room for the leader note that goes past the screenshot, as the window would have grown.
        var canvasBounds = session.Scene.CanvasBounds();
        double width = canvasBounds.Width + 48.0;
        double height = canvasBounds.Height + 56.0 + 48 + 40;
        view.DpiScale = 1;
        view.Set(1, new Point(24, 56 + 40));

        var root = (FrameworkElement)window.Content;
        window.Content = null;
        var size = new Size(width, height);
        root.Measure(size);
        root.Arrange(new Rect(size));
        root.UpdateLayout();
        session.Select([selected.Id]);   // shows the style panel next to the selection
        root.UpdateLayout();
        root.Measure(size);
        root.Arrange(new Rect(size));
        root.UpdateLayout();

        var frame = new DrawingVisual();
        using (var dc = frame.RenderOpen())
        {
            var chrome = new SolidColorBrush(dark ? Color.FromRgb(0x20, 0x20, 0x20) : Color.FromRgb(0xF3, 0xF3, 0xF3));
            var text = new SolidColorBrush(dark ? Colors.White : Color.FromRgb(0x1B, 0x1B, 0x1B));
            dc.DrawRectangle(chrome, null, new Rect(0, 0, width, TitleBar));
            var icon = BitmapFrame.Create(new Uri("pack://application:,,,/SnapPlan;component/Assets/app.ico"));
            dc.DrawImage(icon, new Rect(12, 8, 16, 16));
            dc.DrawText(new FormattedText(SnapPlan.App.Strings.EditorTitle(canvasBounds.Width, canvasBounds.Height),
                System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12, text, 1.0), new Point(38, 8));
            var glyph = new Pen(text, 1);
            double x = width - 46 * 3;
            dc.DrawLine(glyph, new Point(x + 18, 16), new Point(x + 28, 16));
            dc.DrawRectangle(null, glyph, new Rect(x + 46 + 18, 11, 10, 10));
            dc.DrawLine(glyph, new Point(x + 92 + 18, 11), new Point(x + 92 + 28, 21));
            dc.DrawLine(glyph, new Point(x + 92 + 28, 11), new Point(x + 92 + 18, 21));
            dc.PushTransform(new TranslateTransform(0, TitleBar));
            dc.DrawRectangle(new VisualBrush(root) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, width, height));
            dc.Pop();
            dc.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(80, 128, 128, 128)), 1), new Rect(0.5, 0.5, width - 1, height + TitleBar - 1));
        }

        var bitmap = new RenderTargetBitmap((int)width, (int)(height + TitleBar), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(frame);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
        Console.WriteLine($"{path}: {bitmap.PixelWidth}x{bitmap.PixelHeight}");
        window.CloseWithoutAsking(); // never asks "close without copying?" (an invisible modal would hang the tool)
    }

    private static T Field<T>(object owner, string name) =>
        (T)(owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(owner)
            ?? throw new MissingFieldException(owner.GetType().Name, name));
}
