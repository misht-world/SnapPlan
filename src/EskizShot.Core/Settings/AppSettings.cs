namespace EskizShot.Core.Settings;

/// <summary>
/// User settings persisted to settings.json. Kept deliberately small: anything the user
/// does not need to tune is a constant in code. Later milestones add remembered values
/// (last style, halo, sketch, dim intensity).
/// </summary>
public sealed record AppSettings
{
    public const int CurrentVersion = 1;

    public int Version { get; init; } = CurrentVersion;

    /// <summary>Global capture hotkey in text form, e.g. "Ctrl+Shift+W".</summary>
    public string Hotkey { get; init; } = Input.Hotkey.Default.ToString();
}
