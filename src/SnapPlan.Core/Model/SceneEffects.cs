namespace SnapPlan.Core.Model;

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
