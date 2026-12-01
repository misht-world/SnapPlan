using System.Diagnostics;
using SnapPlan.App.Editor;
using SnapPlan.App.Infrastructure;
using SnapPlan.App.Overlay;
using SnapPlan.App.Settings;
using SnapPlan.App.Tray;
using SnapPlan.Core.Input;
using SnapPlan.Core.Settings;

namespace SnapPlan.App;

internal enum CaptureSource
{
    Hotkey,
    TrayMenu,
    SecondInstance,
}

/// <summary>Wires settings, hotkey, tray, overlays and editors together. Lives for the whole app lifetime on the UI thread.</summary>
internal sealed class AppController(Action exit) : IDisposable, ISettingsHost
{
    /// <summary>Lets the tray menu fade out before the screen is captured.</summary>
    private static readonly TimeSpan TrayMenuCloseDelay = TimeSpan.FromMilliseconds(250);

    private readonly SettingsStore _store = new(AppPaths.SettingsFile);
    private HotkeyManager? _hotkey;
    private TrayIcon? _tray;
    private OverlayController? _overlays;
    private EditorManager? _editors;
    private AppSettings _settings = new();
    private Hotkey _currentHotkey = Hotkey.Default;
    private SettingsWindow? _settingsWindow;

    public void Start()
    {
        _tray = new TrayIcon(
            capture: () => RequestCapture(CaptureSource.TrayMenu),
            openSettings: ShowSettings,
            exit: Exit);

        _editors = new EditorManager(
            preferences: () => _settings.ToPreferences(),
            remember: RememberPreferences,
            warn: message => _tray.ShowWarning(message));

        _overlays = new OverlayController(warn: message => _tray.ShowWarning(message));
        _overlays.CaptureCompleted += area => _editors.Open(area);
        _overlays.Initialize();

        _hotkey = new HotkeyManager();
        _hotkey.Pressed += () => RequestCapture(CaptureSource.Hotkey);

        ApplySettings();
    }

    public async void RequestCapture(CaptureSource source)
    {
        long requestedAt = Stopwatch.GetTimestamp();
        Log.Info($"Capture requested ({source})");
        if (source == CaptureSource.TrayMenu)
        {
            await Task.Delay(TrayMenuCloseDelay);
            requestedAt = Stopwatch.GetTimestamp();
        }
        _overlays?.Open(requestedAt);
    }

    private void Exit()
    {
        if (_editors is not null && !_editors.ConfirmExit())
            return;
        _editors?.CloseAll();
        exit();
    }

    private void RememberPreferences(EditorPreferences preferences)
    {
        var updated = _settings.WithPreferences(preferences);
        if (updated == _settings)
            return;
        Save(updated);
    }

    public void Dispose()
    {
        _hotkey?.Dispose();
        _overlays?.Dispose();
        _tray?.Dispose();
    }

    private void ApplySettings()
    {
        var settings = LoadSettings();
        _settings = settings;
        AppThemes.Apply(settings.ThemeOrDefault);

        if (!Hotkey.TryParse(settings.Hotkey, out var hotkey))
        {
            hotkey = Hotkey.Default;
            _tray!.ShowWarning(Strings.HotkeyInvalid(settings.Hotkey, hotkey.Value.ToString()));
        }

        _currentHotkey = hotkey.Value;
        var text = hotkey.Value.ToString();
        _tray!.SetToolTip(Strings.TrayToolTip(text));
        if (!_hotkey!.Register(hotkey.Value))
            _tray.ShowWarning(Strings.HotkeyInUse(text));
    }

    // ---------- Settings window (ISettingsHost) ----------

    private void ShowSettings()
    {
        if (_settingsWindow is { IsLoaded: true })
        {
            _settingsWindow.Activate();
            return;
        }
        _settingsWindow = new SettingsWindow(this);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    public Hotkey CurrentHotkey => _currentHotkey;

    public string SettingsFile => _store.FilePath;

    public bool TrySetHotkey(Hotkey hotkey)
    {
        if (!_hotkey!.Register(hotkey))
        {
            _hotkey.Register(_currentHotkey); // keep the old one working
            return false;
        }
        _currentHotkey = hotkey;
        _tray!.SetToolTip(Strings.TrayToolTip(hotkey.ToString()));
        Save(_settings with { Hotkey = hotkey.ToString() });
        return true;
    }

    public void SuspendHotkey(bool suspended)
    {
        if (suspended)
            _hotkey!.Unregister();
        else
            _hotkey!.Register(_currentHotkey);
    }

    public void ResetRememberedStyles() => Save(new AppSettings { Hotkey = _settings.Hotkey, Theme = _settings.Theme });

    public AppTheme Theme => _settings.ThemeOrDefault;

    public void SetTheme(AppTheme theme)
    {
        AppThemes.Apply(theme);
        Save(_settings with { Theme = theme.ToString() });
    }

    private void Save(AppSettings settings)
    {
        _settings = settings;
        try
        {
            _store.Save(_settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Could not save settings", ex);
        }
    }

    private AppSettings LoadSettings()
    {
        try
        {
            var result = _store.Load();
            Log.Info($"Settings: {result.Status}, {_store.FilePath}");
            if (result.Status == SettingsLoadStatus.RecoveredFromCorrupt)
                _tray!.ShowWarning(Strings.SettingsRecovered);
            return result.Settings;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Could not load settings", ex);
            _tray!.ShowWarning(Strings.SettingsUnreadable);
            return new AppSettings();
        }
    }
}
