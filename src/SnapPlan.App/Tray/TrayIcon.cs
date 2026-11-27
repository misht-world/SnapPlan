using System.Windows;
using System.Windows.Controls;
using H.NotifyIcon;
using H.NotifyIcon.Core;
using SnapPlan.App.Infrastructure;

namespace SnapPlan.App.Tray;

/// <summary>Tray icon with context menu and balloon notifications.</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly TaskbarIcon _icon;
    private readonly System.Drawing.Icon _iconImage;

    public TrayIcon(Action capture, Action openSettings, Action reloadSettings, Action exit)
    {
        _iconImage = LoadIcon();
        _icon = new TaskbarIcon
        {
            Icon = _iconImage,
            ToolTipText = Strings.AppName,
            MenuActivation = PopupActivationMode.RightClick,
            ContextMenu = new ContextMenu
            {
                Items =
                {
                    MenuItem(Strings.MenuCapture, capture, bold: true),
                    new Separator(),
                    MenuItem(Strings.MenuOpenSettings, openSettings),
                    MenuItem(Strings.MenuReloadSettings, reloadSettings),
                    AutostartItem(),
                    new Separator(),
                    MenuItem(Strings.MenuExit, exit),
                },
            },
        };
        _icon.ForceCreate(enablesEfficiencyMode: false);
    }

    public void SetToolTip(string text) => _icon.ToolTipText = text;

    public void ShowInfo(string message) => Show(message, NotificationIcon.Info);

    public void ShowWarning(string message) => Show(message, NotificationIcon.Warning);

    public void Dispose()
    {
        _icon.Dispose();
        _iconImage.Dispose();
    }

    private void Show(string message, NotificationIcon kind)
    {
        Log.Info($"Notification: {message}");
        _icon.ShowNotification(Strings.AppName, message, kind);
    }

    /// <summary>"Start with Windows" with a check mark that always shows the registry's state.</summary>
    private MenuItem AutostartItem()
    {
        var item = new MenuItem { Header = Strings.MenuStartWithWindows, IsCheckable = true };
        item.Loaded += (_, _) => item.IsChecked = Autostart.IsEnabled;
        item.Click += (_, _) =>
        {
            if (!Autostart.Set(item.IsChecked))
                ShowWarning(Strings.AutostartFailed);
            item.IsChecked = Autostart.IsEnabled;
        };
        return item;
    }

    private static MenuItem MenuItem(string header, Action action, bool bold = false)
    {
        var item = new MenuItem { Header = header };
        if (bold)
            item.FontWeight = FontWeights.Bold;
        item.Click += (_, _) => action();
        return item;
    }

    private static System.Drawing.Icon LoadIcon()
    {
        var resource = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"))
            ?? throw new InvalidOperationException("Tray icon resource is missing.");
        using var stream = resource.Stream;
        int size = NativeMethods.GetSystemMetrics(NativeMethods.SM_CXSMICON);
        return new System.Drawing.Icon(stream, size, size);
    }
}
