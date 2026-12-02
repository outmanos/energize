using Microsoft.UI;
using Microsoft.UI.Xaml;
using Windows.UI;

namespace Energize.Services;

public static class ThemeService
{
    public static void ApplyTheme(string theme)
    {
        if (App.MainWindow?.Content is not FrameworkElement root)
            return;

        var requested = theme switch
        {
            "light" => ElementTheme.Light,
            "dark" => ElementTheme.Dark,
            _ => ElementTheme.Default
        };

        root.RequestedTheme = requested;

        var isDark = requested == ElementTheme.Dark ||
                     (requested == ElementTheme.Default && Application.Current.RequestedTheme == ApplicationTheme.Dark);
        var foreground = isDark ? Colors.White : Colors.Black;
        var inactive = isDark ? Color.FromArgb(255, 170, 170, 170) : Color.FromArgb(255, 90, 90, 90);
        var hover = isDark ? Color.FromArgb(28, 255, 255, 255) : Color.FromArgb(24, 0, 0, 0);
        var pressed = isDark ? Color.FromArgb(48, 255, 255, 255) : Color.FromArgb(42, 0, 0, 0);

        var titleBar = App.MainWindow.AppWindow.TitleBar;
        titleBar.ButtonForegroundColor = foreground;
        titleBar.ButtonInactiveForegroundColor = inactive;
        titleBar.ButtonHoverForegroundColor = foreground;
        titleBar.ButtonPressedForegroundColor = foreground;
        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        titleBar.ButtonHoverBackgroundColor = hover;
        titleBar.ButtonPressedBackgroundColor = pressed;
    }
}
