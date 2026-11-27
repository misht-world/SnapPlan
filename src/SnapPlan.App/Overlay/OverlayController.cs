using System.Diagnostics;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using SnapPlan.App.Capture;
using SnapPlan.App.Export;
using SnapPlan.App.Infrastructure;

namespace SnapPlan.App.Overlay;

/// <summary>
/// Owns one <see cref="OverlayWindow"/> per monitor and runs a capture session:
/// capture → show (cloaked until rendered) → select → copy with a white flash → hide.
/// UI thread only.
/// </summary>
internal sealed class OverlayController(Action<string> warn) : IDisposable
{
    private enum State { Closed, Opening, Open, Copying }

    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private List<OverlayWindow> _windows = [];
    private IReadOnlyList<MonitorInfo> _monitors = [];
    private State _state;

    public void Initialize()
    {
        Rebuild(Monitors.GetAll(), warm: true);
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    /// <summary>Starts a capture session. <paramref name="requestedAt"/> is a <see cref="Stopwatch"/> timestamp for timing.</summary>
    public void Open(long requestedAt)
    {
        if (_state != State.Closed)
            return; // Hotkey pressed again while the overlay is up.
        _state = State.Opening;

        try
        {
            var monitors = Monitors.GetAll();
            if (!Monitors.SameLayout(monitors, _monitors))
            {
                Log.Info("Monitor layout changed, recreating overlays");
                Rebuild(monitors, warm: false);
            }

            var shots = monitors.Select(m => ScreenCapture.Capture(m.Bounds)).ToList();
            var captured = Stopwatch.GetElapsedTime(requestedAt);

            for (int i = 0; i < _windows.Count; i++)
            {
                _windows[i].Prepare(shots[i]);
                _windows[i].ShowCloaked();
            }

            AfterNextRender(() =>
            {
                foreach (var w in _windows)
                    w.Uncloak();
                _windows[Monitors.IndexUnderCursor(_monitors)].ActivateForInput();
                _state = State.Open;
                Log.Info($"Overlay shown in {Stopwatch.GetElapsedTime(requestedAt).TotalMilliseconds:F0} ms " +
                         $"(capture {captured.TotalMilliseconds:F0} ms, {_windows.Count} monitor(s))");
            });
        }
        catch (Exception ex)
        {
            Log.Error("Capture failed", ex);
            warn(Strings.CaptureFailed);
            Close();
        }
    }

    public void Dispose()
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        foreach (var w in _windows)
            w.Destroy();
        _windows.Clear();
    }

    private void Close()
    {
        foreach (var w in _windows)
            w.Conceal();
        _state = State.Closed;
        HideAfterRender(_windows);
    }

    /// <summary>
    /// Hides concealed windows once the empty frame is rendered, then frees the screenshots: they can be
    /// hundreds of MB of native memory and should go now, not "eventually".
    /// </summary>
    private void HideAfterRender(List<OverlayWindow> windows) => AfterNextRender(() =>
    {
        if (_state != State.Closed || windows != _windows)
            return; // A new session started (or windows were rebuilt) in the meantime.
        foreach (var w in windows)
            w.Hide();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    });

    private async void Copy()
    {
        var window = _windows.FirstOrDefault(w => w.Editor.Selection is not null && !w.Editor.IsDragging);
        if (window?.Image is not BitmapSource image)
            return; // No frame: Ctrl+C / Enter do nothing.

        _state = State.Copying;
        var area = window.Editor.Selection!.Value;
        var started = Stopwatch.GetTimestamp();
        try
        {
            var flashed = new TaskCompletionSource();
            window.Flash(() => flashed.TrySetResult());
            var export = Task.Run(() => ImageExporter.Export(image, area));
            await Task.WhenAll(export, flashed.Task);

            if (ClipboardWriter.TrySetImage(window.Handle, export.Result))
                Log.Info($"Copied {area.Width}x{area.Height} in {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0} ms");
            else
                warn(Strings.CopyFailed);
        }
        catch (Exception ex)
        {
            Log.Error("Copy failed", ex);
            warn(Strings.CopyFailed);
        }
        finally
        {
            Close();
        }
    }

    private void OnKeyPressed(OverlayWindow sender, KeyEventArgs e)
    {
        e.Handled = true;
        if (_state != State.Open)
            return;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        int step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10 : 1;
        switch (key)
        {
            case Key.Escape: Close(); break;
            case Key.Enter: Copy(); break;
            case Key.C when ctrl: Copy(); break;
            case Key.Left: Nudge(-step, 0); break;
            case Key.Right: Nudge(step, 0); break;
            case Key.Up: Nudge(0, -step); break;
            case Key.Down: Nudge(0, step); break;
            default: e.Handled = false; break;
        }
    }

    private void Nudge(int dx, int dy) =>
        _windows.FirstOrDefault(w => w.Editor.Selection is not null)?.Nudge(dx, dy);

    private void OnSelectionChanged(OverlayWindow sender)
    {
        // Selection lives on one monitor only.
        foreach (var w in _windows)
        {
            if (w != sender)
                w.ClearSelection();
        }
    }

    private void OnCloseRequested()
    {
        if (_state == State.Open)
            Close();
    }

    private void Rebuild(IReadOnlyList<MonitorInfo> monitors, bool warm)
    {
        foreach (var w in _windows)
            w.Destroy();

        _monitors = monitors;
        _windows = monitors.Select(m =>
        {
            var w = new OverlayWindow(m);
            w.KeyPressed += OnKeyPressed;
            w.SelectionChanged += OnSelectionChanged;
            w.CloseRequested += OnCloseRequested;
            return w;
        }).ToList();

        if (!warm)
            return;

        // Warm start: create handles and render once (cloaked), so the first real show is fast.
        foreach (var w in _windows)
            w.ShowCloaked();
        AfterNextRender(() =>
        {
            if (_state != State.Closed)
                return;
            foreach (var w in _windows)
                w.Conceal();
            HideAfterRender(_windows);
        });
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) =>
        _dispatcher.BeginInvoke(() =>
        {
            if (_state == State.Open)
                Close();
            if (_state == State.Closed)
                Rebuild(Monitors.GetAll(), warm: true);
        });

    /// <summary>Runs <paramref name="action"/> once WPF has rendered the pending frame.</summary>
    private void AfterNextRender(Action action)
    {
        EventHandler? handler = null;
        handler = (_, _) =>
        {
            CompositionTarget.Rendering -= handler;
            _dispatcher.BeginInvoke(DispatcherPriority.Background, action);
        };
        CompositionTarget.Rendering += handler;
    }
}
