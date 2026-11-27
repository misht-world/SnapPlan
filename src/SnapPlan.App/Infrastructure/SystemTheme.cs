using Microsoft.Win32;

namespace SnapPlan.App.Infrastructure;

internal static class SystemTheme
{
    /// <summary>True when Windows apps use the dark theme.</summary>
    public static bool IsDark
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                return key?.GetValue("AppsUseLightTheme") is int light && light == 0;
            }
            catch (System.Security.SecurityException)
            {
                return false;
            }
        }
    }
}
