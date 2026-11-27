using System.Windows;
using System.Windows.Controls;

namespace SnapPlan.App.Editor;

/// <summary>Small two-button question in the app's own style (Fluent theme), instead of a Win32 MessageBox.</summary>
internal sealed class ConfirmDialog : Window
{
    private ConfirmDialog(string title, string message, string confirm)
    {
        Title = title;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var ok = new Button { Content = confirm, MinWidth = 120, Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) => DialogResult = true;
        var cancel = new Button { Content = Strings.Cancel, MinWidth = 96, IsCancel = true, IsDefault = true };

        Content = new StackPanel
        {
            Margin = new Thickness(24, 20, 24, 20),
            MaxWidth = 420,
            Children =
            {
                new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 20) },
                new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok, cancel } },
            },
        };
    }

    /// <summary>Returns true when the user confirmed. Cancel is the default (Enter / Esc).</summary>
    public static bool Ask(Window? owner, string message, string confirm)
    {
        var dialog = new ConfirmDialog(Strings.AppName, message, confirm);
        if (owner is { IsVisible: true })
            dialog.Owner = owner;
        else
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return dialog.ShowDialog() == true;
    }
}
