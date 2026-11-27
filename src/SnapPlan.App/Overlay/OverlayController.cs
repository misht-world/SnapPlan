using System.Diagnostics;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using SnapPlan.App.Capture;
using SnapPlan.App.Infrastructure;
using SnapPlan.Core.Geometry;

namespace SnapPlan.App.Overlay;

/// <summary>
/// Owns one <see cref="OverlayWindow"/> per monitor and runs a capture session:
/// capture → show (cloaked until rendered) → select → hide and hand the area to the editor.
/// UI thread only.
/// </summary>
internal sealed class OverlayController(Action<string> warn) : IDisposable
{
    private enum State { Closed, Opening, Open }

    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    private List<OverlayWindow> _windows = [];
    private IReadOnlyList<MonitorInfo> _monitors = [];
    private State _state;

    /// <summary>The user selected an area; the overlay is already closing.</summary>
    public event Action<CapturedArea>? CaptureCompleted;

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

    private void OnSelectionCompleted(OverlayWindow window, PixelRect area)
    {
        if (_state != State.Open || window.Image is not BitmapSource image)
            return;
        try
        {
            // An independent copy, so the full-monitor screenshots can be released right away.
            var crop = CropToNewBitmap(image, area);
            var screenRect = area.Offset(window.Monitor.Bounds.X, window.Monitor.Bounds.Y);
            Close();
            Log.Info($"Selected {area.Width}x{area.Height} at {screenRect.X},{screenRect.Y}");
            CaptureCompleted?.Invoke(new CapturedArea(crop, screenRect, window.Monitor));
        }
        catch (Exception ex)
        {
            Log.Error("Could not open the selection", ex);
            warn(Strings.CaptureFailed);
            Close();
        }
    }

    private static BitmapSource CropToNewBitmap(BitmapSource source, PixelRect area)
    {
        int stride = area.Width * 4;
        var pixels = new byte[stride * area.Height];
        source.CopyPixels(new System.Windows.Int32Rect(area.X, area.Y, area.Width, area.Height), pixels, stride, 0);
        var bitmap = BitmapSource.Create(area.Width, area.Height, 96, 96, PixelFormats.Bgr32, null, pixels, stride);
        bitmap.Freeze();
        return bitmap;
    }

    private void OnSelectionStarted(OverlayWindow sender)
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
            w.SelectionStarted += OnSelectionStarted;
            w.SelectionCompleted += OnSelectionCompleted;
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
