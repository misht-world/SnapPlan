namespace SnapPlan.Core.Model;

/// <summary>Scene-wide halo switch (SPEC §4): an outline in <see cref="Color"/> under every shape.</summary>
public sealed record HaloSettings(bool Enabled, Color32 Color)
{
    public static readonly Color32 White = Color32.FromHex("#FFFFFF");
    public static readonly Color32 Black = Color32.FromHex("#000000");

    /// <summary>Extra width on each side of the stroke, in DIP (SPEC §4: w = 2 px, constant).</summary>
    public const double WidthDip = 2;

    public static HaloSettings Default { get; } = new(Enabled: true, White);
}

/// <summary>
/// Faded screenshot (SPEC §4а): a white veil of <see cref="Intensity"/> (0–0.8) and/or grayscale,
/// applied to the screenshot only, never to the expanded canvas.
/// </summary>
public sealed record FadeSettings(bool Enabled, double Intensity, bool Grayscale)
{
    public const double MaxIntensity = 0.8;
    public const double DefaultIntensity = 0.4;

    public static FadeSettings Default { get; } = new(Enabled: false, DefaultIntensity, Grayscale: false);

    public FadeSettings Normalized() => this with { Intensity = Math.Clamp(Intensity, 0, MaxIntensity) };
}
