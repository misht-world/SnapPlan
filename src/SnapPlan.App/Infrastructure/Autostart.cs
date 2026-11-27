using Microsoft.Win32;

namespace SnapPlan.App.Infrastructure;

/// <summary>
/// "Start with Windows" (SPEC §2): a value under HKCU\…\Run for the current user (no admin rights).
/// The registry itself is the source of truth, so there is no copy in settings.json.
/// </summary>
internal static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "SnapPlan";

    public static bool IsEnabled
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey);
                return key?.GetValue(ValueName) is string command && command.Contains(ExePath, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
            {
                Log.Warn("Could not read autostart", ex);
                return false;
            }
        }
    }

    /// <summary>Turns autostart on or off. Returns false (and logs) when the registry refused.</summary>
    public static bool Set(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
            if (enabled)
                key.SetValue(ValueName, $"\"{ExePath}\"");
            else
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            Log.Info($"Autostart {(enabled ? "on" : "off")}: {ExePath}");
            return true;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            Log.Warn("Could not change autostart", ex);
            return false;
        }
    }

    /// <summary>The running executable (the single-file exe in a release).</summary>
    private static string ExePath => Environment.ProcessPath ?? AppContext.BaseDirectory;
}
