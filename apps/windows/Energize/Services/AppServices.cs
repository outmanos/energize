using Energize.Data;

namespace Energize.Services;

public static class AppServices
{
    public static AppDatabase Database { get; } = new();
    public static event EventHandler? DataChanged;

    public static bool MinimizeToTrayEnabled
    {
        get
        {
            var stored = Database.GetPreference("minimizeToTray");
            return stored is null || !string.Equals(stored, "false", StringComparison.OrdinalIgnoreCase);
        }
        set => Database.SetPreference("minimizeToTray", value ? "true" : "false");
    }

    public static void Initialize()
    {
        Database.Initialize();

        try
        {
            if (Database.GetPreference("startWithWindowsInitialized") != "1")
            {
                StartupService.SetEnabled(true);
                Database.SetPreference("startWithWindowsInitialized", "1");
            }
            else
            {
                StartupService.EnsureCurrentExecutableRegistration();
            }
        }
        catch
        {
            // The app can still run if startup registration is unavailable.
        }
    }


    public static bool CiqualSearchEnabled
    {
        get => GetBoolPreference("source.ciqual", defaultValue: true);
        set => Database.SetPreference("source.ciqual", value ? "true" : "false");
    }

    public static bool SwissSearchEnabled
    {
        get => GetBoolPreference("source.sfcdb", defaultValue: false);
        set => Database.SetPreference("source.sfcdb", value ? "true" : "false");
    }

    public static bool OpenFoodFactsSearchEnabled
    {
        get => GetBoolPreference("source.openfoodfacts", defaultValue: false);
        set => Database.SetPreference("source.openfoodfacts", value ? "true" : "false");
    }


    public static bool ShowGreetingEnabled
    {
        get => GetBoolPreference("showGreeting", defaultValue: true);
        set => Database.SetPreference("showGreeting", value ? "true" : "false");
    }
    public static bool MealGroupingEnabled
    {
        get
        {
            var stored = Database.GetPreference("mealGrouping");
            if (stored is not null)
                return !string.Equals(stored, "false", StringComparison.OrdinalIgnoreCase);

            return Database.GetAppSettings() is System.Text.Json.Nodes.JsonObject settings &&
                   settings["isMealGroupingActivated"] is System.Text.Json.Nodes.JsonValue value &&
                   value.TryGetValue<bool>(out var enabled) &&
                   enabled;
        }
        set
        {
            Database.SetPreference("mealGrouping", value ? "true" : "false");
            var settings = Database.GetAppSettings() as System.Text.Json.Nodes.JsonObject
                ?? new System.Text.Json.Nodes.JsonObject();
            settings["isMealGroupingActivated"] = value;
            Database.SetAppSettings(settings);
        }
    }
    private static bool GetBoolPreference(string key, bool defaultValue)
    {
        var value = Database.GetPreference(key);
        return value is null
            ? defaultValue
            : !string.Equals(value, "false", StringComparison.OrdinalIgnoreCase);
    }
    public static void NotifyDataChanged()
    {
        DataChanged?.Invoke(null, EventArgs.Empty);
    }
}
