using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using SnapPlan.App.Editor.Tools;
using SnapPlan.Core.Model;

namespace SnapPlan.App.Editor;

/// <summary>
/// The floating toolbar (SPEC §4в): tools │ Sketch, Fade ▾ │ Undo. Copy and Save as sit in the bottom-right corner;
/// halo lives in the style panel.
/// Reports clicks; <see cref="EditorWindow"/> applies them.
/// </summary>
internal sealed class EditorToolbar
{
    public sealed record ToolEntry(string Icon, string Tip, ITool? Tool);

    private readonly Dictionary<ITool, ToggleButton> _toolButtons = [];
    private readonly ToggleButton _fade;
    private readonly ToggleButton _sketch;
    private readonly Slider _fadeAmount;
    private readonly TextBlock _fadeLabel = new() { MinWidth = 36, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
    private readonly CheckBox _grayscale;
    private readonly Slider _angle;
    private readonly TextBlock _angleLabel = new() { MinWidth = 44, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
    private readonly CheckBox _cropEdges;
    private readonly CheckBox _showNorth;
    private readonly Button _rotate;
    private bool _updating;

    public EditorToolbar(IEnumerable<ToolEntry> tools)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };

        foreach (var entry in tools)
        {
            var button = Chrome.IconToggle(entry.Icon, entry.Tool is null ? entry.Tip + Strings.ComingSoon : entry.Tip);
            button.IsEnabled = entry.Tool is not null;
            if (entry.Tool is { } tool)
            {
                _toolButtons[tool] = button;
                button.Click += (_, _) => ToolClicked?.Invoke(tool);
            }
            panel.Children.Add(button);
        }
        panel.Children.Add(Chrome.Separator());

        _sketch = Chrome.IconToggle(Icons.Sketch, Strings.ToggleSketch);
        _sketch.Click += (_, _) => SketchToggled?.Invoke();
        panel.Children.Add(_sketch);

        // Fade ▾ : on/off, flyout with amount and grayscale.
        _fade = Chrome.IconToggle(Icons.Fade, Strings.ToggleFade);
        _fade.Click += (_, _) => FadeToggled?.Invoke();
        var fadeMore = Chrome.Chevron(Strings.FadeOptions);
        _fadeAmount = new Slider { Minimum = 0, Maximum = FadeSettings.MaxIntensity * 100, Width = 180, SmallChange = 5, LargeChange = 10, IsSnapToTickEnabled = true, TickFrequency = 5, Focusable = false, VerticalAlignment = VerticalAlignment.Center };
        _fadeAmount.ValueChanged += (_, e) =>
        {
            _fadeLabel.Text = $"{e.NewValue:0}%";
            if (!_updating)
                FadeAmountChanged?.Invoke(e.NewValue / 100);
        };
        _grayscale = new CheckBox { Content = Strings.Grayscale, Focusable = false, Margin = new Thickness(0, 8, 0, 0) };
        _grayscale.Click += (_, _) => FadeGrayscaleChanged?.Invoke(_grayscale.IsChecked == true);
        var fadeFlyout = Chrome.Flyout(fadeMore, new StackPanel
        {
            Margin = new Thickness(6),
            Children =
            {
                new TextBlock { Text = Strings.FadeAmount, Margin = new Thickness(0, 0, 0, 4), Opacity = 0.75 },
                new StackPanel { Orientation = Orientation.Horizontal, Children = { _fadeAmount, _fadeLabel } },
                _grayscale,
            },
        });
        fadeMore.Click += (_, _) => fadeFlyout.IsOpen = true;
        panel.Children.Add(_fade);
        panel.Children.Add(fadeMore);

        // Rotate: a button opening a flyout with ±90°, the angle slider, "crop edges" and "show north" (SPEC §4г).
        _rotate = Chrome.IconButton(Icons.Rotate, Strings.Rotate);
        _angle = new Slider { Minimum = -180, Maximum = 180, Width = 220, SmallChange = 1, LargeChange = 15, IsSnapToTickEnabled = true, TickFrequency = 1, Focusable = false, VerticalAlignment = VerticalAlignment.Center };
        _angle.ValueChanged += (_, e) =>
        {
            _angleLabel.Text = $"{e.NewValue:0}°";
            if (!_updating)
                RotationChanged?.Invoke(e.NewValue, "rotate-slider");
        };
        Button Small(string icon, string tip, Action click)
        {
            var b = Chrome.IconButton(icon, tip, 32, 30, 16);
            b.Click += (_, _) => click();
            return b;
        }
        var resetRotation = new Button { Content = "0°", ToolTip = Strings.RotateReset, Focusable = false, Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(10, 2, 10, 2) };
        resetRotation.Click += (_, _) => RotationChanged?.Invoke(0, null);
        _cropEdges = new CheckBox { Content = Strings.CropEdges, Focusable = false, Margin = new Thickness(0, 8, 0, 0) };
        _cropEdges.Click += (_, _) => CropEdgesChanged?.Invoke(_cropEdges.IsChecked == true);
        _showNorth = new CheckBox { Content = Strings.ShowNorth, Focusable = false, Margin = new Thickness(0, 6, 0, 0) };
        _showNorth.Click += (_, _) => ShowNorthChanged?.Invoke(_showNorth.IsChecked == true);
        var rotateFlyout = Chrome.Flyout(_rotate, new StackPanel
        {
            Margin = new Thickness(6),
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        Small(Icons.RotateLeft, Strings.RotateLeft, () => RotationChanged?.Invoke(_angle.Value - 90, null)),
                        Small(Icons.Rotate, Strings.RotateRight, () => RotationChanged?.Invoke(_angle.Value + 90, null)),
                        resetRotation,
                    },
                },
                new TextBlock { Text = Strings.RotationAngle, Margin = new Thickness(0, 8, 0, 4), Opacity = 0.75 },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children =
                    {
                        Small("M15 6l-6 6 6 6", Strings.RotateStepLeft, () => RotationChanged?.Invoke(_angle.Value - 1, null)),
                        _angle,
                        Small("M9 6l6 6-6 6", Strings.RotateStepRight, () => RotationChanged?.Invoke(_angle.Value + 1, null)),
                        _angleLabel,
                    },
                },
                _cropEdges,
                _showNorth,
            },
        });
        _rotate.Click += (_, _) => rotateFlyout.IsOpen = true;
        panel.Children.Add(_rotate);

        panel.Children.Add(Chrome.Separator());
        var undo = Chrome.IconButton(Icons.Undo, Strings.Undo);
        undo.Click += (_, _) => UndoClicked?.Invoke();
        panel.Children.Add(undo);


        View = Chrome.Floating(panel, HorizontalAlignment.Center, VerticalAlignment.Top, new Thickness(0, 10, 0, 0), 12);
    }

    public Border View { get; }

    public event Action<ITool>? ToolClicked;
    public event Action? SketchToggled;
    public event Action? FadeToggled;

    /// <summary>Fade amount 0–0.8 while the slider moves.</summary>
    public event Action<double>? FadeAmountChanged;

    public event Action<bool>? FadeGrayscaleChanged;
    public event Action? UndoClicked;

    /// <summary>New rotation in degrees; the merge key groups one slider drag into one undo step.</summary>
    public event Action<double, string?>? RotationChanged;

    public event Action<bool>? CropEdgesChanged;
    public event Action<bool>? ShowNorthChanged;

    /// <summary>Reflects the active tool and the scene's fade state.</summary>
    public void Update(ITool? activeTool, FadeSettings fade, bool sketch, double rotation, bool cropEdges, bool showNorth)
    {
        _updating = true;
        if (!_angle.IsMouseCaptureWithin)
            _angle.Value = Math.Round(rotation);
        _angleLabel.Text = $"{Math.Round(rotation):0}°";
        _cropEdges.IsChecked = cropEdges;
        _showNorth.IsChecked = showNorth;
        foreach (var (tool, button) in _toolButtons)
            button.IsChecked = tool == activeTool;
        _fade.IsChecked = fade.Enabled;
        _sketch.IsChecked = sketch;
        if (!_fadeAmount.IsMouseCaptureWithin)
            _fadeAmount.Value = Math.Round(fade.Intensity * 100);
        _fadeLabel.Text = $"{_fadeAmount.Value:0}%";
        _grayscale.IsChecked = fade.Grayscale;
        _updating = false;
    }
}
