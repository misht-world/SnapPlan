using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using SnapPlan.App.Capture;
using SnapPlan.App.Editor.Tools;
using SnapPlan.App.Export;
using SnapPlan.App.Infrastructure;
using SnapPlan.App.Rendering;
using SnapPlan.Core.Commands;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Layout;
using SnapPlan.Core.Model;
using SnapPlan.Core.Rendering;
using WpfPath = System.Windows.Shapes.Path;

namespace SnapPlan.App.Editor;

/// <summary>
/// Editor window for one capture (SPEC §2 п. 5, §4в): opens over the selected area, floating toolbar on top,
/// zoom and canvas-background chips in the corners. Tools live in <see cref="ITool"/> classes.
/// </summary>
internal sealed class EditorWindow : Window
{
    private static readonly Color Accent = Color.FromRgb(0xC4, 0x29, 0x1D);

    private readonly CapturedArea _area;
    private readonly EditorPlacement _placement;
    private readonly EditorSession _session;
    private readonly ViewTransform _view = new();
    private readonly CanvasView _canvas;
    private readonly Dictionary<Key, ITool> _tools;
    private readonly Dictionary<ITool, ToggleButton> _toolButtons = [];
    private readonly Dictionary<CanvasBackground, ToggleButton> _backgroundButtons = [];
    private readonly Rectangle _flash = new() { Fill = Brushes.White, Opacity = 0, IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private readonly TextBlock _zoomLabel = new() { MinWidth = 44, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly Action<CanvasBackground> _rememberBackground;
    private readonly Action<ExportedImage, IntPtr> _copy;
    private bool _closingConfirmed;
    private bool _copying;

    public EditorWindow(CapturedArea area, CanvasBackground background, Action<CanvasBackground> rememberBackground, Action<ExportedImage, IntPtr> copy)
    {
        _area = area;
        _rememberBackground = rememberBackground;
        _copy = copy;
        _placement = EditorLayout.Place(area.ScreenRect, area.Monitor.WorkArea, area.Monitor.DpiScale);

        var scene = new Scene(area.Image.PixelWidth, area.Image.PixelHeight, area.Monitor.DpiScale, background);
        _session = new EditorSession(scene, area.Image);
        _canvas = new CanvasView(_session, _view) { Pasteboard = new SolidColorBrush(SystemTheme.IsDark ? Color.FromRgb(0x1B, 0x1B, 0x1B) : Color.FromRgb(0xE4, 0xE4, 0xE4)) };

        var select = new SelectTool(_session, _view);
        var rectangle = new RectangleTool(_session, _view);
        _tools = new() { [Key.V] = select, [Key.R] = rectangle };

        WindowStartupLocation = WindowStartupLocation.Manual;
        UseLayoutRounding = true;
        Title = Strings.EditorTitle(scene.ImageWidth, scene.ImageHeight);
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/app.ico"));

        var root = new Grid();
        root.Children.Add(_canvas);
        root.Children.Add(new Canvas { IsHitTestVisible = false, Children = { _flash } });
        root.Children.Add(BuildToolbar(select, rectangle));
        root.Children.Add(BuildZoomChip());
        root.Children.Add(BuildBackgroundChip());
        Content = root;

        _view.Changed += () => _zoomLabel.Text = $"{Math.Round(_view.Zoom * 100)}%";
        scene.Changed += UpdateTitleAndBackground;
        _session.Invalidated += ScheduleGrow;
        _canvas.CanAutoPan = CanAutoPan;
        SetTool(select);
        UpdateTitleAndBackground();
    }

    public bool HasMarks => _session.HasMarks;

    /// <summary>Closes without asking (tray Exit after the user already confirmed).</summary>
    public void CloseWithoutAsking()
    {
        _closingConfirmed = true;
        Close();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        WindowHelpers.ApplyRenderMode(hwnd);
        PlaceWindow(hwnd);

        double dpi = _area.Monitor.DpiScale;
        _view.DpiScale = dpi;
        _view.Set(_placement.Zoom, new Point(_placement.ImageOffset.X / dpi, _placement.ImageOffset.Y / dpi));
    }

    // ---------- Auto-grow (SPEC §4в) ----------

    private bool _growScheduled;
    private PixelRect? _lastCanvas;

    /// <summary>Coalesces many invalidations (one per mouse move) into one check per frame.</summary>
    private void ScheduleGrow()
    {
        if (_growScheduled || !IsLoaded)
            return;
        _growScheduled = true;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Render, GrowToFitCanvas);
    }

    /// <summary>
    /// When marks go past the visible area, stretches the window toward them, within the monitor's work area.
    /// The content stays where it is on screen (growing left/up shifts the view by the same amount).
    /// </summary>
    private void GrowToFitCanvas()
    {
        _growScheduled = false;
        if (WindowState != WindowState.Normal || _canvas.ActualWidth <= 0)
            return;

        // Grow only toward sides where the canvas itself grew: panning or zooming the view never resizes the window.
        var current = _canvas.CurrentCanvas;
        var previous = _lastCanvas ?? current;
        _lastCanvas = current;
        bool grewLeft = current.Left < previous.Left, grewRight = current.Right > previous.Right;
        bool grewTop = current.Top < previous.Top, grewBottom = current.Bottom > previous.Bottom;
        if (!(grewLeft || grewRight || grewTop || grewBottom))
            return;

        var canvas = _view.ToView(RectD.FromPixels(current));
        double needLeft = grewLeft ? Math.Max(0, EditorLayout.SideMargin - canvas.Left) : 0;
        double needRight = grewRight ? Math.Max(0, canvas.Right + EditorLayout.SideMargin - _canvas.ActualWidth) : 0;
        double needTop = grewTop ? Math.Max(0, EditorLayout.TopMargin - canvas.Top) : 0;
        double needBottom = grewBottom ? Math.Max(0, canvas.Bottom + EditorLayout.BottomMargin - _canvas.ActualHeight) : 0;
        if (needLeft + needRight + needTop + needBottom < 0.5)
            return;

        var hwnd = new WindowInteropHelper(this).Handle;
        if (!NativeMethods.GetWindowRect(hwnd, out var r))
            return;
        var work = WorkAreaOf(hwnd);
        double dpi = _view.DpiScale;
        int left = Math.Max(work.Left, r.Left - (int)Math.Ceiling(needLeft * dpi));
        int top = Math.Max(work.Top, r.Top - (int)Math.Ceiling(needTop * dpi));
        int right = Math.Min(work.Right, r.Right + (int)Math.Ceiling(needRight * dpi));
        int bottom = Math.Min(work.Bottom, r.Bottom + (int)Math.Ceiling(needBottom * dpi));
        if (left == r.Left && top == r.Top && right == r.Right && bottom == r.Bottom)
            return; // Already at the screen edge: auto-pan takes over.

        NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, left, top, right - left, bottom - top,
            NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
        int movedLeft = r.Left - left, movedTop = r.Top - top;
        if (movedLeft != 0 || movedTop != 0)
            _view.Set(_view.Zoom, _view.Offset + new Vector(movedLeft / dpi, movedTop / dpi));
    }

    /// <summary>Auto-pan only once the window cannot grow toward <paramref name="direction"/> any more.</summary>
    private bool CanAutoPan(Vector direction)
    {
        if (WindowState != WindowState.Normal)
            return true;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (!NativeMethods.GetWindowRect(hwnd, out var r))
            return true;
        var work = WorkAreaOf(hwnd);
        const int slack = 12; // invisible resize borders
        return (direction.X < 0 && r.Left <= work.Left + slack)
            || (direction.X > 0 && r.Right >= work.Right - slack)
            || (direction.Y < 0 && r.Top <= work.Top + slack)
            || (direction.Y > 0 && r.Bottom >= work.Bottom - slack);
    }

    private static PixelRect WorkAreaOf(IntPtr hwnd)
    {
        var monitor = NativeMethods.MonitorFromWindow(hwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
        var info = new NativeMethods.MONITORINFO { cbSize = Marshal.SizeOf<NativeMethods.MONITORINFO>() };
        NativeMethods.GetMonitorInfo(monitor, ref info);
        var w = info.rcWork;
        return new PixelRect(w.Left, w.Top, w.Right - w.Left, w.Bottom - w.Top);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        // Keep the screenshot pixel-exact on the new monitor: same zoom, new device scale.
        _view.DpiScale = newDpi.DpiScaleX;
        _view.Set(_view.Zoom, _view.Offset);
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        Activate();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (_copying)
        {
            e.Handled = true;
            return;
        }

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var mods = Keyboard.Modifiers;
        bool ctrl = mods.HasFlag(ModifierKeys.Control);
        bool shift = mods.HasFlag(ModifierKeys.Shift);
        e.Handled = true;

        switch (key)
        {
            case Key.Space:
                _canvas.SpacePan = true;
                break;
            case Key.Escape:
                if (_canvas.Tool?.Cancel() == true)
                    break;
                if (_session.Selection.Count > 0)
                    _session.ClearSelection();
                else
                    Close();
                break;
            case Key.Enter:
            case Key.C when ctrl:
                Copy();
                break;
            case Key.Z when ctrl && shift:
            case Key.Y when ctrl:
                _session.History.Redo();
                break;
            case Key.Z when ctrl:
                _session.History.Undo();
                break;
            case Key.D when ctrl:
                Duplicate();
                break;
            case Key.A when ctrl:
                _session.Select(_session.Scene.Shapes.Select(s => s.Id));
                break;
            case Key.D0 or Key.NumPad0 when ctrl:
                ResetZoom();
                break;
            case Key.OemPlus or Key.Add when ctrl:
                ZoomStep(+1);
                break;
            case Key.OemMinus or Key.Subtract when ctrl:
                ZoomStep(-1);
                break;
            case Key.Delete or Key.Back:
                DeleteSelection();
                break;
            case Key.Left: Nudge(-1, 0, shift); break;
            case Key.Right: Nudge(1, 0, shift); break;
            case Key.Up: Nudge(0, -1, shift); break;
            case Key.Down: Nudge(0, 1, shift); break;
            default:
                if (!ctrl && _tools.TryGetValue(key, out var tool))
                    SetTool(tool);
                else
                    e.Handled = false;
                break;
        }
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        base.OnPreviewKeyUp(e);
        if (e.Key == Key.Space)
            _canvas.SpacePan = false;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (_closingConfirmed || !_session.HasMarks)
            return;
        if (!ConfirmDialog.Ask(this, Strings.CloseWithMarksQuestion, Strings.CloseWithoutCopying))
            e.Cancel = true;
    }

    private void SetTool(ITool tool)
    {
        _canvas.Tool?.Cancel();
        _canvas.Tool = tool;
        foreach (var (t, button) in _toolButtons)
            button.IsChecked = t == tool;
    }

    private void DeleteSelection()
    {
        if (_session.Selection.Count > 0)
            _session.Execute(new RemoveShapesCommand(_session.Selection.ToList()));
    }

    private void Duplicate()
    {
        var originals = _session.SelectedShapes;
        if (originals.Count == 0)
            return;
        double offset = 10 * _session.Scene.DpiScale;
        var copies = originals.Select(s => s.Translate(offset, offset).WithId(Guid.NewGuid())).ToList();
        _session.Execute(new AddShapesCommand(copies));
        _session.Select(copies.Select(c => c.Id));
    }

    private void Nudge(int dx, int dy, bool big)
    {
        var before = _session.SelectedShapes;
        if (before.Count == 0)
            return;
        int step = big ? 10 : 1;
        var after = before.Select(s => s.Translate(dx * step, dy * step)).ToList();
        _session.Execute(new ReplaceShapesCommand(before, after, mergeKey: "nudge"));
    }

    private void ZoomStep(int direction)
    {
        var center = new Point(_canvas.ActualWidth / 2, _canvas.ActualHeight / 2);
        _view.ZoomAt(_view.NextStep(direction), center);
    }

    private void ResetZoom()
    {
        var center = new Point(_canvas.ActualWidth / 2, _canvas.ActualHeight / 2);
        _view.ZoomAt(1, center);
    }

    private void SetBackground(CanvasBackground background)
    {
        if (_session.Scene.Background != background)
            _session.Execute(new SetBackgroundCommand(background));
        _rememberBackground(background);
    }

    private void UpdateTitleAndBackground()
    {
        var canvas = _session.Scene.CanvasBounds();
        Title = Strings.EditorTitle(canvas.Width, canvas.Height);
        foreach (var (bg, button) in _backgroundButtons)
            button.IsChecked = bg == _session.Scene.Background;
    }

    private void Copy()
    {
        if (_copying)
            return;
        _copying = true;
        try
        {
            var image = SceneExporter.Export(_session.Scene, _session.Image);
            _copy(image, new WindowInteropHelper(this).Handle);
        }
        catch (Exception ex)
        {
            Log.Error("Export failed", ex);
            _copying = false;
            return;
        }
        Flash(() =>
        {
            _closingConfirmed = true;
            Close();
        });
    }

    private void Flash(Action completed)
    {
        var r = _view.ToView(RectD.FromPixels(_session.Scene.CanvasBounds()));
        Canvas.SetLeft(_flash, r.X);
        Canvas.SetTop(_flash, r.Y);
        _flash.Width = r.Width;
        _flash.Height = r.Height;
        var animation = new DoubleAnimation(0.9, 0, TimeSpan.FromMilliseconds(180)) { FillBehavior = FillBehavior.Stop };
        animation.Completed += (_, _) => completed();
        _flash.BeginAnimation(OpacityProperty, animation);
    }

    private void PlaceWindow(IntPtr hwnd)
    {
        var client = _placement.Client;
        // Move onto the target monitor first so WPF switches to its DPI, then size the frame around the client area.
        NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, client.X, client.Y, 200, 200, NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);

        var rect = new NativeMethods.RECT { Left = client.Left, Top = client.Top, Right = client.Right, Bottom = client.Bottom };
        uint style = (uint)(long)NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE);
        uint exStyle = (uint)(long)NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);
        uint dpi = (uint)Math.Round(96 * _area.Monitor.DpiScale);
        if (!NativeMethods.AdjustWindowRectExForDpi(ref rect, style, false, exStyle, dpi))
            Log.Warn($"AdjustWindowRectExForDpi failed, Win32 error {Marshal.GetLastPInvokeError()}");
        NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top,
            NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
    }

    // ---------- Chrome ----------

    private FrameworkElement BuildToolbar(ITool select, ITool rectangle)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        void AddTool(string icon, string tip, ITool? tool)
        {
            var button = IconToggle(icon, tool is null ? tip + Strings.ComingSoon : tip);
            button.IsEnabled = tool is not null;
            if (tool is not null)
            {
                _toolButtons[tool] = button;
                button.Click += (_, _) => SetTool(tool);
            }
            panel.Children.Add(button);
        }

        AddTool(Icons.Select, Strings.ToolSelect, select);
        AddTool(Icons.Arrow, Strings.ToolArrow, null);
        AddTool(Icons.Leader, Strings.ToolLeader, null);
        AddTool(Icons.Cloud, Strings.ToolCloud, null);
        AddTool(Icons.Fill, Strings.ToolFill, null);
        AddTool(Icons.Text, Strings.ToolText, null);
        AddTool(Icons.Rectangle, Strings.ToolRectangle, rectangle);
        AddTool(Icons.Ellipse, Strings.ToolEllipse, null);
        panel.Children.Add(Separator());
        foreach (var (icon, tip) in new[] { (Icons.Halo, Strings.ToggleHalo), (Icons.Sketch, Strings.ToggleSketch), (Icons.Fade, Strings.ToggleFade) })
        {
            var toggle = IconToggle(icon, tip + Strings.ComingSoon);
            toggle.IsEnabled = false;
            panel.Children.Add(toggle);
        }
        panel.Children.Add(Separator());

        var undo = IconButton(Icons.Undo, Strings.Undo);
        undo.Click += (_, _) => _session.History.Undo();
        panel.Children.Add(undo);

        var copy = new Button
        {
            Focusable = false,
            ToolTip = Strings.CopyTip,
            Margin = new Thickness(6, 0, 0, 0),
            Padding = new Thickness(14, 6, 14, 6),
            Background = new SolidColorBrush(Accent),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            FontWeight = FontWeights.SemiBold,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    IconPath(Icons.Copy, Brushes.White, 16),
                    new TextBlock { Text = Strings.Copy, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center },
                },
            },
        };
        copy.Click += (_, _) => Copy();
        panel.Children.Add(copy);

        return Floating(panel, HorizontalAlignment.Center, VerticalAlignment.Top, new Thickness(0, 10, 0, 0), 12);
    }

    private FrameworkElement BuildZoomChip()
    {
        // Zoom is Ctrl+wheel; the chip only shows the level and resets it to 100 % on click.
        var reset = new Button { Content = _zoomLabel, ToolTip = Strings.ZoomReset, Focusable = false, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(6, 4, 6, 4) };
        reset.Click += (_, _) => ResetZoom();
        return Floating(reset, HorizontalAlignment.Left, VerticalAlignment.Bottom, new Thickness(12, 0, 0, 12), 8);
    }

    private FrameworkElement BuildBackgroundChip()
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(new TextBlock { Text = Strings.Canvas, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 8, 0), Opacity = 0.75 });
        foreach (var bg in Enum.GetValues<CanvasBackground>())
        {
            var button = new ToggleButton
            {
                Focusable = false,
                ToolTip = Strings.Background(bg),
                Width = 34,
                Height = 28,
                Padding = new Thickness(3),
                Margin = new Thickness(1, 0, 1, 0),
                Content = new Border
                {
                    Width = 24,
                    Height = 18,
                    CornerRadius = new CornerRadius(3),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)),
                    BorderThickness = new Thickness(1),
                    Background = SwatchBrush(bg),
                },
            };
            button.Click += (_, _) => SetBackground(bg);
            _backgroundButtons[bg] = button;
            panel.Children.Add(button);
        }
        return Floating(panel, HorizontalAlignment.Right, VerticalAlignment.Bottom, new Thickness(0, 0, 12, 12), 8);
    }

    /// <summary>A preview swatch drawn with the same painter as the canvas (shrunk grid).</summary>
    private static Brush SwatchBrush(CanvasBackground bg)
    {
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            // Half-size grid: two or three cells per swatch, enough to tell the presets apart.
            dc.PushTransform(new ScaleTransform(0.5, 0.5));
            CanvasBackgroundPainter.Paint(new WpfRenderer(dc, null!), bg, new RectD(-10, -10, 68, 56));
            dc.Pop();
        }
        var brush = new DrawingBrush(drawing) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top };
        brush.Freeze();
        return brush;
    }

    private static Border Floating(UIElement content, HorizontalAlignment h, VerticalAlignment v, Thickness margin, double radius)
    {
        var border = new Border
        {
            Child = content,
            HorizontalAlignment = h,
            VerticalAlignment = v,
            Margin = margin,
            Padding = new Thickness(4),
            CornerRadius = new CornerRadius(radius),
            BorderThickness = new Thickness(1),
            Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 3, Opacity = 0.18 },
        };
        // Fluent theme brushes (ThemeMode=System), so the chrome follows light/dark like the buttons inside it.
        border.SetResourceReference(Border.BackgroundProperty, "SolidBackgroundFillColorTertiaryBrush");
        border.SetResourceReference(Border.BorderBrushProperty, "SurfaceStrokeColorDefaultBrush");
        border.SetResourceReference(TextElement.ForegroundProperty, "TextFillColorPrimaryBrush");
        return border;
    }

    private static ToggleButton IconToggle(string icon, string tip) => new()
    {
        Focusable = false,
        ToolTip = tip,
        Width = 38,
        Height = 38,
        Padding = new Thickness(0),
        Margin = new Thickness(1, 0, 1, 0),
        Content = IconPath(icon, null, 20),
    };

    private static Button IconButton(string icon, string tip) => new()
    {
        Focusable = false,
        ToolTip = tip,
        Width = 38,
        Height = 38,
        Padding = new Thickness(0),
        Background = Brushes.Transparent,
        BorderThickness = new Thickness(0),
        Content = IconPath(icon, null, 18),
    };

    private static WpfPath IconPath(string data, Brush? stroke, double size)
    {
        var path = new WpfPath
        {
            Data = Icons.Parse(data),
            StrokeThickness = 1.6,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Stretch = Stretch.None,
            Width = 24,
            Height = 24,
            LayoutTransform = new ScaleTransform(size / 24, size / 24),
        };
        if (stroke is not null)
            path.Stroke = stroke;
        else
            path.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new System.Windows.Data.Binding(nameof(Control.Foreground))
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Control), 1),
            });
        return path;
    }

    private static Rectangle Separator() => new()
    {
        Width = 1,
        Height = 24,
        Margin = new Thickness(6, 0, 6, 0),
        Fill = new SolidColorBrush(Color.FromArgb(60, 128, 128, 128)),
    };
}
