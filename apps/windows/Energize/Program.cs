using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Energize.Services;
using System.Globalization;

namespace Energize;

public static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        try
        {
            _ = AppServices.Database.GetPreference("language");
        }
        catch
        {
        }

        LocalizationService.SystemCulture = CultureInfo.CurrentCulture;
        var languageTag = LocalizationService.LanguageTag;
        var culture = CultureInfo.GetCultureInfo(languageTag);
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        Thread.CurrentThread.CurrentCulture = culture;
        Thread.CurrentThread.CurrentUICulture = culture;
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(_ =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            new App();
        });
    }
}