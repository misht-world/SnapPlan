using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using WpfPath = System.Windows.Shapes.Path;

namespace SnapPlan.App.Editor;

/// <summary>Small builders for the editor's floating chrome (toolbar, chips, style panel), in the Fluent theme.</summary>
internal static class Chrome
{
    public static readonly Color Accent = Color.FromRgb(0xC4, 0x29, 0x1D);

    /// <summary>A floating card: themed background, border and shadow.</summary>
    public static Border Card(UIElement content, double radius = 8)
    {
        var border = new Border
        {
            Child = content,
            Padding = new Thickness(4),
            CornerRadius = new CornerRadius(radius),
            BorderThickness = new Thickness(1),
            Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 3, Opacity = 0.18 },
        };
        // Fluent theme brushes (ThemeMode=System), so the chrome follows light/dark like the controls inside it.
        border.SetResourceReference(Border.BackgroundProperty, "SolidBackgroundFillColorTertiaryBrush");
        border.SetResourceReference(Border.BorderBrushProperty, "SurfaceStrokeColorDefaultBrush");
        border.SetResourceReference(TextElement.ForegroundProperty, "TextFillColorPrimaryBrush");
        return border;
    }

    public static Border Floating(UIElement content, HorizontalAlignment h, VerticalAlignment v, Thickness margin, double radius = 8)
    {
        var card = Card(content, radius);
        card.HorizontalAlignment = h;
        card.VerticalAlignment = v;
        card.Margin = margin;
        return card;
    }

    public static ToggleButton IconToggle(string icon, string tip, double size = 38) => new()
    {
        Focusable = false,
        ToolTip = tip,
        Width = size,
        Height = size,
        Padding = new Thickness(0),
        Margin = new Thickness(1, 0, 1, 0),
        Content = IconPath(icon, null, 20),
    };

    public static Button IconButton(string icon, string tip, double width = 38, double height = 38, double iconSize = 18) => new()
    {
        Focusable = false,
        ToolTip = tip,
        Width = width,
        Height = height,
        Padding = new Thickness(0),
        Background = Brushes.Transparent,
        BorderThickness = new Thickness(0),
        Content = IconPath(icon, null, iconSize),
    };

    /// <summary>A narrow ▾ button that opens a flyout next to a toolbar toggle.</summary>
    public static Button Chevron(string tip) => new()
    {
        Focusable = false,
        ToolTip = tip,
        Width = 16,
        Height = 38,
        Padding = new Thickness(0),
        Margin = new Thickness(-2, 0, 2, 0),
        Background = Brushes.Transparent,
        BorderThickness = new Thickness(0),
        Content = IconPath("M7 10l5 5 5-5", null, 14),
    };

    public static WpfPath IconPath(string data, Brush? stroke, double size)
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
            path.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding(nameof(Control.Foreground))
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Control), 1),
            });
        return path;
    }

    public static Rectangle Separator(double height = 24) => new()
    {
        Width = 1,
        Height = height,
        Margin = new Thickness(6, 0, 6, 0),
        Fill = new SolidColorBrush(Color.FromArgb(60, 128, 128, 128)),
    };

    /// <summary>A flyout that closes when clicking elsewhere, anchored under <paramref name="target"/>.</summary>
    public static Popup Flyout(UIElement target, UIElement content) => new()
    {
        PlacementTarget = target,
        Placement = PlacementMode.Bottom,
        VerticalOffset = 6,
        StaysOpen = false,
        AllowsTransparency = true,
        PopupAnimation = PopupAnimation.Fade,
        Child = new Border { Padding = new Thickness(8), Child = Card(content) },
    };
}
