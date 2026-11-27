using System.Runtime.InteropServices;
using System.Windows.Interop;
using EskizShot.Core.Input;

namespace EskizShot.App.Infrastructure;

/// <summary>
/// Registers one global hotkey via RegisterHotKey on a message-only window and raises <see cref="Pressed"/>.
/// Must be used from the UI thread.
/// </summary>
internal sealed class HotkeyManager : IDisposable
{
    private const int HotkeyId = 1;

    private readonly HwndSource _window;
    private bool _registered;

    public HotkeyManager()
    {
        var parameters = new HwndSourceParameters("EskizShot.Hotkey")
        {
            ParentWindow = NativeMethods.HWND_MESSAGE,
            WindowStyle = 0,
        };
        _window = new HwndSource(parameters);
        _window.AddHook(WndProc);
    }

    public event Action? Pressed;

    /// <summary>Replaces the current hotkey. Returns false (and logs the Win32 error) if the system refused it.</summary>
    public bool Register(Hotkey hotkey)
    {
        Unregister();
        uint modifiers = ToNativeModifiers(hotkey.Modifiers) | NativeMethods.MOD_NOREPEAT;
        uint vk = ToVirtualKey(hotkey.Key);
        if (NativeMethods.RegisterHotKey(_window.Handle, HotkeyId, modifiers, vk))
        {
            _registered = true;
            Log.Info($"Hotkey registered: {hotkey}");
            return true;
        }

        Log.Warn($"RegisterHotKey failed for {hotkey}, Win32 error {Marshal.GetLastPInvokeError()}");
        return false;
    }

    public void Unregister()
    {
        if (!_registered)
            return;
        NativeMethods.UnregisterHotKey(_window.Handle, HotkeyId);
        _registered = false;
    }

    public void Dispose()
    {
        Unregister();
        _window.RemoveHook(WndProc);
        _window.Dispose();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            Pressed?.Invoke();
        }
        return IntPtr.Zero;
    }

    private static uint ToNativeModifiers(HotkeyModifiers modifiers)
    {
        uint result = 0;
        if (modifiers.HasFlag(HotkeyModifiers.Ctrl)) result |= NativeMethods.MOD_CONTROL;
        if (modifiers.HasFlag(HotkeyModifiers.Alt)) result |= NativeMethods.MOD_ALT;
        if (modifiers.HasFlag(HotkeyModifiers.Shift)) result |= NativeMethods.MOD_SHIFT;
        if (modifiers.HasFlag(HotkeyModifiers.Win)) result |= NativeMethods.MOD_WIN;
        return result;
    }

    internal static uint ToVirtualKey(HotkeyKey key) => key switch
    {
        >= HotkeyKey.A and <= HotkeyKey.Z => 0x41u + (uint)(key - HotkeyKey.A),
        >= HotkeyKey.D0 and <= HotkeyKey.D9 => 0x30u + (uint)(key - HotkeyKey.D0),
        >= HotkeyKey.F1 and <= HotkeyKey.F24 => 0x70u + (uint)(key - HotkeyKey.F1),
        HotkeyKey.PrintScreen => 0x2C,
        HotkeyKey.Insert => 0x2D,
        HotkeyKey.Delete => 0x2E,
        HotkeyKey.Home => 0x24,
        HotkeyKey.End => 0x23,
        HotkeyKey.PageUp => 0x21,
        HotkeyKey.PageDown => 0x22,
        HotkeyKey.Pause => 0x13,
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, null),
    };
}
