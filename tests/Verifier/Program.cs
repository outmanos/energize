using System.Text.Json;
using System.Text.Json.Nodes;
using Energize.Data;
using Energize.Models;
using Energize.Services;
using Energize.Services.NutritionSources;

var errors = new List<string>();

var tempDirectory = Path.Combine(Path.GetTempPath(), "EnergizeVerifier");
if (Directory.Exists(tempDirectory))
    Directory.Delete(tempDirectory, recursive: true);
Directory.CreateDirectory(tempDirectory);
var dbPath = Path.Combine(tempDirectory, "verification.db");
var db = new AppDatabase(dbPath);
db.Initialize();

if (db.GetCustomFoodCount() != 0) errors.Add($"Fresh database had {db.GetCustomFoodCount()} custom foods, expected 0.");
if (db.GetTrackedFoodCount() != 0) errors.Add($"Fresh database had {db.GetTrackedFoodCount()} tracked foods, expected 0.");

var egg = new Food
{
    Title = "Egg",
    Origin = "CUSTOM",
    Calories = 145,
    Protein = 12.6,
    Carbs = 0.7,
    Fat = 10,
    ServingSizes = BackupJson.SerializeServingSizes(new Dictionary<string, double> { ["Egg"] = 50 })
};
var skyr = new Food
{
    Title = "Skyr",
    Origin = "CUSTOM",
    Calories = 60,
    Protein = 10.5,
    Carbs = 4,
    Fat = 0.2,
    ServingSizes = BackupJson.SerializeServingSizes(new Dictionary<string, double> { ["Pot"] = 150 })
};
var oliveOil = new Food
{
    Title = "Olive oil",
    Origin = "CUSTOM",
    Calories = 884,
    Protein = 0,
    Carbs = 0,
    Fat = 100,
    ServingSizes = BackupJson.SerializeServingSizes(new Dictionary<string, double> { ["Teaspoon"] = 5 })
};

var now = DateTimeOffset.Now.ToUnixTimeMilliseconds();
var eggTracked = BackupJson.CreateTracked(egg, 1, now, "Egg");
var skyrTracked = BackupJson.CreateTracked(skyr, 150, now + 1, null);
var oilTracked = BackupJson.CreateTracked(oliveOil, 1, now + 2, "Teaspoon");
var meal = new MealTemplate
{
    Title = "Synthetic breakfast",
    ServingSizes = BackupJson.SerializeServingSizes(new Dictionary<string, double> { ["Half"] = 100 }),
    Items = new List<FoodTracked> { BackupJson.CloneTracked(eggTracked), BackupJson.CloneTracked(skyrTracked) }
};
var syntheticBackup = new BackupData
{
    CustomFood = new List<Food> { egg, skyr, oliveOil },
    TrackedFood = new List<FoodTracked> { eggTracked, skyrTracked, oilTracked },
    CompletedDays = new JsonObject(),
    AppSettings = new JsonObject(),
    BodyTargets = new JsonObject(),
    CompletedIntroductionVersion = 1,
    EnergizeMeals = new List<MealTemplate> { meal }
};

var sourcePath = Path.Combine(tempDirectory, "synthetic-backup.json");
File.WriteAllText(sourcePath, BackupJson.Serialize(syntheticBackup));
var parsedBackup = BackupJson.Deserialize<BackupData>(File.ReadAllText(sourcePath))
    ?? throw new InvalidOperationException("Could not parse synthetic backup.");

var expectedCustomCount = parsedBackup.CustomFood?.Count ?? 0;
var expectedTrackedCount = parsedBackup.TrackedFood?.Count ?? 0;
var import = db.ImportBackup(parsedBackup, replace: true);
if (import.CustomFoodCount != expectedCustomCount) errors.Add($"Imported custom count was {import.CustomFoodCount}, expected {expectedCustomCount}.");
if (import.TrackedFoodCount != expectedTrackedCount) errors.Add($"Imported tracked count was {import.TrackedFoodCount}, expected {expectedTrackedCount}.");
if (db.GetCustomFoodCount() != expectedCustomCount) errors.Add($"DB custom count was {db.GetCustomFoodCount()}, expected {expectedCustomCount}.");
if (db.GetTrackedFoodCount() != expectedTrackedCount) errors.Add($"DB tracked count was {db.GetTrackedFoodCount()}, expected {expectedTrackedCount}.");

var importedBackup = db.CreateBackup();
var customFoods = importedBackup.CustomFood ?? new();
var trackedFoods = importedBackup.TrackedFood ?? new();
if (customFoods.Count != 3) errors.Add($"Expected 3 custom foods, found {customFoods.Count}.");
if (trackedFoods.Count != 3) errors.Add($"Expected 3 tracked entries, found {trackedFoods.Count}.");
if (importedBackup.EnergizeMeals?.Count != 1) errors.Add("Meal template was not included in the backup.");

var allIds = customFoods.Select(food => food.Id).Concat(trackedFoods.Select(food => food.Id)).ToList();
if (allIds.Distinct(StringComparer.Ordinal).Count() != allIds.Count)
    errors.Add("IDs are not globally unique.");

var customByTitle = customFoods.ToDictionary(food => food.Title, StringComparer.Ordinal);
foreach (var tracked in trackedFoods)
{
    if (!customByTitle.TryGetValue(tracked.Title, out var food))
    {
        errors.Add($"Tracked title has no custom food: {tracked.Title}");
        continue;
    }

    if (tracked.Calories != food.Calories || tracked.Protein != food.Protein ||
        tracked.Carbs != food.Carbs || tracked.Fat != food.Fat ||
        tracked.ServingSizes != food.ServingSizes)
        errors.Add($"Tracked snapshot mismatch for {tracked.Title}.");
}

foreach (var food in customFoods)
{
    if (string.IsNullOrWhiteSpace(food.ServingSizes))
        continue;
    try
    {
        var parsed = JsonSerializer.Deserialize<Dictionary<string, double>>(food.ServingSizes);
        if (parsed is null || parsed.Count == 0) errors.Add($"Invalid serving map for {food.Title}.");
    }
    catch
    {
        errors.Add($"Serving JSON does not parse for {food.Title}.");
    }
}

foreach (var tracked in trackedFoods)
{
    if (!string.IsNullOrWhiteSpace(tracked.SelectedServingSize) &&
        !tracked.ParsedServingSizes.ContainsKey(tracked.SelectedServingSize))
        errors.Add($"Selected serving size is invalid for {tracked.Title}.");
}

var secondImport = db.ImportBackup(parsedBackup, replace: false);
if (db.GetCustomFoodCount() != expectedCustomCount) errors.Add($"Merge duplicated custom foods: {db.GetCustomFoodCount()}.");
if (db.GetTrackedFoodCount() != expectedTrackedCount) errors.Add($"Merge duplicated tracked foods: {db.GetTrackedFoodCount()}.");

var importedEgg = customFoods.Single(food => food.Title == "Egg");
var oneEgg = BackupJson.CreateTracked(importedEgg, 1, now, "Egg");
var twoEggs = BackupJson.CloneTracked(oneEgg);
twoEggs.Amount = 2;
if (Math.Abs(oneEgg.CalculatedAmount - 50) > 0.001) errors.Add("One egg did not calculate to 50 g.");
if (Math.Abs(oneEgg.TotalCalories - 72.5) > 0.001) errors.Add("One egg did not calculate to 72.5 kcal.");
if (Math.Abs(twoEggs.CalculatedAmount - 100) > 0.001) errors.Add("Two eggs did not calculate to 100 g.");
if (Math.Abs(twoEggs.TotalCalories - 145) > 0.001) errors.Add("Two eggs did not calculate to 145 kcal.");

var exportPath = Path.Combine(tempDirectory, "verification-export.json");
File.WriteAllText(exportPath, BackupJson.Serialize(importedBackup));
using (var document = JsonDocument.Parse(File.ReadAllText(exportPath)))
{
    foreach (var key in new[] { "customFood", "trackedFood", "completedDays", "appSettings", "bodyTargets", "completedIntroductionVersion" })
    {
        if (!document.RootElement.TryGetProperty(key, out _))
            errors.Add($"Export missing top-level key: {key}");
    }
}

var encryptionRoundTrip = EncryptionService.Encrypt("{\"test\":\"énergie\"}", "correct horse battery staple");
if (EncryptionService.Decrypt(encryptionRoundTrip, "correct horse battery staple") != "{\"test\":\"énergie\"}")
    errors.Add("Encryption round trip failed.");

var mealBackupProbe = new BackupData
{
    EnergizeMeals = new List<MealTemplate>
    {
        new()
        {
            Title = "Round-trip meal",
            ServingSizes = BackupJson.SerializeServingSizes(new Dictionary<string, double> { ["Portion"] = 200 }),
            Items = new List<FoodTracked>
            {
                new() { Title = "Ingredient", Amount = 100 }
            }
        }
    }
};
var mealBackupRoundTrip = BackupJson.Deserialize<BackupData>(BackupJson.Serialize(mealBackupProbe));
if (mealBackupRoundTrip?.EnergizeMeals?.Single().Title != "Round-trip meal")
    errors.Add("Meal template backup round trip failed.");
if (mealBackupRoundTrip?.EnergizeMeals?.Single().ServingSizes is null)
    errors.Add("Meal serving sizes were not preserved in backup round trip.");
var servingTrackedProbe = new FoodTracked
{
    Title = "Serving metadata probe",
    Amount = 50,
    MealGroupServingName = "Half",
    MealGroupServingQuantity = 0.5
};
var servingTrackedRoundTrip = BackupJson.Deserialize<FoodTracked>(BackupJson.Serialize(servingTrackedProbe));
if (servingTrackedRoundTrip?.MealGroupServingName != "Half" ||
    Math.Abs((servingTrackedRoundTrip.MealGroupServingQuantity ?? 0) - 0.5) > 0.0001)
    errors.Add("Tracked meal serving metadata did not round-trip.");
var scaledMealItems = meal.CreateServingItems("Half");
if (scaledMealItems.Count != meal.Items.Count ||
    scaledMealItems.Sum(item => item.CalculatedAmount) >= meal.TotalWeight)
    errors.Add("Meal serving scaling failed.");

var ciqualResults = await new CiqualService().SearchAsync("oeuf", CancellationToken.None);
if (ciqualResults.Count == 0) errors.Add("Ciqual search returned no results for oeuf.");
var swissResults = await new SwissFoodDatabaseService().SearchAsync("milk", CancellationToken.None);
if (swissResults.Count == 0) errors.Add("Swiss food database search returned no results for milk.");
if (!SearchText.Contains("Bière", "biere")) errors.Add("Diacritic-insensitive My Foods search failed.");

Console.WriteLine($"Fixture: {sourcePath}");
Console.WriteLine($"Imported: {import.CustomFoodCount} custom foods, {import.TrackedFoodCount} tracked entries");
Console.WriteLine($"Merge repeat: {db.GetCustomFoodCount()} custom foods, {db.GetTrackedFoodCount()} tracked entries");
Console.WriteLine($"Export: {exportPath}");

if (errors.Count == 0)
{
    Console.WriteLine("VALIDATION PASSED");
    return 0;
}

Console.Error.WriteLine($"VALIDATION FAILED ({errors.Count} errors)");
foreach (var error in errors) Console.Error.WriteLine(" - " + error);
return 1;