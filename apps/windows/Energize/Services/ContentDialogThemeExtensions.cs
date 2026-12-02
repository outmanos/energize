using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Energize.Services;

public static class ContentDialogThemeExtensions
{
    public static async Task<ContentDialogResult> ShowThemedAsync(this ContentDialog dialog)
    {
        if (App.MainWindow?.Content is FrameworkElement root)
        {
            dialog.RequestedTheme = root.ActualTheme;
            dialog.XamlRoot ??= root.XamlRoot;
        }

        return await dialog.ShowAsync();
    }
}