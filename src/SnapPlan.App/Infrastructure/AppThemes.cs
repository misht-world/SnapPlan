using System.Windows;
using SnapPlan.Core.Settings;

namespace SnapPlan.App.Infrastructure;

/// <summary>
/// Applies the chosen app theme (Settings: System / Light / Dark) to every SnapPlan window through the Fluent theme,
/// and tells open editors so they repaint what the theme does not cover (the pasteboard around the canvas).
/// </summary>
internal static class AppThemes
{
    private static AppTheme _current = AppTheme.System;

    public static AppTheme Current => _current;

    /// <summary>True when the windows are dark now (for System: when Windows apps use the dark theme).</summary>
    public static bool IsDark => _current switch
    {
        AppTheme.Dark => true,
        AppTheme.Light => false,
        _ => SystemTheme.IsDark,
    };

    public static event Action? Changed;

#pragma warning disable WPF0001 // ThemeMode is marked experimental in .NET 9/10.
    public static void Apply(AppTheme theme)
    {
        _current = theme;
        if (Application.Current is { } app)
        {
            app.ThemeMode = theme switch
            {
                AppTheme.Light => ThemeMode.Light,
                AppTheme.Dark => ThemeMode.Dark,
                _ => ThemeMode.System,
            };
        }
        Changed?.Invoke();
    }
#pragma warning restore WPF0001
}
