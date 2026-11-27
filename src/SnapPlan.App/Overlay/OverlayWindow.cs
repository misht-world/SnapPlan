using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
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
    private const double HandleToleranceDip = 6;

    /// <summary>
    /// Software rendering keeps idle memory ~40 MB lower (the GPU path holds full-screen D3D resources after
    /// the first show) with the same show time at 1080p. Re-check drawing speed on 4K once shapes exist (M2).
    /// </summary>
    private const bool UseSoftwareRendering = true;

    private readonly Image _image = new() { Stretch = Stretch.Fill };
    private readonly SelectionLayer _layer = new();
    private readonly Rectangle _flash = new() { Fill = Brushes.White, Opacity = 0, IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private IntPtr _hwnd;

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
        Cursor = Cursors.Cross;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = monitor.Bounds.X / monitor.DpiScale;
        Top = monitor.Bounds.Y / monitor.DpiScale;
        Width = monitor.Bounds.Width / monitor.DpiScale;
        Height = monitor.Bounds.Height / monitor.DpiScale;

        RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.NearestNeighbor);
        Content = new Grid { Children = { _image, _layer, _flash } };
        _layer.Bind(Editor, monitor.DpiScale);
    }

    public MonitorInfo Monitor { get; }

    public SelectionEditor Editor { get; }

    public BitmapSource? Image => _image.Source as BitmapSource;

    public IntPtr Handle => _hwnd;

    /// <summary>The frame changed in this window (used to clear frames on other monitors).</summary>
    public event Action<OverlayWindow>? SelectionChanged;

    public event Action<OverlayWindow, KeyEventArgs>? KeyPressed;

    public event Action? CloseRequested;

    /// <summary>Physical pixels per DIP on this monitor (the window is per-monitor DPI aware).</summary>
    private double Scale => Monitor.DpiScale;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        if (UseSoftwareRendering && HwndSource.FromHwnd(_hwnd)?.CompositionTarget is { } target)
            target.RenderMode = RenderMode.SoftwareOnly;

        // Keep out of Alt+Tab.
        var ex = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE);
        NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE, (IntPtr)((long)ex | NativeMethods.WS_EX_TOOLWINDOW));

        int disable = 1;
        NativeMethods.DwmSetWindowAttribute(_hwnd, NativeMethods.DWMWA_TRANSITIONS_FORCEDISABLED, ref disable, sizeof(int));
        PlaceOnMonitor();
    }

    /// <summary>Puts a new screenshot in and resets the frame. The window stays cloaked.</summary>
    public void Prepare(BitmapSource image)
    {
        Editor.Clear();
        _flash.BeginAnimation(OpacityProperty, null);
        _flash.Opacity = 0;
        _image.Source = image;
        _layer.Bind(Editor, Monitor.DpiScale);
        Cursor = Cursors.Cross;
    }

    /// <summary>Shows the window invisibly (cloaked) so WPF can render it.</summary>
    public void ShowCloaked()
    {
        if (_hwnd == IntPtr.Zero)
            new WindowInteropHelper(this).EnsureHandle();
        SetCloaked(true);
        if (!IsVisible)
            Show();
        PlaceOnMonitor();
    }

    public void Uncloak() => SetCloaked(false);

    public void ActivateForInput()
    {
        NativeMethods.SetForegroundWindow(_hwnd);
        Activate();
        Keyboard.Focus(this);
    }

    /// <summary>
    /// Step 1 of closing: makes the window invisible at once and drops the screenshot.
    /// The window stays shown (cloaked) so WPF renders the empty frame and releases the bitmap
    /// on its render thread; call <see cref="Hide"/> after that render.
    /// </summary>
    public void Conceal()
    {
        if (IsMouseCaptured)
            ReleaseMouseCapture();
        if (_hwnd != IntPtr.Zero)
            SetCloaked(true);
        _image.Source = null;
        Editor.Clear();
        _layer.InvalidateVisual();
    }

    public void ClearSelection()
    {
        if (Editor.Selection is null)
            return;
        Editor.Clear();
        _layer.InvalidateVisual();
    }

    public void Nudge(int dx, int dy)
    {
        if (Editor.Nudge(dx, dy))
            _layer.InvalidateVisual();
    }

    /// <summary>Flashes the selection white, then calls <paramref name="completed"/>.</summary>
    public void Flash(Action completed)
    {
        if (_layer.SelectionDip is not { } r)
        {
            completed();
            return;
        }
        _flash.Margin = new Thickness(r.Left, r.Top, 0, 0);
        _flash.Width = r.Width;
        _flash.Height = r.Height;
        var animation = new DoubleAnimation(0.9, 0, TimeSpan.FromMilliseconds(180)) { FillBehavior = FillBehavior.Stop };
        animation.Completed += (_, _) => completed();
        _flash.BeginAnimation(OpacityProperty, animation);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        CaptureMouse();
        Editor.PointerDown(ToPixels(e.GetPosition(this)), HandleToleranceDip * Scale);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var p = ToPixels(e.GetPosition(this));
        if (Editor.IsDragging)
        {
            if (Editor.PointerMove(p))
            {
                _layer.InvalidateVisual();
                SelectionChanged?.Invoke(this);
            }
            return;
        }
        Cursor = CursorFor(Editor.HitTest(p, HandleToleranceDip * Scale));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (Editor.IsDragging)
        {
            Editor.PointerUp(ToPixels(e.GetPosition(this)));
            _layer.InvalidateVisual();
        }
        ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (Editor.IsDragging)
        {
            Editor.CancelDrag();
            _layer.InvalidateVisual();
        }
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
        KeyPressed?.Invoke(this, e);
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

    private bool _allowClose;

    public void Destroy()
    {
        _allowClose = true;
        Close();
    }

    private PointD ToPixels(Point dip)
    {
        double s = Scale;
        return new PointD(dip.X * s, dip.Y * s);
    }

    private void PlaceOnMonitor()
    {
        var b = Monitor.Bounds;
        NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_TOPMOST, b.X, b.Y, b.Width, b.Height,
            NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_NOOWNERZORDER);
    }

    private void SetCloaked(bool cloaked)
    {
        int value = cloaked ? 1 : 0;
        NativeMethods.DwmSetWindowAttribute(_hwnd, NativeMethods.DWMWA_CLOAK, ref value, sizeof(int));
    }

    private static Cursor CursorFor(SelectionHandle handle) => handle switch
    {
        SelectionHandle.Move => Cursors.SizeAll,
        SelectionHandle.TopLeft or SelectionHandle.BottomRight => Cursors.SizeNWSE,
        SelectionHandle.TopRight or SelectionHandle.BottomLeft => Cursors.SizeNESW,
        SelectionHandle.Top or SelectionHandle.Bottom => Cursors.SizeNS,
        SelectionHandle.Left or SelectionHandle.Right => Cursors.SizeWE,
        _ => Cursors.Cross,
    };
}
