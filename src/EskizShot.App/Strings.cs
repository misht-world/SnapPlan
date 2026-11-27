namespace EskizShot.App;

/// <summary>All user-visible UI text, in one place.</summary>
internal static class Strings
{
    public const string AppName = "EskizShot";

    public const string MenuCapture = "Capture";
    public const string MenuOpenSettings = "Open settings";
    public const string MenuReloadSettings = "Reload settings";
    public const string MenuExit = "Exit";

    public static string TrayToolTip(string hotkey) => $"EskizShot — {hotkey}";

    public const string CaptureNotImplemented = "Hotkey works. Screen capture is not implemented yet.";

    public static string HotkeyInUse(string hotkey) =>
        $"{hotkey} is already used by another app. Change \"hotkey\" in settings, then choose Reload settings.";

    public static string HotkeyInvalid(string text, string fallback) =>
        $"Hotkey \"{text}\" in settings is not valid. Using {fallback}.";

    public static string HotkeyReloaded(string hotkey) => $"Settings reloaded. Hotkey: {hotkey}";

    public const string SettingsRecovered =
        "Settings file was damaged. A copy was saved as settings.bad.json and defaults were restored.";

    public const string SettingsUnreadable = "Could not read settings. Using defaults.";
}
