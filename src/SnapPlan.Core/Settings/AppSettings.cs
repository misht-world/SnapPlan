using SnapPlan.Core.Geometry;
using SnapPlan.Core.Model;

namespace SnapPlan.Core.Settings;

/// <summary>Look of SnapPlan's windows (SPEC §4в): follow Windows, or always light / dark.</summary>
public enum AppTheme
{
    System,
    Light,
    Dark,
}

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

    /// <summary>Window theme: System, Light or Dark (<see cref="AppTheme"/>).</summary>
    public string Theme { get; init; } = nameof(AppTheme.System);

    [System.Text.Json.Serialization.JsonIgnore]
    public AppTheme ThemeOrDefault =>
        Enum.TryParse<AppTheme>(Theme, ignoreCase: true, out var theme) && Enum.IsDefined(theme) ? theme : AppTheme.System;

    // --- Remembered by the editor ---

    /// <summary>Canvas background preset name (<see cref="Model.CanvasBackground"/>).</summary>
    public string CanvasBackground { get; init; } = nameof(Model.CanvasBackground.White);

    /// <summary>Remembered style per kind of mark (keys: <see cref="ShapeKind"/> names).</summary>
    public Dictionary<string, StyleSettings> Styles { get; init; } = [];

    /// <summary>Last arrow bend: mid point along (U) and across (V) the chord, as fractions of its length.</summary>
    public double ArrowBendU { get; init; } = EditorPreferences.StraightBend.X;

    public double ArrowBendV { get; init; } = EditorPreferences.StraightBend.Y;

    public double FadeIntensity { get; init; } = FadeSettings.DefaultIntensity;

    public bool FadeGrayscale { get; init; }

    /// <summary>Sketch (hand-drawn) look for new captures.</summary>
    public bool Sketch { get; init; }

    /// <summary>Folder of the last "Save as", or null.</summary>
    public string? SaveFolder { get; init; }

    public bool RotationCrop { get; init; }

    public bool ShowNorth { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public Model.CanvasBackground CanvasBackgroundOrDefault =>
        Enum.TryParse<Model.CanvasBackground>(CanvasBackground, ignoreCase: true, out var bg) && Enum.IsDefined(bg)
            ? bg
            : Model.CanvasBackground.White;

    public EditorPreferences ToPreferences()
    {
        var styles = new Dictionary<ShapeKind, StyleDip>();
        foreach (var (name, settings) in Styles)
        {
            if (Enum.TryParse<ShapeKind>(name, ignoreCase: true, out var kind) && Enum.IsDefined(kind) && settings is not null)
                styles[kind] = settings.ToStyleDip();
        }
        static double Finite(double v, double fallback, double max) => double.IsFinite(v) ? Math.Clamp(v, -max, max) : fallback;
        return new EditorPreferences(
            CanvasBackgroundOrDefault,
            styles,
            Math.Clamp(double.IsFinite(FadeIntensity) ? FadeIntensity : FadeSettings.DefaultIntensity, 0, FadeSettings.MaxIntensity),
            FadeGrayscale,
            Sketch,
            new PointD(Finite(ArrowBendU, 0.5, 2), Finite(ArrowBendV, 0, 2)))
        {
            SaveFolder = string.IsNullOrWhiteSpace(SaveFolder) ? null : SaveFolder,
            RotationCrop = RotationCrop,
            ShowNorth = ShowNorth,
        };
    }

    /// <summary>Value equality, including the per-kind style dictionary's contents.</summary>
    public bool Equals(AppSettings? other) =>
        other is not null
        && Version == other.Version
        && Hotkey == other.Hotkey
        && Theme == other.Theme
        && CanvasBackground == other.CanvasBackground
        && ArrowBendU.Equals(other.ArrowBendU)
        && ArrowBendV.Equals(other.ArrowBendV)
        && FadeIntensity.Equals(other.FadeIntensity)
        && FadeGrayscale == other.FadeGrayscale
        && Sketch == other.Sketch
        && SaveFolder == other.SaveFolder
        && RotationCrop == other.RotationCrop
        && ShowNorth == other.ShowNorth
        && Styles.Count == other.Styles.Count
        && Styles.All(s => other.Styles.TryGetValue(s.Key, out var o) && Equals(s.Value, o));

    public override int GetHashCode() => HashCode.Combine(Version, Hotkey, CanvasBackground, FadeIntensity, Sketch, Styles.Count);

    public AppSettings WithPreferences(EditorPreferences p) => this with
    {
        CanvasBackground = p.Background.ToString(),
        Styles = p.Styles.ToDictionary(s => s.Key.ToString(), s => StyleSettings.From(s.Value)),
        ArrowBendU = Math.Round(p.ArrowBend.X, 4),
        ArrowBendV = Math.Round(p.ArrowBend.Y, 4),
        FadeIntensity = Math.Round(p.FadeIntensity, 2),
        FadeGrayscale = p.FadeGrayscale,
        Sketch = p.Sketch,
        SaveFolder = p.SaveFolder,
        RotationCrop = p.RotationCrop,
        ShowNorth = p.ShowNorth,
    };
}

/// <summary>One remembered style in settings.json (sizes in DIP); invalid values fall back to the defaults.</summary>
public sealed record StyleSettings
{
    private static readonly StyleDip D = StyleDip.Default;

    public string Color { get; init; } = D.Color.ToString();
    public double Width { get; init; } = D.WidthDip;
    /// <summary>Line type (<see cref="LinePattern"/>).</summary>
    public string? Line { get; init; }

    /// <summary>Line type of settings written before v1.3 (true = dashed); read only, never written.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Dashed { get; init; }
    public bool Halo { get; init; } = D.Halo;
    public string HaloColor { get; init; } = D.HaloColor.ToString();
    public string ArrowHead { get; init; } = D.Head.ToString();
    public bool BothEnds { get; init; }
    public string FontFamily { get; init; } = D.FontFamily;
    public double FontSize { get; init; } = D.FontSizeDip;
    public bool Plate { get; init; } = D.Plate;
    public string LeaderEnd { get; init; } = D.LeaderEnd.ToString();
    public string Fill { get; init; } = D.Fill.ToString();
    public double FillOpacity { get; init; } = D.FillOpacity;
    public string DimensionEnd { get; init; } = D.DimensionEnd.ToString();
    public string Align { get; init; } = D.Align.ToString();

    public static StyleSettings From(StyleDip s) => new()
    {
        Color = s.Color.ToString(),
        Width = s.WidthDip,
        Line = s.Line.ToString(),
        Halo = s.Halo,
        HaloColor = s.HaloColor.ToString(),
        ArrowHead = s.Head.ToString(),
        BothEnds = s.BothEnds,
        FontFamily = s.FontFamily,
        FontSize = s.FontSizeDip,
        Plate = s.Plate,
        LeaderEnd = s.LeaderEnd.ToString(),
        Fill = s.Fill.ToString(),
        FillOpacity = Math.Round(s.FillOpacity, 2),
        DimensionEnd = s.DimensionEnd.ToString(),
        Align = s.Align.ToString(),
    };

    public StyleDip ToStyleDip() => new(
        ParseColor(Color, D.Color),
        EditorPreferences.Widths.Contains(Width) || HighlighterShape.WidthsDip.Contains(Width) ? Width : D.WidthDip,
        Line is null ? (Dashed ? LinePattern.Dashed : D.Line) : ParseEnum(Line, D.Line),
        Halo,
        ParseColor(HaloColor, D.HaloColor),
        ParseEnum(ArrowHead, D.Head),
        BothEnds,
        string.IsNullOrWhiteSpace(FontFamily) ? D.FontFamily : FontFamily.Trim(),
        double.IsFinite(FontSize) && FontSize is >= 6 and <= 200 ? FontSize : D.FontSizeDip,
        Plate,
        ParseEnum(LeaderEnd, D.LeaderEnd),
        ParseEnum(Fill, D.Fill),
        double.IsFinite(FillOpacity) ? Math.Clamp(FillOpacity, 0, 1) : D.FillOpacity,
        ParseEnum(DimensionEnd, D.DimensionEnd),
        ParseEnum(Align, D.Align));

    private static T ParseEnum<T>(string? text, T fallback) where T : struct, Enum =>
        Enum.TryParse<T>(text, ignoreCase: true, out var value) && Enum.IsDefined(value) ? value : fallback;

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
