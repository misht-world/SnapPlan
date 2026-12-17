using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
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
using SnapPlan.Core.Settings;

namespace SnapPlan.App.Editor;

/// <summary>
/// Editor window for one capture (SPEC §2 п. 5, §4в). Wires the canvas, toolbar, style panel and corner chips
/// to the session: UI events become commands. Tools live in <see cref="ITool"/> classes.
/// </summary>
internal sealed class EditorWindow : Window
{
    private const double PanelGapDip = 12;

    private readonly CapturedArea _area;
    private readonly EditorPlacement _placement;
    private readonly EditorSession _session;
    private readonly ViewTransform _view = new();
    private readonly CanvasView _canvas;
    private readonly EditorToolbar _toolbar;
    private readonly StylePanel _style = new();
    private readonly Canvas _overlay = new();
    private readonly Dictionary<Key, ITool> _tools;
    private readonly ITool _selectTool;
    private readonly TextEditController _text;
    private readonly Dictionary<CanvasBackground, ToggleButton> _backgroundButtons = [];
    private readonly Rectangle _flash = new() { Fill = Brushes.White, Opacity = 0, IsHitTestVisible = false };
    private readonly TextBlock _zoomLabel = new() { MinWidth = 44, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly Action<EditorPreferences> _remember;
    private readonly Action<ExportedImage, IntPtr> _copy;
    private EditorPreferences _preferences;
    private bool _closingConfirmed;
    private bool _savedUnchanged;
    private ITool? _lastDrawingTool;
    private bool _copying;

    public EditorWindow(CapturedArea area, EditorPreferences preferences, Action<EditorPreferences> remember, Action<ExportedImage, IntPtr> copy)
    {
        _area = area;
        _preferences = preferences;
        _remember = remember;
        _copy = copy;
        double dpi = area.Monitor.DpiScale;
        _placement = EditorLayout.Place(area.ScreenRect, area.Monitor.WorkArea, dpi);

        var scene = new Scene(area.Image.PixelWidth, area.Image.PixelHeight, dpi, preferences.Background, preferences.InitialFade, preferences.Sketch);
        _session = new EditorSession(scene, area.Image) { ArrowBend = preferences.ArrowBend };
        foreach (var kind in Enum.GetValues<ShapeKind>())
            _session.Styles[kind] = preferences.StyleFor(kind, dpi);
        _session.ArrowBent += arrow => Remember(_preferences with { ArrowBend = arrow.Bend });
        // Remembered rotation options (the angle always starts at 0°), set up without undo steps.
        if (preferences.RotationCrop)
            _session.History.Apply(new SetRotationCommand(0, cropEdges: true));
        if (preferences.ShowNorth)
            _session.History.Apply(new AddShapesCommand([NewNorthSign()]));
        _canvas = new CanvasView(_session, _view) { Pasteboard = PasteboardBrush() };
        // The Fluent theme restyles the chrome by itself; the pasteboard around the canvas is ours to repaint.
        AppThemes.Changed += OnThemeChanged;
        Closed += (_, _) => AppThemes.Changed -= OnThemeChanged;

        var select = new SelectTool(_session, _view);
        var rectangle = new RectangleTool(_session, _view);
        var ellipse = new DragShapeTool(_session, _view, ShapeKind.Ellipse, (st, a, b, sh) => EllipseShape.FromDrag(st, a, b, sh));
        // New arrows repeat the bend of the last arrow the user shaped (or stay straight).
        var arrow = new DragShapeTool(_session, _view, ShapeKind.Arrow, (st, a, b, sh) => ArrowShape.FromDrag(st, a, b, sh, _session.ArrowBend), twoClicks: true);
        var leader = new LeaderTool(_session, _view);
        var dimension = new DimensionTool(_session, _view);
        var highlighter = new HighlighterTool(_session, _view);
        var text = new TextTool(_session);
        var contour = new PolygonTool(_session, _view, ShapeKind.Contour, (st, pts) => new PolygonShape(Guid.NewGuid(), st, pts));
        _selectTool = select;
        _tools = new() { [Key.V] = select, [Key.R] = rectangle, [Key.A] = arrow, [Key.E] = ellipse, [Key.L] = leader, [Key.T] = text, [Key.F] = contour, [Key.D] = dimension, [Key.M] = highlighter };
        _text = new TextEditController(_session, _view, _overlay);
        _session.TextEditing = _text;
        _text.Ended += UpdateStylePanel;

        _toolbar = new EditorToolbar(
        [
            new(Icons.Select, Strings.ToolSelect, select),
            new(Icons.Arrow, Strings.ToolArrow, arrow),
            new(Icons.Leader, Strings.ToolLeader, leader),
            new(Icons.Fill, Strings.ToolFill, contour),
            new(Icons.Text, Strings.ToolText, text),
            new(Icons.Rectangle, Strings.ToolRectangle, rectangle),
            new(Icons.Ellipse, Strings.ToolEllipse, ellipse),
            new(Icons.Dimension, Strings.ToolDimension, dimension),
            new(Icons.Highlighter, Strings.ToolHighlighter, highlighter),
        ]);
        WireToolbar();
        WireStylePanel();

        WindowStartupLocation = WindowStartupLocation.Manual;
        UseLayoutRounding = true;
        // Never narrower than the toolbar and chips need (SPEC §4в); outer size = client + frame.
        MinWidth = EditorLayout.MinClientWidth + 16;
        MinHeight = EditorLayout.MinClientHeight + EditorLayout.TitleBar + 8;
        Title = Strings.EditorTitle(scene.ImageWidth, scene.ImageHeight);
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/SnapPlan;component/Assets/app.ico"));

        _overlay.Children.Add(_flash);
        _overlay.Children.Add(_style.View);
        var root = new Grid();
        root.Children.Add(_canvas);
        root.Children.Add(_overlay);
        root.Children.Add(_toolbar.View);
        // Bottom left: how the canvas looks (zoom, background); bottom right: the result (Save as, Copy).
        root.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(12, 0, 0, 12),
            Children = { BuildZoomChip(), BuildBackgroundChip() },
        });
        root.Children.Add(BuildActionsChip());
        Content = root;

        _view.Changed += () =>
        {
            _zoomLabel.Text = $"{Math.Round(_view.Zoom * 100)}%";
            UpdateStylePanel();
        };
        scene.Changed += OnSceneChanged;
        scene.Changed += () => _savedUnchanged = false;
        _session.Invalidated += ScheduleGrow;
        _session.Invalidated += UpdateStylePanel;
        // After drawing, go straight to editing the new shape; the next one starts from the toolbar or its key.
        _session.ShapeCreated += _ => SetTool(_selectTool, clearSelection: false);
        _canvas.CanAutoPan = CanAutoPan;
        _canvas.RightClicked += OnRightClick;
        // A click on the canvas while typing finishes the text (and is not passed on).
        _canvas.PreviewMouseDown += (_, e) => { if (_text.IsActive) { _text.Commit(); e.Handled = true; } };
        root.SizeChanged += (_, _) => UpdateStylePanel();
        SetTool(select);
        OnSceneChanged();
    }

    public bool HasMarks => _session.HasMarks;

    private static SolidColorBrush PasteboardBrush() =>
        new(AppThemes.IsDark ? Color.FromRgb(0x1B, 0x1B, 0x1B) : Color.FromRgb(0xE4, 0xE4, 0xE4));

    private void OnThemeChanged()
    {
        _canvas.Pasteboard = PasteboardBrush();
        _canvas.InvalidateVisual();
    }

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

    // ---------- Keyboard ----------

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (_text.IsActive)
            return; // The text box handles its own keys (Ctrl+Enter / Esc finish).
        if (_copying)
        {
            e.Handled = true;
            return;
        }

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var mods = Keyboard.Modifiers;
        bool ctrl = mods.HasFlag(ModifierKeys.Control);
        bool shift = mods.HasFlag(ModifierKeys.Shift);
        if (key is Key.LeftCtrl or Key.RightCtrl)
        {
            _canvas.ModifiersChanged(); // Ctrl during a move drag switches to dropping copies
            e.Handled = false;
            return;
        }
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
                // Enter only finishes a construction (closes an outline). Copying is Ctrl+C or the Copy button.
                _canvas.Tool?.Commit();
                break;
            case Key.C when ctrl:
                Copy(close: false);
                break;
            case Key.S when ctrl:
                SaveAs();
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
            case Key.H when !ctrl:
                ToggleHalo();
                break;
            case Key.B when !ctrl:
                ToggleFade();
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
        if (e.Key is Key.LeftCtrl or Key.RightCtrl)
            _canvas.ModifiersChanged();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        // Saved to a file and not changed since: nothing to lose.
        if (_closingConfirmed || !_session.HasMarks || _savedUnchanged)
            return;
        if (!ConfirmDialog.Ask(this, Strings.CloseWithMarksQuestion, Strings.CloseWithoutCopying))
            e.Cancel = true;
    }

    // ---------- Actions ----------

    private void SetTool(ITool tool, bool clearSelection = true)
    {
        _canvas.Tool?.Cancel();
        _canvas.Tool = tool;
        if (tool.Kind is not null)
            _lastDrawingTool = tool;
        if (tool == _selectTool && clearSelection)
            _session.ClearSelection(); // Picking Select (button or V) starts from a clean selection.
        UpdateToolbar();
        UpdateStylePanel();
    }

    /// <summary>
    /// Right click (SPEC §5): finishes what is being built (closes an outline); otherwise goes back to the last drawing
    /// tool, AutoCAD style, dropping the selection (after drawing, the new mark is selected automatically).
    /// </summary>
    private void OnRightClick()
    {
        if (_text.IsActive)
            return;
        if (_canvas.Tool is { IsBusy: true } busy)
        {
            if (!busy.Commit())
                busy.Cancel();
            return;
        }
        if (_lastDrawingTool is { } last && _canvas.Tool != last)
        {
            _session.ClearSelection();
            SetTool(last, clearSelection: false);
        }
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

    private void ZoomStep(int direction) =>
        _view.ZoomAt(_view.NextStep(direction), new Point(_canvas.ActualWidth / 2, _canvas.ActualHeight / 2));

    private void ResetZoom() =>
        _view.ZoomAt(1, new Point(_canvas.ActualWidth / 2, _canvas.ActualHeight / 2));

    private void SetBackground(CanvasBackground background)
    {
        if (_session.Scene.Background != background)
            _session.Execute(new SetBackgroundCommand(background));
        Remember(_preferences with { Background = background });
    }

    /// <summary>H: flips the halo of the selection, or of new shapes when nothing is selected.</summary>
    private void ToggleHalo()
    {
        if (CurrentStyle() is not { } current)
            return;
        bool on = !current.Halo;
        ApplyStyle(s => s with { Halo = on });
    }

    /// <summary>Sketch look on/off for the whole scene (undoable); remembered for the next captures.</summary>
    private void ToggleSketch()
    {
        bool on = !_session.Scene.Sketch;
        _session.Execute(new SetSketchCommand(on));
        Remember(_preferences with { Sketch = on });
    }

    /// <summary>Rotates the picture to <paramref name="degrees"/> (SPEC §4г); a slider drag is one undo step.</summary>
    private void SetRotation(double degrees, bool cropEdges, string? mergeKey = null)
    {
        double angle = SetRotationCommand.Normalize(degrees);
        if (angle != _session.Scene.Rotation || cropEdges != _session.Scene.CropEdges)
            _session.Execute(new SetRotationCommand(angle, cropEdges, mergeKey));
    }

    private void SetShowNorth(bool on)
    {
        var signs = _session.Scene.Shapes.OfType<NorthArrowShape>().Select(s => s.Id).ToList();
        if (on && signs.Count == 0)
            _session.Execute(new AddShapesCommand([NewNorthSign()]));
        else if (!on && signs.Count > 0)
            _session.Execute(new RemoveShapesCommand(signs));
        Remember(_preferences with { ShowNorth = on });
    }

    /// <summary>A north sign near the top-right corner of the picture, pointing to the (turned) north.</summary>
    private NorthArrowShape NewNorthSign()
    {
        var style = _session.StyleFor(ShapeKind.North);
        var area = _session.Scene.ImageArea;
        var at = new PointD(area.Right - 1.6 * style.FontSize, area.Top + 2.6 * style.FontSize);
        return NorthArrowShape.Create(style, at, SnapPlan.Core.Geometry.Turning.ToRadians(_session.Scene.Rotation), _session.Measurer);
    }

    private void ToggleFade() => SetFade(_session.Scene.Fade with { Enabled = !_session.Scene.Fade.Enabled });

    private void SetFade(FadeSettings fade, string? mergeKey = null)
    {
        if (_session.Scene.Fade != fade.Normalized())
            _session.Execute(new SetFadeCommand(fade, mergeKey));
        Remember(_preferences.WithFade(_session.Scene.Fade));
    }

    /// <summary>
    /// Applies a style change to the selection (one undo step) or, with nothing selected, to new shapes of the
    /// active tool. Either way the change is remembered for new shapes of the affected kinds only (SPEC §4).
    /// </summary>
    private void ApplyStyle(Func<ShapeStyle, ShapeStyle> change)
    {
        var kinds = new HashSet<ShapeKind>();
        if (_text.Target is { } editing)
        {
            _text.ApplyStyle(change);
            kinds.Add(ShapeKinds.Of(editing));
        }
        var selected = _session.SelectedShapes;
        if (selected.Count > 0)
        {
            var after = selected.Select(s => _session.Relayout(s.WithStyle(change(s.Style)))).ToList();
            _session.Execute(new ReplaceShapesCommand(selected, after));
            kinds.UnionWith(selected.Select(ShapeKinds.Of));
        }
        else if (!_text.IsActive && _canvas.Tool?.Kind is { } toolKind)
        {
            kinds.Add(toolKind);
        }

        var preferences = _preferences;
        foreach (var kind in kinds)
        {
            var style = change(_session.StyleFor(kind));
            _session.Styles[kind] = style;
            preferences = preferences.WithStyle(kind, style, _session.Scene.DpiScale);
        }
        Remember(preferences);
        UpdateStylePanel();
    }

    /// <summary>The style the panel shows: text being edited, else the first selected shape, else the active tool's kind.</summary>
    private ShapeStyle? CurrentStyle() =>
        (_text.Target ?? _session.SelectedShapes.FirstOrDefault())?.Style
        ?? (_canvas.Tool?.Kind is { } kind ? _session.StyleFor(kind) : null);

    private void Remember(EditorPreferences preferences)
    {
        if (preferences == _preferences)
            return;
        _preferences = preferences;
        _remember(preferences);
    }

    /// <summary>
    /// Copies the picture to the clipboard with a short white flash (SPEC §2). Ctrl+C keeps the editor open; the Copy
    /// button, pressed more deliberately, also closes it.
    /// </summary>
    private void Copy(bool close)
    {
        if (_copying)
            return;
        _copying = true;
        _style.Hide();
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
        _savedUnchanged = true; // on the clipboard and not changed since: closing needs no question
        Flash(() =>
        {
            if (close)
            {
                _closingConfirmed = true;
                Close();
                return;
            }
            _copying = false;
            UpdateStylePanel();
        });
    }

    /// <summary>
    /// Saves the same image Copy puts on the clipboard as a PNG file (SPEC §6). The editor stays open; the last
    /// folder is remembered.
    /// </summary>
    private void SaveAs()
    {
        if (_copying || _text.IsActive)
            return;
        _canvas.Tool?.Commit();
        var folder = _preferences.SaveFolder is { } f && System.IO.Directory.Exists(f)
            ? f
            : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = Strings.SaveFilter,
            DefaultExt = ".png",
            AddExtension = true,
            OverwritePrompt = true,
            InitialDirectory = folder,
            FileName = Strings.SaveFileName(DateTime.Now),
        };
        if (dialog.ShowDialog(this) != true)
            return;
        try
        {
            var image = SceneExporter.Export(_session.Scene, _session.Image);
            System.IO.File.WriteAllBytes(dialog.FileName, image.Png);
        }
        catch (Exception ex)
        {
            Log.Error("Save failed", ex);
            MessageBox.Show(this, Strings.SaveFailed(ex.Message), Strings.SaveAs, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        Log.Info($"Saved {dialog.FileName}");
        _savedUnchanged = true;
        Remember(_preferences with { SaveFolder = System.IO.Path.GetDirectoryName(dialog.FileName) });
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

    // ---------- Chrome state ----------

    private void WireToolbar()
    {
        _toolbar.ToolClicked += tool => SetTool(tool);
        _toolbar.SketchToggled += ToggleSketch;
        _toolbar.FadeToggled += ToggleFade;
        _toolbar.FadeAmountChanged += amount => SetFade(_session.Scene.Fade with { Enabled = true, Intensity = amount }, mergeKey: "fade-slider");
        _toolbar.FadeGrayscaleChanged += gray => SetFade(_session.Scene.Fade with { Enabled = true, Grayscale = gray });
        _toolbar.UndoClicked += () => _session.History.Undo();
        _toolbar.RotationChanged += (degrees, mergeKey) => SetRotation(degrees, _session.Scene.CropEdges, mergeKey);
        _toolbar.CropEdgesChanged += crop =>
        {
            SetRotation(_session.Scene.Rotation, crop);
            Remember(_preferences with { RotationCrop = crop });
        };
        _toolbar.ShowNorthChanged += SetShowNorth;
    }

    private void WireStylePanel()
    {
        double dpi = _area.Monitor.DpiScale;
        _style.ColorPicked += color => ApplyStyle(s => s with { Color = color });
        _style.CustomColorRequested += () =>
        {
            var current = CurrentStyle()?.Color ?? ShapeStyle.DefaultColor;
            if (ColorPicker.Pick(new WindowInteropHelper(this).Handle, current) is { } picked)
                ApplyStyle(s => s with { Color = picked });
        };
        _style.WidthPicked += widthDip => ApplyStyle(s => s with { Width = widthDip * dpi });
        _style.LinePicked += line => ApplyStyle(s => s with { Line = line });
        _style.HaloToggled += on => ApplyStyle(s => s with { Halo = on });
        _style.HaloColorPicked += color => ApplyStyle(s => s with { Halo = true, HaloColor = color });
        _style.HeadPicked += head => ApplyStyle(s => s with { Head = head });
        _style.BothEndsToggled += both => ApplyStyle(s => s with { BothEnds = both });
        _style.LeaderEndPicked += end => ApplyStyle(s => s with { LeaderEnd = end });
        _style.DimensionEndPicked += end => ApplyStyle(s => s with { DimensionEnd = end });
        _style.FillPicked += fill => ApplyStyle(s => s with { Fill = fill });
        _style.FillOpacityChanged += opacity => ApplyStyle(s => s with { FillOpacity = opacity });
        _style.FontPicked += font => ApplyStyle(s => s with { FontFamily = font });
        _style.FontSizePicked += sizeDip => ApplyStyle(s => s with { FontSize = sizeDip * dpi });
        _style.PlateToggled += plate => ApplyStyle(s => s with { Plate = plate });
        _style.AlignPicked += align => ApplyStyle(s => s with { Align = align });
        _style.DeleteClicked += DeleteSelection;
    }

    private void OnSceneChanged()
    {
        var canvas = _session.Scene.CanvasBounds();
        Title = Strings.EditorTitle(canvas.Width, canvas.Height);
        foreach (var (bg, button) in _backgroundButtons)
            button.IsChecked = bg == _session.Scene.Background;
        UpdateToolbar();
    }

    private void UpdateToolbar() => _toolbar.Update(_canvas.Tool, _session.Scene.Fade, _session.Scene.Sketch,
        _session.Scene.Rotation, _session.Scene.CropEdges, _session.Scene.Shapes.Any(s => s is NorthArrowShape));

    /// <summary>
    /// Shows the style panel under the selection (above it when there is no room), or docked under the
    /// toolbar while a drawing tool is active with nothing selected (SPEC §4в). Hidden while dragging.
    /// </summary>
    private void UpdateStylePanel()
    {
        if (_copying || _canvas.Tool is null || _canvas.Tool.IsBusy || _canvas.ActualWidth <= 0)
        {
            _style.Hide();
            return;
        }

        if (_text.Target is { } editing)
        {
            _style.Show(editing.Style, _session.Scene.DpiScale, KindsOf(editing), forSelection: false);
            PlaceStylePanel(_view.ToView(_session.Scene.OuterBounds(editing)));
            return;
        }

        var selected = _session.SelectedShapes;
        if (selected.Count > 0)
        {
            var kinds = selected.Aggregate(StyleKinds.None, (k, s) => k | KindsOf(s));
            _style.Show(selected[0].Style, _session.Scene.DpiScale, kinds, forSelection: true);
            var bounds = selected.Select(_session.Scene.OuterBounds).Aggregate((a, b) => a.Union(b));
            PlaceStylePanel(_view.ToView(bounds));
        }
        else if (_canvas.Tool.Kind is { } kind)
        {
            _style.Show(_session.StyleFor(kind), _session.Scene.DpiScale, PanelKinds(kind), forSelection: false);
            PlaceStylePanel(null);
        }
        else
        {
            _style.Hide();
        }
    }

    private static StyleKinds KindsOf(SnapPlan.Core.Model.Shape shape) => PanelKinds(ShapeKinds.Of(shape));

    /// <summary>Which groups of the style panel apply to a kind of mark.</summary>
    private static StyleKinds PanelKinds(ShapeKind kind) => kind switch
    {
        ShapeKind.Highlighter => StyleKinds.Marker,
        ShapeKind.North => StyleKinds.Halo | StyleKinds.Lines | StyleKinds.Text,
        ShapeKind.Arrow => StyleKinds.Halo | StyleKinds.Lines | StyleKinds.Arrow,
        ShapeKind.Leader => StyleKinds.Halo | StyleKinds.Lines | StyleKinds.Leader | StyleKinds.Text,
        ShapeKind.Text => StyleKinds.Halo | StyleKinds.Text | StyleKinds.TextAlign,
        ShapeKind.Dimension => StyleKinds.Halo | StyleKinds.Lines | StyleKinds.Dimension | StyleKinds.Text,
        _ => StyleKinds.Halo | StyleKinds.Lines | StyleKinds.Fill | StyleKinds.CloudEdge,
    };

    private void PlaceStylePanel(Rect? anchor)
    {
        var panel = _style.View;
        panel.MaxWidth = Math.Max(200, _canvas.ActualWidth - 16);
        panel.Measure(new Size(panel.MaxWidth, double.PositiveInfinity));
        var size = panel.DesiredSize;
        double width = _canvas.ActualWidth, height = _canvas.ActualHeight;
        double toolbarBottom = _toolbar.View.ActualHeight + _toolbar.View.Margin.Top;
        double top = toolbarBottom + 6;
        double bottomLimit = height - EditorLayout.BottomMargin;

        double x, y;
        if (anchor is { } r)
        {
            x = r.Left + r.Width / 2 - size.Width / 2;
            y = r.Bottom + PanelGapDip;
            if (y + size.Height > bottomLimit)
                y = r.Top - PanelGapDip - size.Height;
            y = Math.Clamp(y, top, Math.Max(top, bottomLimit - size.Height));
        }
        else
        {
            x = (width - size.Width) / 2;
            y = top;
        }
        Canvas.SetLeft(panel, Math.Clamp(x, 8, Math.Max(8, width - size.Width - 8)));
        Canvas.SetTop(panel, y);
    }

    private FrameworkElement BuildZoomChip()
    {
        // Zoom is Ctrl+wheel; the chip only shows the level and resets it to 100 % on click.
        var reset = new Button { Content = _zoomLabel, ToolTip = Strings.ZoomReset, Focusable = false, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(6, 4, 6, 4) };
        reset.Click += (_, _) => ResetZoom();
        return Chrome.Card(reset);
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
        var card = Chrome.Card(panel);
        card.Margin = new Thickness(8, 0, 0, 0);
        return card;
    }

    /// <summary>Bottom-right corner: Save as and the main Copy button.</summary>
    private FrameworkElement BuildActionsChip()
    {
        var save = new Button
        {
            Focusable = false,
            ToolTip = Strings.SaveAsTip,
            Padding = new Thickness(12, 6, 12, 6),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    Chrome.IconPath(Icons.Save, null, 16),
                    new TextBlock { Text = Strings.SaveAs, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center },
                },
            },
        };
        save.Click += (_, _) => SaveAs();

        var copy = new Button
        {
            Focusable = false,
            ToolTip = Strings.CopyTip,
            Margin = new Thickness(4, 0, 0, 0),
            Padding = new Thickness(14, 6, 14, 6),
            Background = new SolidColorBrush(Chrome.Accent),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            FontWeight = FontWeights.SemiBold,
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    Chrome.IconPath(Icons.Copy, Brushes.White, 16),
                    new TextBlock { Text = Strings.Copy, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center },
                },
            },
        };
        copy.Click += (_, _) => Copy(close: true);

        var panel = new StackPanel { Orientation = Orientation.Horizontal, Children = { save, copy } };
        return Chrome.Floating(panel, HorizontalAlignment.Right, VerticalAlignment.Bottom, new Thickness(0, 0, 12, 12));
    }

    /// <summary>A preview swatch drawn with the same painter as the canvas (half-size grid).</summary>
    private static Brush SwatchBrush(CanvasBackground bg)
    {
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            dc.PushTransform(new ScaleTransform(0.5, 0.5));
            CanvasBackgroundPainter.Paint(new WpfRenderer(dc, null!), bg, new RectD(-10, -10, 68, 56));
            dc.Pop();
        }
        var brush = new DrawingBrush(drawing) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top };
        brush.Freeze();
        return brush;
    }

    // ---------- Window placement and auto-grow (SPEC §4в) ----------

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
}
