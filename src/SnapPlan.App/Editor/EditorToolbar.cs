using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using SnapPlan.App.Editor.Tools;
using SnapPlan.Core.Model;

namespace SnapPlan.App.Editor;

/// <summary>
/// The floating toolbar (SPEC §4в): tools │ Sketch, Fade ▾ │ Undo │ Copy. Halo lives in the style panel.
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

        panel.Children.Add(Chrome.Separator());
        var undo = Chrome.IconButton(Icons.Undo, Strings.Undo);
        undo.Click += (_, _) => UndoClicked?.Invoke();
        panel.Children.Add(undo);

        var copy = new Button
        {
            Focusable = false,
            ToolTip = Strings.CopyTip,
            Margin = new Thickness(6, 0, 0, 0),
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
        copy.Click += (_, _) => CopyClicked?.Invoke();
        panel.Children.Add(copy);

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
    public event Action? CopyClicked;

    /// <summary>Reflects the active tool and the scene's fade state.</summary>
    public void Update(ITool? activeTool, FadeSettings fade, bool sketch)
    {
        _updating = true;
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
