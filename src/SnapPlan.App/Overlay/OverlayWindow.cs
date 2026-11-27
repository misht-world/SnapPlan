using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SnapPlan.App.Capture;
using SnapPlan.App.Infrastructure;
using SnapPlan.Core.Geometry;
using SnapPlan.Core.Selection;

namespace SnapPlan.App.Overlay;

/// <summary>
/// Full-screen frozen-screenshot window for one monitor. Created once and reused; shown cloaked,
/// so the previous frame never flashes, then uncloaked once the new image is rendered.
/// Input is translated to physical pixels and fed to a <see cref="SelectionEditor"/>.
/// </summary>
internal sealed class OverlayWindow : Window
{
    private readonly Image _image = new() { Stretch = Stretch.Fill };
    private readonly SelectionLayer _layer = new();
    private IntPtr _hwnd;
    private bool _allowClose;

    public OverlayWindow(MonitorInfo monitor)
    {
        Monitor = monitor;
        Editor = new SelectionEditor(new PixelRect(0, 0, monitor.Bounds.Width, monitor.Bounds.Height));

        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Background = Brushes.Black;
        UseLayoutRounding = true;
        Cursor = Cursors.None; // The selection layer draws its own full-screen crosshair.
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = monitor.Bounds.X / monitor.DpiScale;
        Top = monitor.Bounds.Y / monitor.DpiScale;
        Width = monitor.Bounds.Width / monitor.DpiScale;
        Height = monitor.Bounds.Height / monitor.DpiScale;

        RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.NearestNeighbor);
        Content = new Grid { Children = { _image, _layer } };
        _layer.Bind(Editor, monitor.DpiScale);
    }

    public MonitorInfo Monitor { get; }

    public SelectionEditor Editor { get; }

    public BitmapSource? Image => _image.Source as BitmapSource;

    /// <summary>A frame started in this window (used to clear frames on other monitors).</summary>
    public event Action<OverlayWindow>? SelectionStarted;

    /// <summary>The user released the mouse with a frame (monitor-local physical pixels).</summary>
    public event Action<OverlayWindow, PixelRect>? SelectionCompleted;

    public event Action? CloseRequested;

    /// <summary>Physical pixels per DIP on this monitor (the window is per-monitor DPI aware).</summary>
    private double Scale => Monitor.DpiScale;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        WindowHelpers.ApplyRenderMode(_hwnd);
        WindowHelpers.HideFromAltTab(_hwnd);
        WindowHelpers.DisableTransitions(_hwnd);
        PlaceOnMonitor();
    }

    /// <summary>Puts a new screenshot in and resets the frame. The window stays cloaked.</summary>
    public void Prepare(BitmapSource image)
    {
        Editor.Clear();
        _image.Source = image;
        _layer.Bind(Editor, Monitor.DpiScale);
    }

    /// <summary>Shows the window invisibly (cloaked) so WPF can render it.</summary>
    public void ShowCloaked()
    {
        if (_hwnd == IntPtr.Zero)
            new WindowInteropHelper(this).EnsureHandle();
        WindowHelpers.SetCloaked(_hwnd, true);
        if (!IsVisible)
            Show();
        PlaceOnMonitor();
    }

    public void Uncloak()
    {
        WindowHelpers.SetCloaked(_hwnd, false);
        UpdatePointer(Mouse.GetPosition(this));
    }

    /// <summary>Crosshair at the pointer when it is over this monitor.</summary>
    private void UpdatePointer(Point dip) =>
        _layer.Pointer = dip.X >= 0 && dip.Y >= 0 && dip.X < ActualWidth && dip.Y < ActualHeight ? dip : null;

    public void ActivateForInput()
    {
        NativeMethods.SetForegroundWindow(_hwnd);
        Activate();
        Keyboard.Focus(this);
    }

    /// <summary>
    /// Step 1 of closing: makes the window invisible at once and drops the screenshot.
    /// The window stays shown (cloaked) so WPF renders the empty frame and releases the bitmap
    /// on its render thread; call <see cref="Window.Hide"/> after that render.
    /// </summary>
    public void Conceal()
    {
        if (IsMouseCaptured)
            ReleaseMouseCapture();
        if (_hwnd != IntPtr.Zero)
            WindowHelpers.SetCloaked(_hwnd, true);
        _image.Source = null;
        Editor.Clear();
        _layer.Pointer = null;
        _layer.InvalidateVisual();
    }

    public void ClearSelection()
    {
        if (Editor.Selection is null && !Editor.IsDragging)
            return;
        Editor.Clear();
        _layer.InvalidateVisual();
    }

    public void Destroy()
    {
        _allowClose = true;
        Close();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        CaptureMouse();
        Editor.PointerDown(ToPixels(e.GetPosition(this)));
        _layer.InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        UpdatePointer(e.GetPosition(this));
        bool hadFrame = Editor.Selection is not null;
        if (Editor.IsDragging && Editor.PointerMove(ToPixels(e.GetPosition(this))))
        {
            _layer.InvalidateVisual();
            if (!hadFrame)
                SelectionStarted?.Invoke(this);
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!Editor.IsDragging)
            return;
        var frame = Editor.PointerUp(ToPixels(e.GetPosition(this)));
        ReleaseMouseCapture();
        _layer.InvalidateVisual();
        if (frame is { } r)
            SelectionCompleted?.Invoke(this, r);
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (Editor.IsDragging)
        {
            Editor.Clear();
            _layer.InvalidateVisual();
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (!IsMouseCaptured)
            _layer.Pointer = null; // The pointer moved to another monitor's overlay.
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        e.Handled = true;
        CloseRequested?.Invoke();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        e.Handled = true;
        if (e.Key == Key.Escape)
            CloseRequested?.Invoke();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        // Alt+F4 must not destroy a reusable window.
        if (!_allowClose)
        {
            e.Cancel = true;
            CloseRequested?.Invoke();
        }
        base.OnClosing(e);
    }

    private PointD ToPixels(Point dip) => new(dip.X * Scale, dip.Y * Scale);

    private void PlaceOnMonitor()
    {
        var b = Monitor.Bounds;
        NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_TOPMOST, b.X, b.Y, b.Width, b.Height,
            NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_NOOWNERZORDER);
    }
}
