using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using SnapPlan.App.Infrastructure;
using SnapPlan.Core.Input;
using SnapPlan.Core.Settings;

namespace SnapPlan.App.Settings;

/// <summary>What the settings window needs from the app.</summary>
internal interface ISettingsHost
{
    Hotkey CurrentHotkey { get; }

    /// <summary>Registers and saves a new hotkey. False when another app already uses it (the old one stays).</summary>
    bool TrySetHotkey(Hotkey hotkey);

    /// <summary>Stops/starts the global hotkey while the user types a new one (else Windows swallows it).</summary>
    void SuspendHotkey(bool suspended);

    /// <summary>Forgets remembered styles, fonts, fade, background and sketch (keeps the hotkey).</summary>
    void ResetRememberedStyles();

    AppTheme Theme { get; }

    /// <summary>Applies the theme to all windows at once and saves it.</summary>
    void SetTheme(AppTheme theme);

    string SettingsFile { get; }
}

/// <summary>
/// A small settings window (SPEC §8): capture hotkey (press the keys), theme, Start with Windows, reset remembered
/// styles, log folder, version. Everything applies at once; there is no OK/Cancel.
/// </summary>
internal sealed class SettingsWindow : Window
{
    private readonly ISettingsHost _host;
    private readonly TextBox _hotkeyBox;
    private readonly TextBlock _hotkeyStatus = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), FontSize = 12 };
    private readonly TextBlock _resetStatus = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), FontSize = 12, Opacity = 0.75 };

    public SettingsWindow(ISettingsHost host)
    {
        _host = host;
        Title = Strings.SettingsTitle;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/SnapPlan;component/Assets/app.ico"));

        _hotkeyBox = new TextBox
        {
            Text = host.CurrentHotkey.ToString(),
            IsReadOnly = true,
            IsReadOnlyCaretVisible = false,
            Width = 220,
            HorizontalAlignment = HorizontalAlignment.Left,
            ToolTip = Strings.HotkeyBoxTip,
        };
        _hotkeyBox.GotKeyboardFocus += (_, _) => { host.SuspendHotkey(true); _hotkeyStatus.Text = Strings.HotkeyPrompt; _hotkeyStatus.Foreground = Muted; };
        _hotkeyBox.LostKeyboardFocus += (_, _) => { host.SuspendHotkey(false); _hotkeyBox.Text = host.CurrentHotkey.ToString(); };
        _hotkeyBox.PreviewKeyDown += OnHotkeyKey;

        var autostart = new CheckBox { Content = Strings.MenuStartWithWindows, IsChecked = Autostart.IsEnabled };
        autostart.Click += (_, _) =>
        {
            Autostart.Set(autostart.IsChecked == true);
            autostart.IsChecked = Autostart.IsEnabled;
        };

        var theme = new ComboBox
        {
            Width = 220,
            HorizontalAlignment = HorizontalAlignment.Left,
            ItemsSource = Enum.GetValues<AppTheme>().Select(Strings.ThemeName).ToList(),
            SelectedIndex = (int)host.Theme,
        };
        theme.SelectionChanged += (_, _) =>
        {
            if (theme.SelectedIndex >= 0)
                host.SetTheme((AppTheme)theme.SelectedIndex);
        };

        var reset = new Button { Content = Strings.ResetStyles, Padding = new Thickness(12, 4, 12, 4) };
        reset.Click += (_, _) =>
        {
            host.ResetRememberedStyles();
            _resetStatus.Text = Strings.ResetDone;
        };

        var version = typeof(SettingsWindow).Assembly.GetName().Version;
        Content = new StackPanel
        {
            Margin = new Thickness(24, 20, 24, 20),
            MinWidth = 380,
            Children =
            {
                Heading(Strings.CaptureHotkey),
                _hotkeyBox,
                _hotkeyStatus,
                Spacer(),
                Heading(Strings.Appearance),
                theme,
                Spacer(),
                Heading(Strings.General),
                autostart,
                Spacer(8),
                new StackPanel { Orientation = Orientation.Horizontal, Children = { reset, _resetStatus } },
                new TextBlock { Text = Strings.ResetStylesHint, FontSize = 12, Opacity = 0.75, TextWrapping = TextWrapping.Wrap, MaxWidth = 380, Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left },
                Spacer(),
                Heading(Strings.Files),
                Link(Strings.OpenLogFolder, () => OpenFolder(AppPaths.LogDirectory)),
                Link(Strings.OpenSettingsFile, () => OpenFolder(Path.GetDirectoryName(host.SettingsFile)!)),
                Spacer(),
                new TextBlock
                {
                    FontSize = 12,
                    Opacity = 0.75,
                    Inlines =
                    {
                        new Run($"SnapPlan {version?.ToString(3)} · "),
                        LinkInline("github.com/misht-world/SnapPlan", () => Open("https://github.com/misht-world/SnapPlan")),
                    },
                },
            },
        };
    }

    private static Brush Muted => SystemColors.GrayTextBrush;

    private void OnHotkeyKey(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
            return; // Wait for the actual key.
        if (key == Key.Escape || key == Key.Tab)
        {
            Keyboard.ClearFocus();
            return;
        }

        var modifiers = HotkeyModifiers.None;
        var m = Keyboard.Modifiers;
        if (m.HasFlag(ModifierKeys.Control)) modifiers |= HotkeyModifiers.Ctrl;
        if (m.HasFlag(ModifierKeys.Alt)) modifiers |= HotkeyModifiers.Alt;
        if (m.HasFlag(ModifierKeys.Shift)) modifiers |= HotkeyModifiers.Shift;
        if (m.HasFlag(ModifierKeys.Windows)) modifiers |= HotkeyModifiers.Win;

        var hotkeyKey = WpfKeys.ToHotkeyKey(key);
        var hotkey = new Hotkey(modifiers, hotkeyKey);
        if (hotkeyKey == HotkeyKey.None || !hotkey.IsValid)
        {
            ShowStatus(Strings.HotkeyNotAllowed, error: true);
            return;
        }

        _hotkeyBox.Text = hotkey.ToString();
        if (_host.TrySetHotkey(hotkey))
        {
            ShowStatus(Strings.HotkeySaved(hotkey.ToString()), error: false);
            Keyboard.ClearFocus();
        }
        else
        {
            ShowStatus(Strings.HotkeyInUse(hotkey.ToString()), error: true);
        }
    }

    private void ShowStatus(string text, bool error)
    {
        _hotkeyStatus.Text = text;
        _hotkeyStatus.Foreground = error ? new SolidColorBrush(Color.FromRgb(0xC4, 0x29, 0x1D)) : Muted;
    }

    private static TextBlock Heading(string text) => new() { Text = text, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) };

    private static FrameworkElement Spacer(double height = 18) => new Border { Height = height };

    private static TextBlock Link(string text, Action action) =>
        new() { Margin = new Thickness(0, 0, 0, 4), Inlines = { LinkInline(text, action) } };

    private static Hyperlink LinkInline(string text, Action action)
    {
        var link = new Hyperlink(new Run(text));
        link.Click += (_, _) => action();
        return link;
    }

    private static void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        Open(path);
    }

    private static void Open(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            Log.Warn($"Could not open {target}", ex);
        }
    }
}

/// <summary>WPF keys → the platform-neutral hotkey keys of Core.</summary>
internal static class WpfKeys
{
    public static HotkeyKey ToHotkeyKey(Key key) => key switch
    {
        >= Key.A and <= Key.Z => HotkeyKey.A + (key - Key.A),
        >= Key.D0 and <= Key.D9 => HotkeyKey.D0 + (key - Key.D0),
        >= Key.NumPad0 and <= Key.NumPad9 => HotkeyKey.D0 + (key - Key.NumPad0),
        >= Key.F1 and <= Key.F24 => HotkeyKey.F1 + (key - Key.F1),
        Key.Snapshot => HotkeyKey.PrintScreen,
        Key.Insert => HotkeyKey.Insert,
        Key.Delete => HotkeyKey.Delete,
        Key.Home => HotkeyKey.Home,
        Key.End => HotkeyKey.End,
        Key.PageUp => HotkeyKey.PageUp,
        Key.PageDown => HotkeyKey.PageDown,
        Key.Pause => HotkeyKey.Pause,
        _ => HotkeyKey.None,
    };
}
