using System.ComponentModel;
using System.Diagnostics;
using EskizShot.App.Infrastructure;
using EskizShot.App.Tray;
using EskizShot.Core.Input;
using EskizShot.Core.Settings;

namespace EskizShot.App;

internal enum CaptureSource
{
    Hotkey,
    TrayMenu,
    SecondInstance,
}

/// <summary>Wires settings, hotkey and tray together. Lives for the whole app lifetime on the UI thread.</summary>
internal sealed class AppController(Action exit) : IDisposable
{
    private readonly SettingsStore _store = new(AppPaths.SettingsFile);
    private HotkeyManager? _hotkey;
    private TrayIcon? _tray;

    public void Start()
    {
        _tray = new TrayIcon(
            capture: () => RequestCapture(CaptureSource.TrayMenu),
            openSettings: OpenSettings,
            reloadSettings: () => ApplySettings(isReload: true),
            exit: exit);

        _hotkey = new HotkeyManager();
        _hotkey.Pressed += () => RequestCapture(CaptureSource.Hotkey);

        ApplySettings(isReload: false);
    }

    public void RequestCapture(CaptureSource source)
    {
        Log.Info($"Capture requested ({source})");
        _tray?.ShowInfo(Strings.CaptureNotImplemented);
    }

    public void Dispose()
    {
        _hotkey?.Dispose();
        _tray?.Dispose();
    }

    private void ApplySettings(bool isReload)
    {
        var settings = LoadSettings();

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
