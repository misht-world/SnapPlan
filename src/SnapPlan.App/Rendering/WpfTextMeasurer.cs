using System.Globalization;
using System.Windows;
using System.Windows.Media;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Rendering;

namespace SnapPlan.App.Rendering;

/// <summary>Measures text exactly as <see cref="WpfRenderer"/> draws it (same <see cref="FormattedText"/> setup).</summary>
internal sealed class WpfTextMeasurer : ITextMeasurer
{
    public static WpfTextMeasurer Instance { get; } = new();

    public SizeD Measure(string text, string fontFamily, double fontSize)
    {
        var formatted = Format(text, fontFamily, fontSize, Brushes.Black);
        return new SizeD(formatted.WidthIncludingTrailingWhitespace, formatted.Height);
    }

    /// <summary>
    /// One scene unit per pixel (pixelsPerDip = 1): sizes are image pixels, the view transform scales them.
    /// </summary>
    public static FormattedText Format(string text, string fontFamily, double fontSize, Brush brush) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily(fontFamily), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
            Math.Max(1, fontSize), brush, pixelsPerDip: 1.0);
}
