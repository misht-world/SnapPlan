using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using SnapPlan.App.Rendering;
using SnapPlan.Core.Model;
using SnapPlan.Core.Settings;

namespace SnapPlan.App.Editor;

/// <summary>Which style options apply to the shapes the panel is showing.</summary>
[Flags]
internal enum StyleKinds
{
    None = 0,
    Lines = 1,
    Arrow = 2,
    Leader = 4,
    Fill = 8,
    Text = 16,
    Dimension = 32,

    /// <summary>Highlighter widths (12/20/28) instead of line widths.</summary>
    Marker = 64,

    /// <summary>Halo on/off and colour (every kind except the highlighter).</summary>
    Halo = 128,

    /// <summary>Closed shapes that can take the cloud-edge line type (rectangle, ellipse, outline).</summary>
    CloudEdge = 256,

    /// <summary>Text alignment (plain text labels only).</summary>
    TextAlign = 512,
}

/// <summary>
/// The pop-up style panel (SPEC §4в): colour; line width and dashes; arrowheads; leader end; fill; font, size and
/// plate; halo on/off and colour; delete. Only the groups that apply to the current shapes are shown.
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
        ("Yellow", HighlighterShape.DefaultColor),
    ];

    private readonly Dictionary<Color32, ToggleButton> _colors = [];
    private readonly Dictionary<double, ToggleButton> _widths = [];
    private readonly ToggleButton _customSwatch;
    private readonly Border _customSwatchDot;
    private Color32? _customColor;
    private readonly Border _currentColorDot;
    private readonly System.Windows.Controls.Primitives.Popup _colorFlyout;
    private readonly Dictionary<LinePattern, ToggleButton> _lines = [];
    private readonly Border _lineIcon = new() { Width = 20, Height = 20 };
    private readonly System.Windows.Controls.Primitives.Popup _lineFlyout;
    private readonly Dictionary<ArrowHead, ToggleButton> _heads = [];
    private readonly ToggleButton _bothEnds;
    private readonly Dictionary<LeaderEnd, ToggleButton> _leaderEnds = [];
    private readonly Dictionary<DimensionEnd, ToggleButton> _dimensionEnds = [];
    private readonly Dictionary<FillKind, ToggleButton> _fills = [];
    private readonly Slider _fillOpacity;
    private readonly ComboBox _font;
    private readonly ComboBox _fontSize;
    private readonly ToggleButton _plate;
    private readonly Dictionary<TextAlign, ToggleButton> _aligns = [];
    private readonly ToggleButton _halo;
    private readonly ToggleButton _haloWhite;
    private readonly ToggleButton _haloBlack;
    private readonly Button _delete;
    private readonly Dictionary<StyleKinds, List<FrameworkElement>> _groups = [];
    private bool _updating;

    public StylePanel()
    {
        // Wraps to a second line when the window is too narrow for one row.
        var row = new WrapPanel { Orientation = Orientation.Horizontal };

        // Colour: one button (current colour + ▾) opening a flyout with the palette, the custom colour and "+".
        var colors = new WrapPanel { Orientation = Orientation.Horizontal, MaxWidth = 4 * 26 + 8 };
        _currentColorDot = new Border
        {
            Width = 16,
            Height = 16,
            CornerRadius = new CornerRadius(8),
            BorderBrush = new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var colorButton = new Button
        {
            Focusable = false,
            ToolTip = Strings.Colour,
            Height = 30,
            Padding = new Thickness(6, 0, 2, 0),
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children = { _currentColorDot, Chrome.IconPath("M7 10l5 5 5-5", null, 14) },
            },
        };
        _colorFlyout = Chrome.Flyout(colorButton, colors);
        colorButton.Click += (_, _) => _colorFlyout.IsOpen = true;
        row.Children.Add(colorButton);

        foreach (var (name, color) in Palette)
        {
            var swatch = Toggle(name, 26, new Border
            {
                Width = 16,
                Height = 16,
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(WpfRenderer.ToColor(color)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)),
                BorderThickness = new Thickness(1),
            });
            swatch.Click += (_, _) => PickColor(color);
            _colors[color] = swatch;
            colors.Children.Add(swatch);
        }

        // A colour outside the palette shows as a ninth swatch; "+" opens the Windows colour dialog.
        _customSwatchDot = new Border
        {
            Width = 16,
            Height = 16,
            CornerRadius = new CornerRadius(8),
            BorderBrush = new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)),
            BorderThickness = new Thickness(1),
        };
        _customSwatch = Toggle(Strings.CustomColor, 26, _customSwatchDot);
        _customSwatch.Click += (_, _) => { if (_customColor is { } c) PickColor(c); };
        colors.Children.Add(_customSwatch);
        var more = Chrome.IconButton(Icons.Plus, Strings.MoreColors, 26, 30, 16);
        more.Click += (_, _) =>
        {
            _colorFlyout.IsOpen = false;
            CustomColorRequested?.Invoke();
        };
        colors.Children.Add(more);

        // Lines: width and dashes.
        Group(row, StyleKinds.Lines, Chrome.Separator(20));
        foreach (double width in EditorPreferences.Widths)
        {
            var bar = new Border { Width = 16, Height = width, CornerRadius = new CornerRadius(1) };
            var button = Toggle(Strings.LineWidth(width), 28, bar);
            bar.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding(nameof(Control.Foreground)) { Source = button });
            button.Click += (_, _) => WidthPicked?.Invoke(width);
            _widths[width] = button;
            Group(row, StyleKinds.Lines, button);
        }
        // Highlighter widths.
        Group(row, StyleKinds.Marker, Chrome.Separator(20));
        foreach (double width in HighlighterShape.WidthsDip)
        {
            var bar = new Border { Width = 16, Height = width / 2.5, CornerRadius = new CornerRadius(width / 5), Opacity = 0.6 };
            var button = Toggle(Strings.LineWidth(width), 28, bar);
            bar.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding(nameof(Control.Foreground)) { Source = button });
            button.Click += (_, _) => WidthPicked?.Invoke(width);
            _widths[width] = button;
            Group(row, StyleKinds.Marker, button);
        }
        // Line type: one button (current type + ▾) opening a flyout with the five types.
        var lineButton = new Button
        {
            Focusable = false,
            ToolTip = Strings.LineType,
            Height = 30,
            Padding = new Thickness(4, 0, 2, 0),
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children = { _lineIcon, Chrome.IconPath("M7 10l5 5 5-5", null, 14) },
            },
        };
        var lineTypes = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var line in Enum.GetValues<LinePattern>())
        {
            var button = IconToggle(LineIcon(line), Strings.LineName(line));
            button.Click += (_, _) =>
            {
                _lineFlyout!.IsOpen = false;
                LinePicked?.Invoke(line);
            };
            _lines[line] = button;
            lineTypes.Children.Add(button);
        }
        _lineFlyout = Chrome.Flyout(lineButton, lineTypes);
        lineButton.Click += (_, _) => _lineFlyout.IsOpen = true;
        Group(row, StyleKinds.Lines, lineButton);

        // Arrowheads.
        Group(row, StyleKinds.Arrow, Chrome.Separator(20));
        foreach (var (head, icon, tip) in new[]
        {
            (ArrowHead.Filled, Icons.HeadFilled, Strings.HeadFilled),
            (ArrowHead.Open, Icons.HeadOpen, Strings.HeadOpen),
            (ArrowHead.None, Icons.HeadNone, Strings.HeadNone),
        })
        {
            var button = IconToggle(icon, tip);
            button.Click += (_, _) => HeadPicked?.Invoke(head);
            _heads[head] = button;
            Group(row, StyleKinds.Arrow, button);
        }
        _bothEnds = IconToggle(Icons.BothEnds, Strings.BothEnds);
        _bothEnds.Click += (_, _) => BothEndsToggled?.Invoke(_bothEnds.IsChecked == true);
        Group(row, StyleKinds.Arrow, _bothEnds);

        // Leader end.
        Group(row, StyleKinds.Leader, Chrome.Separator(20));
        foreach (var (end, icon, tip) in new[] { (LeaderEnd.Dot, Icons.LeaderDot, Strings.LeaderDot), (LeaderEnd.Arrow, Icons.LeaderArrow, Strings.LeaderArrow) })
        {
            var button = IconToggle(icon, tip);
            button.Click += (_, _) => LeaderEndPicked?.Invoke(end);
            _leaderEnds[end] = button;
            Group(row, StyleKinds.Leader, button);
        }

        // Dimension ends.
        Group(row, StyleKinds.Dimension, Chrome.Separator(20));
        foreach (var (end, icon, tip) in new[]
        {
            (DimensionEnd.Tick, Icons.DimTick, Strings.DimensionTick),
            (DimensionEnd.Arrow, Icons.DimArrow, Strings.DimensionArrow),
            (DimensionEnd.OpenArrow, Icons.DimOpenArrow, Strings.DimensionOpenArrow),
            (DimensionEnd.Dot, Icons.DimDot, Strings.DimensionDot),
        })
        {
            var button = IconToggle(icon, tip);
            button.Click += (_, _) => DimensionEndPicked?.Invoke(end);
            _dimensionEnds[end] = button;
            Group(row, StyleKinds.Dimension, button);
        }

        // Fill.
        Group(row, StyleKinds.Fill, Chrome.Separator(20));
        // Two toggles: solid or hatch; with neither pressed the shape has no fill.
        foreach (var (fill, icon, tip) in new[]
        {
            (FillKind.Solid, Icons.FillSolid, Strings.FillSolid),
            (FillKind.Hatch, Icons.FillHatch, Strings.FillHatch),
        })
        {
            var button = IconToggle(icon, tip);
            button.Click += (_, _) => FillPicked?.Invoke(button.IsChecked == true ? fill : FillKind.None);
            _fills[fill] = button;
            Group(row, StyleKinds.Fill, button);
        }
        _fillOpacity = new Slider { Minimum = 0, Maximum = 100, Width = 72, IsSnapToTickEnabled = true, TickFrequency = 5, Focusable = false, VerticalAlignment = VerticalAlignment.Center, ToolTip = Strings.FillOpacity, Margin = new Thickness(4, 0, 4, 0) };
        _fillOpacity.ValueChanged += (_, e) => { if (!_updating) FillOpacityChanged?.Invoke(e.NewValue / 100); };
        Group(row, StyleKinds.Fill, _fillOpacity);

        // Text: font, size, plate.
        Group(row, StyleKinds.Text, Chrome.Separator(20));
        _font = new ComboBox { Width = 140, Height = 30, Focusable = false, ToolTip = Strings.Font, VerticalAlignment = VerticalAlignment.Center, ItemsSource = FontList() };
        _font.SelectionChanged += (_, _) => { if (!_updating && _font.SelectedItem is string f) FontPicked?.Invoke(f); };
        Group(row, StyleKinds.Text, _font);
        _fontSize = new ComboBox { Width = 64, Height = 30, Focusable = false, ToolTip = Strings.FontSize, Margin = new Thickness(2, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center, ItemsSource = EditorPreferences.FontSizes };
        _fontSize.SelectionChanged += (_, _) => { if (!_updating && _fontSize.SelectedItem is double size) FontSizePicked?.Invoke(size); };
        Group(row, StyleKinds.Text, _fontSize);
        _plate = IconToggle(Icons.Plate, Strings.Plate);
        _plate.Click += (_, _) => PlateToggled?.Invoke(_plate.IsChecked == true);
        Group(row, StyleKinds.Text, _plate);
        foreach (var (align, icon, tip) in new[]
        {
            (TextAlign.Left, Icons.AlignLeft, Strings.AlignLeft),
            (TextAlign.Center, Icons.AlignCenter, Strings.AlignCenter),
            (TextAlign.Right, Icons.AlignRight, Strings.AlignRight),
        })
        {
            var button = IconToggle(icon, tip);
            button.Click += (_, _) => AlignPicked?.Invoke(align);
            _aligns[align] = button;
            Group(row, StyleKinds.TextAlign, button);
        }

        // Halo (every kind except the highlighter).
        Group(row, StyleKinds.Halo, Chrome.Separator(20));
        _halo = IconToggle(Icons.Halo, Strings.HaloToggle);
        _halo.Click += (_, _) => HaloToggled?.Invoke(_halo.IsChecked == true);
        Group(row, StyleKinds.Halo, _halo);
        _haloWhite = HaloSwatch(ShapeStyle.HaloWhite, Strings.HaloWhite);
        _haloBlack = HaloSwatch(ShapeStyle.HaloBlack, Strings.HaloBlack);
        Group(row, StyleKinds.Halo, _haloWhite);
        Group(row, StyleKinds.Halo, _haloBlack);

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

    /// <summary>"+" pressed: the window opens the colour dialog.</summary>
    public event Action? CustomColorRequested;

    /// <summary>Width in DIP.</summary>
    public event Action<double>? WidthPicked;

    public event Action<LinePattern>? LinePicked;
    public event Action<ArrowHead>? HeadPicked;
    public event Action<bool>? BothEndsToggled;
    public event Action<LeaderEnd>? LeaderEndPicked;
    public event Action<DimensionEnd>? DimensionEndPicked;
    public event Action<FillKind>? FillPicked;

    /// <summary>0–1.</summary>
    public event Action<double>? FillOpacityChanged;

    public event Action<string>? FontPicked;

    /// <summary>Font size in DIP.</summary>
    public event Action<double>? FontSizePicked;

    public event Action<bool>? PlateToggled;
    public event Action<TextAlign>? AlignPicked;
    public event Action<bool>? HaloToggled;
    public event Action<Color32>? HaloColorPicked;
    public event Action? DeleteClicked;

    /// <summary>Shows <paramref name="style"/> (sizes in pixels of a scene with <paramref name="dpiScale"/>) with the groups for <paramref name="kinds"/>.</summary>
    public void Show(ShapeStyle style, double dpiScale, StyleKinds kinds, bool forSelection)
    {
        _updating = true;
        foreach (var (kind, controls) in _groups)
        {
            foreach (var control in controls)
                control.Visibility = kinds.HasFlag(kind) ? Visibility.Visible : Visibility.Collapsed;
        }

        foreach (var (color, button) in _colors)
            button.IsChecked = color == style.Color;
        _currentColorDot.Background = new SolidColorBrush(WpfRenderer.ToColor(style.Color));
        bool custom = !_colors.ContainsKey(style.Color);
        if (custom)
        {
            _customColor = style.Color;
            _customSwatchDot.Background = new SolidColorBrush(WpfRenderer.ToColor(style.Color));
        }
        _customSwatch.Visibility = _customColor is null ? Visibility.Collapsed : Visibility.Visible;
        _customSwatch.IsChecked = custom;
        double widthDip = style.Width / dpiScale;
        foreach (var (width, button) in _widths)
            button.IsChecked = Math.Abs(width - widthDip) < 0.01;
        foreach (var (line, button) in _lines)
            button.IsChecked = line == style.Line;
        // The cloud edge only makes sense on closed shapes (not on the cloud itself).
        _lines[LinePattern.Cloud].Visibility = kinds.HasFlag(StyleKinds.CloudEdge) ? Visibility.Visible : Visibility.Collapsed;
        _lineIcon.Child = Chrome.IconPath(LineIcon(style.Line), null, 20);
        foreach (var (head, button) in _heads)
            button.IsChecked = head == style.Head;
        _bothEnds.IsChecked = style.BothEnds;
        _bothEnds.IsEnabled = style.Head != ArrowHead.None;
        foreach (var (end, button) in _leaderEnds)
            button.IsChecked = end == style.LeaderEnd;
        foreach (var (end, button) in _dimensionEnds)
            button.IsChecked = end == style.DimensionEnd;
        foreach (var (fill, button) in _fills)
            button.IsChecked = fill == style.Fill;
        _fillOpacity.Value = Math.Round(style.FillOpacity * 100);
        _fillOpacity.Visibility = kinds.HasFlag(StyleKinds.Fill) && style.Fill == FillKind.Solid ? Visibility.Visible : Visibility.Collapsed;
        _font.SelectedItem = (_font.ItemsSource as IList<string>)?.FirstOrDefault(f => string.Equals(f, style.FontFamily, StringComparison.OrdinalIgnoreCase));
        double sizeDip = Math.Round(style.FontSize / dpiScale);
        _fontSize.SelectedItem = EditorPreferences.FontSizes.Cast<double?>().FirstOrDefault(s => Math.Abs(s!.Value - sizeDip) < 0.5);
        _plate.IsChecked = style.Plate;
        foreach (var (align, button) in _aligns)
            button.IsChecked = align == style.Align;
        _halo.IsChecked = style.Halo;
        _haloWhite.IsChecked = style.HaloColor == ShapeStyle.HaloWhite;
        _haloBlack.IsChecked = style.HaloColor == ShapeStyle.HaloBlack;
        _haloWhite.IsEnabled = _haloBlack.IsEnabled = style.Halo;
        _delete.Visibility = forSelection ? Visibility.Visible : Visibility.Collapsed;
        View.Visibility = Visibility.Visible;
        _updating = false;
    }

    public void Hide()
    {
        _colorFlyout.IsOpen = false;
        _lineFlyout.IsOpen = false;
        View.Visibility = Visibility.Collapsed;
    }

    private static string LineIcon(LinePattern line) => line switch
    {
        LinePattern.Dashed => Icons.Dashed,
        LinePattern.Dotted => Icons.LineDotted,
        LinePattern.DashArrows => Icons.LineDashArrows,
        LinePattern.Chevrons => Icons.LineChevrons,
        LinePattern.Cloud => Icons.LineCloud,
        _ => Icons.LineSolid,
    };

    private void PickColor(Color32 color)
    {
        _colorFlyout.IsOpen = false;
        ColorPicked?.Invoke(color);
    }

    /// <summary>A short list (SPEC §4): common fonts plus the drafting fonts when installed. No "all fonts" list.</summary>
    private static List<string> FontList()
    {
        var installed = Fonts.SystemFontFamilies.Select(f => f.Source).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string[] wanted = [ShapeStyle.DefaultFont, "Arial", "Times New Roman", "Calibri", "Consolas", "ISOCPEUR", "GOST type A"];
        return wanted.Where(installed.Contains).ToList();
    }

    private void Group(WrapPanel row, StyleKinds kind, FrameworkElement control)
    {
        if (!_groups.TryGetValue(kind, out var list))
            _groups[kind] = list = [];
        list.Add(control);
        row.Children.Add(control);
    }

    private static ToggleButton Toggle(string tip, double width, object content) => new()
    {
        Focusable = false,
        ToolTip = tip,
        Width = width,
        Height = 30,
        Padding = new Thickness(2),
        Margin = new Thickness(0),
        Content = content,
    };

    private static ToggleButton IconToggle(string icon, string tip)
    {
        var button = Chrome.IconToggle(icon, tip, 30);
        button.Height = 30;
        button.Margin = new Thickness(0);
        return button;
    }

    private ToggleButton HaloSwatch(Color32 color, string tip)
    {
        var button = Toggle(tip, 24, new Border
        {
            Width = 12,
            Height = 12,
            CornerRadius = new CornerRadius(6),
            Background = new SolidColorBrush(WpfRenderer.ToColor(color)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(140, 128, 128, 128)),
            BorderThickness = new Thickness(1),
        });
        button.Click += (_, _) => HaloColorPicked?.Invoke(color);
        return button;
    }
}
