using System.Globalization;
using Microsoft.Windows.ApplicationModel.Resources;

namespace Energize.Services;

public static class LocalizationService
{
    public const string English = "en";
    public const string French = "fr";

    public static string Language
    {
        get
        {
            try
            {
                var stored = AppServices.Database.GetPreference("language");
                return string.Equals(stored, French, StringComparison.OrdinalIgnoreCase) ? French : English;
            }
            catch
            {
                return English;
            }
        }
    }

    public static string LanguageTag => Language == French ? "fr-FR" : "en-US";
    public static CultureInfo SystemCulture { get; set; } = CultureInfo.CurrentCulture;

    private static readonly ResourceManager ResourceManager = new();
    private static readonly ResourceContext ResourceContext = CreateResourceContext();

    private static ResourceContext CreateResourceContext()
    {
        var context = ResourceManager.CreateResourceContext();
        context.QualifierValues["Language"] = LanguageTag;
        return context;
    }

    public static string GetActivityDescription(double value)
    {
        var activity = Math.Round(Math.Clamp(value, 1, 2), 2);
        var key = activity switch
        {
            < 1.15 => "ActivityMostlyResting",
            < 1.35 => "ActivitySedentary",
            < 1.55 => "ActivityLightlyActive",
            < 1.75 => "ActivityModeratelyActive",
            < 1.95 => "ActivityVeryActive",
            _ => "ActivityExtremelyActive"
        };
        return Get(key);
    }
    public static string Get(string key)
    {
        var resourceKey = key.LastIndexOf('.') > 0 ? key[..key.LastIndexOf('.')] + "/" + key[(key.LastIndexOf('.') + 1)..] : key;
        foreach (var path in new[] { "Resources/" + resourceKey, key })
        {
            try
            {
                var candidate = ResourceManager.MainResourceMap.GetValue(path, ResourceContext);
                var value = candidate?.ValueAsString;
                if (!string.IsNullOrEmpty(value))
                    return value;
            }
            catch
            {
            }
        }

        return key;
    }
}