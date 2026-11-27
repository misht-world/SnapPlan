using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using SnapPlan.App.Rendering;
using SnapPlan.Core.Model;
using SnapPlan.Core.Settings;

namespace SnapPlan.App.Editor;

/// <summary>
/// The pop-up style panel (SPEC §4в): 8 colours, line width, dashed, halo on/off and colour, delete.
/// It only reports choices; <see cref="EditorWindow"/> turns them into commands.
/// </summary>
internal sealed class StylePanel
{
    /// <summary>The annotation palette (SPEC §4).</summary>
    public static readonly (string Name, Color32 Color)[] Palette =
    [
        ("Red", Color32.FromHex("#D92D20")),
        ("Blue", Color32.FromHex("#2563EB")),
        ("Green", Color32.FromHex("#16A34A")),
        ("Orange", Color32.FromHex("#EA7A10")),
        ("Magenta", Color32.FromHex("#C026D3")),
        ("Black", Color32.FromHex("#111111")),
        ("Gray", Color32.FromHex("#7A7A7A")),
        ("White", Color32.FromHex("#FFFFFF")),
    ];

    private readonly Dictionary<Color32, ToggleButton> _colors = [];
    private readonly Dictionary<double, ToggleButton> _widths = [];
    private readonly ToggleButton _halo;
    private readonly ToggleButton _haloWhite;
    private readonly ToggleButton _haloBlack;
    private readonly ToggleButton _dashed;
    private readonly Dictionary<ArrowHead, ToggleButton> _heads = [];
    private readonly ToggleButton _bothEnds;
    private readonly FrameworkElement[] _arrowControls;
    private readonly Button _delete;

    public StylePanel()
    {
        // Wraps to a second line when the window is too narrow for one row.
        var row = new WrapPanel { Orientation = Orientation.Horizontal };

        foreach (var (name, color) in Palette)
        {
            var swatch = new ToggleButton
            {
                Focusable = false,
                ToolTip = name,
                Width = 26,
                Height = 30,
                Padding = new Thickness(2),
                Margin = new Thickness(0),
                Content = new Border
                {
                    Width = 16,
                    Height = 16,
                    CornerRadius = new CornerRadius(8),
                    Background = new SolidColorBrush(WpfRenderer.ToColor(color)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)),
                    BorderThickness = new Thickness(1),
                },
            };
            swatch.Click += (_, _) => ColorPicked?.Invoke(color);
            _colors[color] = swatch;
            row.Children.Add(swatch);
        }

        row.Children.Add(Chrome.Separator(20));
        foreach (double width in EditorPreferences.Widths)
        {
            var button = new ToggleButton
            {
                Focusable = false,
                ToolTip = Strings.LineWidth(width),
                Width = 28,
                Height = 30,
                Padding = new Thickness(0),
                Margin = new Thickness(0),
                Content = new Border { Width = 16, Height = width, CornerRadius = new CornerRadius(1) },
            };
            ((Border)button.Content).SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding(nameof(Control.Foreground)) { Source = button });
            button.Click += (_, _) => WidthPicked?.Invoke(width);
            _widths[width] = button;
            row.Children.Add(button);
        }

        _dashed = new ToggleButton
        {
            Focusable = false,
            ToolTip = Strings.Dashed,
            Width = 32,
            Height = 30,
            Padding = new Thickness(0),
            Margin = new Thickness(2, 0, 0, 0),
            Content = Chrome.IconPath("M3 12h4M10 12h4M17 12h4", null, 20),
        };
        _dashed.Click += (_, _) => DashedToggled?.Invoke(_dashed.IsChecked == true);
        row.Children.Add(_dashed);

        // Arrowheads (only shown for arrows).
        var arrowSeparator = Chrome.Separator(20);
        row.Children.Add(arrowSeparator);
        foreach (var (head, icon, tip) in new[]
        {
            (ArrowHead.Filled, Icons.HeadFilled, Strings.HeadFilled),
            (ArrowHead.Open, Icons.HeadOpen, Strings.HeadOpen),
            (ArrowHead.None, Icons.HeadNone, Strings.HeadNone),
        })
        {
            var button = Chrome.IconToggle(icon, tip, 30);
            button.Height = 30;
            button.Margin = new Thickness(0);
            button.Click += (_, _) => HeadPicked?.Invoke(head);
            _heads[head] = button;
            row.Children.Add(button);
        }
        _bothEnds = Chrome.IconToggle(Icons.BothEnds, Strings.BothEnds, 30);
        _bothEnds.Height = 30;
        _bothEnds.Margin = new Thickness(2, 0, 0, 0);
        _bothEnds.Click += (_, _) => BothEndsToggled?.Invoke(_bothEnds.IsChecked == true);
        row.Children.Add(_bothEnds);
        _arrowControls = [arrowSeparator, .. _heads.Values, _bothEnds];

        row.Children.Add(Chrome.Separator(20));
        _halo = Chrome.IconToggle(Icons.Halo, Strings.HaloToggle, 34);
        _halo.Height = 30;
        _halo.Click += (_, _) => HaloToggled?.Invoke(_halo.IsChecked == true);
        row.Children.Add(_halo);
        _haloWhite = HaloSwatch(ShapeStyle.HaloWhite, Strings.HaloWhite);
        _haloBlack = HaloSwatch(ShapeStyle.HaloBlack, Strings.HaloBlack);
        row.Children.Add(_haloWhite);
        row.Children.Add(_haloBlack);

        _delete = Chrome.IconButton(Icons.Delete, Strings.Delete, 30, 30, 18);
        _delete.Margin = new Thickness(4, 0, 0, 0);
        _delete.Click += (_, _) => DeleteClicked?.Invoke();
        row.Children.Add(_delete);

        View = Chrome.Card(row, 10);
        View.HorizontalAlignment = HorizontalAlignment.Left;
        View.VerticalAlignment = VerticalAlignment.Top;
        View.Visibility = Visibility.Collapsed;
    }

    public Border View { get; }

    public event Action<Color32>? ColorPicked;

    /// <summary>Width in DIP.</summary>
    public event Action<double>? WidthPicked;

    public event Action<bool>? DashedToggled;

    public event Action<ArrowHead>? HeadPicked;

    public event Action<bool>? BothEndsToggled;

    public event Action<bool>? HaloToggled;

    public event Action<Color32>? HaloColorPicked;

    public event Action? DeleteClicked;

    /// <summary>Shows <paramref name="style"/> (width in pixels of a scene with <paramref name="dpiScale"/>).</summary>
    /// <param name="forArrow">Show the arrowhead options.</param>
    public void Show(ShapeStyle style, double dpiScale, bool forSelection, bool forArrow)
    {
        foreach (var control in _arrowControls)
            control.Visibility = forArrow ? Visibility.Visible : Visibility.Collapsed;
        foreach (var (head, button) in _heads)
            button.IsChecked = head == style.Head;
        _bothEnds.IsChecked = style.BothEnds;
        _bothEnds.IsEnabled = style.Head != ArrowHead.None;
        foreach (var (color, button) in _colors)
            button.IsChecked = color == style.Color;
        double widthDip = style.Width / dpiScale;
        foreach (var (width, button) in _widths)
            button.IsChecked = Math.Abs(width - widthDip) < 0.01;
        _dashed.IsChecked = style.Dashed;
        _halo.IsChecked = style.Halo;
        _haloWhite.IsChecked = style.HaloColor == ShapeStyle.HaloWhite;
        _haloBlack.IsChecked = style.HaloColor == ShapeStyle.HaloBlack;
        _haloWhite.IsEnabled = _haloBlack.IsEnabled = style.Halo;
        _delete.Visibility = forSelection ? Visibility.Visible : Visibility.Collapsed;
        View.Visibility = Visibility.Visible;
    }

    public void Hide() => View.Visibility = Visibility.Collapsed;

    private ToggleButton HaloSwatch(Color32 color, string tip)
    {
        var button = new ToggleButton
        {
            Focusable = false,
            ToolTip = tip,
            Width = 24,
            Height = 30,
            Padding = new Thickness(2),
            Margin = new Thickness(0),
            Content = new Border
            {
                Width = 12,
                Height = 12,
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(WpfRenderer.ToColor(color)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(140, 128, 128, 128)),
                BorderThickness = new Thickness(1),
            },
        };
        button.Click += (_, _) => HaloColorPicked?.Invoke(color);
        return button;
    }
}
