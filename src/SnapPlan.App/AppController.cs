using System.ComponentModel;
using System.Diagnostics;
using SnapPlan.App.Editor;
using SnapPlan.App.Infrastructure;
using SnapPlan.App.Overlay;
using SnapPlan.App.Tray;
using SnapPlan.Core.Input;
using SnapPlan.Core.Model;
using SnapPlan.Core.Settings;

namespace SnapPlan.App;

internal enum CaptureSource
{
    Hotkey,
    TrayMenu,
    SecondInstance,
}

/// <summary>Wires settings, hotkey, tray, overlays and editors together. Lives for the whole app lifetime on the UI thread.</summary>
internal sealed class AppController(Action exit) : IDisposable
{
    /// <summary>Lets the tray menu fade out before the screen is captured.</summary>
    private static readonly TimeSpan TrayMenuCloseDelay = TimeSpan.FromMilliseconds(250);

    private readonly SettingsStore _store = new(AppPaths.SettingsFile);
    private HotkeyManager? _hotkey;
    private TrayIcon? _tray;
    private OverlayController? _overlays;
    private EditorManager? _editors;
    private AppSettings _settings = new();

    public void Start()
    {
        _tray = new TrayIcon(
            capture: () => RequestCapture(CaptureSource.TrayMenu),
            openSettings: OpenSettings,
            reloadSettings: () => ApplySettings(isReload: true),
            exit: Exit);

        _editors = new EditorManager(
            background: () => _settings.CanvasBackgroundOrDefault,
            rememberBackground: RememberBackground,
            warn: message => _tray.ShowWarning(message));

        _overlays = new OverlayController(warn: message => _tray.ShowWarning(message));
        _overlays.CaptureCompleted += area => _editors.Open(area);
        _overlays.Initialize();

        _hotkey = new HotkeyManager();
        _hotkey.Pressed += () => RequestCapture(CaptureSource.Hotkey);

        ApplySettings(isReload: false);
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

    private void RememberBackground(CanvasBackground background)
    {
        if (_settings.CanvasBackgroundOrDefault == background)
            return;
        _settings = _settings with { CanvasBackground = background.ToString() };
        try
        {
            _store.Save(_settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Could not save settings", ex);
        }
    }

    public void Dispose()
    {
        _hotkey?.Dispose();
        _overlays?.Dispose();
        _tray?.Dispose();
    }

    private void ApplySettings(bool isReload)
    {
        var settings = LoadSettings();
        _settings = settings;

        if (!Hotkey.TryParse(settings.Hotkey, out var hotkey))
        {
            hotkey = Hotkey.Default;
            _tray!.ShowWarning(Strings.HotkeyInvalid(settings.Hotkey, hotkey.Value.ToString()));
        }

        var text = hotkey.Value.ToString();
        _tray!.SetToolTip(Strings.TrayToolTip(text));
        if (!_hotkey!.Register(hotkey.Value))
            _tray.ShowWarning(Strings.HotkeyInUse(text));
        else if (isReload)
            _tray.ShowInfo(Strings.HotkeyReloaded(text));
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

    private void OpenSettings()
    {
        try
        {
            if (!File.Exists(_store.FilePath))
                _store.Save(new AppSettings());
            Process.Start(new ProcessStartInfo(_store.FilePath) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            // No app is associated with .json: fall back to Notepad.
            Process.Start(new ProcessStartInfo("notepad.exe", $"\"{_store.FilePath}\"") { UseShellExecute = true });
        }
    }
}
