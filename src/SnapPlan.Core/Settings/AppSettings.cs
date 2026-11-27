namespace SnapPlan.Core.Settings;

/// <summary>
/// User settings persisted to settings.json. Kept deliberately small: anything the user
/// does not need to tune is a constant in code. Remembered values are added as features
/// arrive (last style, halo, sketch, fade intensity in M2b).
/// </summary>
public sealed record AppSettings
{
    public const int CurrentVersion = 1;

    public int Version { get; init; } = CurrentVersion;

    /// <summary>Global capture hotkey in text form, e.g. "Ctrl+Shift+W".</summary>
    public string Hotkey { get; init; } = Input.Hotkey.Default.ToString();

    /// <summary>Last chosen canvas background preset (a <see cref="Model.CanvasBackground"/> name).</summary>
    public string CanvasBackground { get; init; } = nameof(Model.CanvasBackground.White);

    public Model.CanvasBackground CanvasBackgroundOrDefault =>
        Enum.TryParse<Model.CanvasBackground>(CanvasBackground, ignoreCase: true, out var bg) && Enum.IsDefined(bg)
            ? bg
            : Model.CanvasBackground.White;
}
