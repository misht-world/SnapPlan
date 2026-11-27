using SnapPlan.Core.Model;

namespace SnapPlan.Core.Settings;

/// <summary>
/// User settings persisted to settings.json. Kept deliberately small: anything the user does not need
/// to tune is a constant in code. Most fields are remembered automatically by the editor.
/// Values are stored as plain strings/numbers so a hand-edited file stays readable; invalid values fall back to defaults.
/// </summary>
public sealed record AppSettings
{
    public const int CurrentVersion = 1;

    public int Version { get; init; } = CurrentVersion;

    /// <summary>Global capture hotkey in text form, e.g. "Ctrl+Shift+W".</summary>
    public string Hotkey { get; init; } = Input.Hotkey.Default.ToString();

    // --- Remembered by the editor ---

    /// <summary>Canvas background preset name (<see cref="Model.CanvasBackground"/>).</summary>
    public string CanvasBackground { get; init; } = nameof(Model.CanvasBackground.White);

    public string StyleColor { get; init; } = ShapeStyle.DefaultColor.ToString();

    public double StyleWidth { get; init; } = ShapeStyle.DefaultWidthDip;

    public bool StyleDashed { get; init; }

    public bool HaloEnabled { get; init; } = true;

    public string HaloColor { get; init; } = ShapeStyle.HaloWhite.ToString();

    public double FadeIntensity { get; init; } = FadeSettings.DefaultIntensity;

    /// <summary>Arrowhead kind name (<see cref="Model.ArrowHead"/>).</summary>
    public string ArrowHead { get; init; } = nameof(Model.ArrowHead.Filled);

    public bool ArrowBothEnds { get; init; }

    public bool FadeGrayscale { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public Model.CanvasBackground CanvasBackgroundOrDefault =>
        Enum.TryParse<Model.CanvasBackground>(CanvasBackground, ignoreCase: true, out var bg) && Enum.IsDefined(bg)
            ? bg
            : Model.CanvasBackground.White;

    public EditorPreferences ToPreferences()
    {
        var d = EditorPreferences.Default;
        return new EditorPreferences(
            CanvasBackgroundOrDefault,
            ParseColor(StyleColor, d.Color),
            EditorPreferences.Widths.Contains(StyleWidth) ? StyleWidth : d.WidthDip,
            StyleDashed,
            HaloEnabled,
            ParseColor(HaloColor, d.HaloColor),
            Math.Clamp(double.IsFinite(FadeIntensity) ? FadeIntensity : d.FadeIntensity, 0, FadeSettings.MaxIntensity),
            FadeGrayscale,
            Enum.TryParse<Model.ArrowHead>(ArrowHead, ignoreCase: true, out var head) && Enum.IsDefined(head) ? head : d.Head,
            ArrowBothEnds);
    }

    public AppSettings WithPreferences(EditorPreferences p) => this with
    {
        CanvasBackground = p.Background.ToString(),
        StyleColor = p.Color.ToString(),
        StyleWidth = p.WidthDip,
        StyleDashed = p.Dashed,
        HaloEnabled = p.Halo,
        HaloColor = p.HaloColor.ToString(),
        FadeIntensity = Math.Round(p.FadeIntensity, 2),
        FadeGrayscale = p.FadeGrayscale,
        ArrowHead = p.Head.ToString(),
        ArrowBothEnds = p.BothEnds,
    };

    private static Color32 ParseColor(string? text, Color32 fallback)
    {
        try
        {
            return string.IsNullOrWhiteSpace(text) ? fallback : Color32.FromHex(text.Trim());
        }
        catch (FormatException)
        {
            return fallback;
        }
        catch (OverflowException)
        {
            return fallback;
        }
    }
}
